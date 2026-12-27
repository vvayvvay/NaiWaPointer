using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32.SafeHandles;

namespace NaiWaPointer
{
    // Both processes hold snapshots. Neither writes the user's cursor scheme.
    internal sealed class PointerMark : IDisposable
    {
        // Normal, arrow + busy, upward arrow, help arrow, and pointing hand.
        // Leave text, resize, precision and other special tools intact.
        static readonly int[] Roles = { 32512, 32650, 32516, 32651, 32649 };
        const string Prefix = @"Local\NaiWaPointer.Cursor.";
        const string Emergency = Prefix + "Restore";
        readonly object sync = new object();
        EventWaitHandle ready, stop;
        Process guard;
        IntPtr[] backup;
        bool disposed;

        public bool Active
        {
            get { lock (sync) return ready != null && ready.WaitOne(0); }
        }

        public bool Activate()
        {
            lock (sync)
            {
                if (disposed) return false;
                if (Active) return true;
                Restore();
                try
                {
                    // The host can also undo the change if the guard itself dies.
                    backup = Snapshot();
                    if (backup == null) return false;
                    string token = Guid.NewGuid().ToString("N");
                    ready = new EventWaitHandle(false, EventResetMode.ManualReset, Prefix + token + ".Ready");
                    stop = new EventWaitHandle(false, EventResetMode.ManualReset, Prefix + token + ".Stop");
                    int pid;
                    using (Process host = Process.GetCurrentProcess()) pid = host.Id;
                    guard = Process.Start(new ProcessStartInfo(Application.ExecutablePath,
                        "--pointer-guard " + pid + " " + token) { UseShellExecute = false, CreateNoWindow = true });
                    using (ProcessSignal ended = new ProcessSignal(guard))
                    {
                        if (WaitHandle.WaitAny(new WaitHandle[] { ready, ended }, 5000) == 0)
                        {
                            guard.Exited += OnExit;
                            guard.EnableRaisingEvents = true;
                            return Active;
                        }
                    }
                }
                catch (Exception) { /* A missing guard leaves the standard pointer in use. */ }
                Restore();
                return false;
            }
        }

        void OnExit(object sender, EventArgs args)
        {
            // The Process event can run under a framework lock. Hand off before
            // entering sync, as the UI thread may already be waiting on Process.
            ThreadPool.QueueUserWorkItem(delegate
            {
                lock (sync) if (sender == guard) Restore();
            });
        }

        public void Restore()
        {
            lock (sync)
            {
                if (stop != null) stop.Set();
                if (guard != null)
                {
                    guard.Exited -= OnExit;
                    try { guard.WaitForExit(1800); }
                    catch (InvalidOperationException) { }
                    guard.Dispose();
                    guard = null;
                }
                // The guard resets Ready only after restoring the pointer.
                if (Active) PutBack(ref backup);
                Release(ref backup);
                if (ready != null) ready.Dispose();
                if (stop != null) stop.Dispose();
                ready = stop = null;
            }
        }

        public void Dispose()
        {
            lock (sync) { disposed = true; Restore(); }
        }

        sealed class ProcessSignal : WaitHandle
        {
            public ProcessSignal(Process process)
            {
                SafeWaitHandle = new SafeWaitHandle(process.Handle, false);
            }
        }

        // Call before the application singleton check, even in the second launcher.
        public static bool HandleArgs(string[] args)
        {
            if (args == null || args.Length == 0) return false;
            if (args[0] == "--restore")
            {
                try
                {
                    using (EventWaitHandle reset = EventWaitHandle.OpenExisting(Emergency)) reset.Set();
                }
                catch (WaitHandleCannotBeOpenedException) { ReloadScheme(); }
                catch (UnauthorizedAccessException) { ReloadScheme(); }
                return true;
            }
            if (args[0] != "--pointer-guard") return false;
            int pid;
            Guid token;
            if (args.Length == 3 && int.TryParse(args[1], out pid) && Guid.TryParseExact(args[2], "N", out token))
            {
                try { Protect(pid, Prefix + token.ToString("N")); }
                catch (Exception) { /* The host may already have closed its handles. */ }
            }
            return true;
        }

        static void Protect(int pid, string name)
        {
            bool exclusive;
            using (EventWaitHandle stop = EventWaitHandle.OpenExisting(name + ".Stop"))
            using (EventWaitHandle ready = EventWaitHandle.OpenExisting(name + ".Ready"))
            using (Process host = Process.GetProcessById(pid))
            using (ProcessSignal ended = new ProcessSignal(host))
            using (EventWaitHandle emergency = new EventWaitHandle(false, EventResetMode.ManualReset,
                                                                   Emergency, out exclusive))
            {
                if (!exclusive) return;  // Never stack replacements from different launchers.
                WaitHandle[] stops = { ended, stop, emergency };
                IntPtr[] saved = Snapshot();
                if (saved == null) return;
                bool applied = false;
                try
                {
                    if (WaitHandle.WaitAny(stops, 0) != WaitHandle.WaitTimeout) return;
                    foreach(int id in Roles)
                    {
                        IntPtr blank=MakeCursor();
                        if(blank==IntPtr.Zero || !SetSystemCursor(blank,id))return;
                        applied=true;
                    }
                    ready.Set();
                    WaitHandle.WaitAny(stops);
                }
                finally
                {
                    if (applied && PutBack(ref saved)) ready.Reset();
                    Release(ref saved);
                }
            }
        }

        static IntPtr[] Snapshot()
        {
            IntPtr[] saved=new IntPtr[Roles.Length];
            for(int i=0;i<Roles.Length;i++)
            {
                IntPtr shared=LoadCursor(IntPtr.Zero,new IntPtr(Roles[i]));
                if(shared!=IntPtr.Zero)saved[i]=CopyImage(shared,2,0,0,0);
                if(saved[i]==IntPtr.Zero){Release(ref saved);return null;}
            }
            return saved;
        }
        static void Release(ref IntPtr[] saved)
        {
            if(saved!=null)foreach(IntPtr c in saved)if(c!=IntPtr.Zero)DestroyCursor(c);
            saved=null;
        }
        static bool PutBack(ref IntPtr[] saved)
        {
            bool ok=saved!=null;
            if(saved!=null)for(int i=0;i<saved.Length;i++)
            {
                IntPtr copy=saved[i];saved[i]=IntPtr.Zero;
                if(copy==IntPtr.Zero || !SetSystemCursor(copy,Roles[i]))ok=false;
            }
            Release(ref saved);
            return ok || ReloadScheme();
        }

        static bool ReloadScheme()
        {
            return SystemParametersInfo(0x0057, 0, IntPtr.Zero, 0); // SPI_SETCURSORS, no profile writes
        }

        // An all-ones AND plane plus an all-zero XOR plane leaves every
        // destination pixel intact. Windows continues to own the real hit point.
        internal static IntPtr MakeCursor()
        {
            int w=GetSystemMetrics(13), h=GetSystemMetrics(14);
            int n=((w+15)/16)*2*h;
            byte[] andPlane=new byte[n];
            for(int j=0;j<n;j++)andPlane[j]=255;
            return CreateCursor(IntPtr.Zero,0,0,w,h,andPlane,new byte[n]);
        }
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll")] static extern IntPtr CreateCursor(IntPtr module,int x,int y,int width,int height,byte[] andPlane,byte[] xorPlane);
        [DllImport("user32.dll")] static extern bool DestroyCursor(IntPtr cursor);
        [DllImport("user32.dll")] static extern IntPtr LoadCursor(IntPtr instance, IntPtr id);
        [DllImport("user32.dll")] static extern IntPtr CopyImage(IntPtr image, int type, int w, int h, int flags);
        [DllImport("user32.dll")] static extern bool SetSystemCursor(IntPtr cursor, int id);
        [DllImport("user32.dll")] static extern bool SystemParametersInfo(int action, int p, IntPtr arg, int flags);
    }
}
