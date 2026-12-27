using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Media;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Timer=System.Windows.Forms.Timer;

[assembly:AssemblyTitle("奶蛙跟班 · NaiWaPointer")]
[assembly:AssemblyProduct("NaiWaPointer")]
[assembly:AssemblyCopyright("PolyForm Noncommercial 1.0.0 — https://polyformproject.org/licenses/noncommercial/1.0.0")]
[assembly:AssemblyVersion("4.1.0.0")]
[assembly:AssemblyFileVersion("4.1.0.0")]
[assembly:System.Runtime.CompilerServices.InternalsVisibleTo("NaiWaPointer.Smoke")]

namespace NaiWaPointer
{
    sealed class Preferences
    {
        public int Width=60, Rest=8;
        public bool HideArrow=true, PointGuide=false, LaughSound=true, IdleLaughSound=true;
        readonly string fileName;
        internal Preferences() : this(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NaiWaPointer", "NaiWaPointer.ini")) {}
        internal Preferences(string path) { fileName = path; }
        public void Read()
        {
            try {
                if(!File.Exists(fileName))return;
                bool? idleLaugh=null;
                foreach(string line in File.ReadAllLines(fileName))
                {
                    string[] pair=line.Split('=');int n;
                    if(pair.Length!=2 || !int.TryParse(pair[1],out n))continue;
                    switch(pair[0])
                    {
                        case "laugh": LaughSound=n!=0;break;
                        case "width": if(n>=32 && n<=88)Width=n;break;
                        case "rest": if(n>=4 && n<=300)Rest=n;break;
                        case "mark": HideArrow=n!=0;break;
                        case "idleLaugh": idleLaugh=n!=0;break;
                        case "guide": PointGuide=n!=0;break;
                    }
                }
                // Older files used one laugh switch. Keep both muted if it was off.
                IdleLaughSound=idleLaugh ?? LaughSound;
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        public bool Save()
        {
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(fileName));
                File.WriteAllLines(fileName,new string[]{"laugh="+(LaughSound?1:0),"width="+Width,
                    "rest="+Rest,"mark="+(HideArrow?1:0),"idleLaugh="+(IdleLaughSound?1:0),"guide="+(PointGuide?1:0)});
                return true;
            }catch(IOException){}catch(UnauthorizedAccessException){}
            return false;
        }
    }
    enum Cue { Wheel, Idle }

    // The idle sequence uses one shot. Only a continuous wheel gesture loops.
    sealed class Voice : IDisposable
    {
        readonly SoundPlayer player;
        Cue? current;
        double previewUntil;

        public Voice()
        {
            Stream stream=typeof(Voice).Assembly.GetManifestResourceStream("laugh.wav");
            if(stream==null)return;
            player=new SoundPlayer(stream);
            player.Load();
        }
        public bool Available { get { return player!=null; } }
        public void Play(Cue cue,double now,bool preview=false)
        {
            if(!Available || (!preview && now<previewUntil))return;
            try {
                if(cue==Cue.Wheel && !preview)
                {
                    if(current==Cue.Wheel && previewUntil==0)return;
                    player.PlayLooping();
                }
                else player.Play();
                current=cue;
                previewUntil=preview ? now+Pose.Length[(int)Act.Laugh] : 0;
            }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
        }
        public void CancelReaction()
        {
            if(previewUntil==0)Stop();
        }
        public void CancelPreview()
        {
            if(previewUntil!=0)Stop();
        }
        public void Sync(Preferences prefs,bool paused)
        {
            if(paused || (current==Cue.Idle && !prefs.IdleLaughSound) ||
               (current==Cue.Wheel && !prefs.LaughSound))Stop();
        }
        public void Stop()
        {
            if(current.HasValue)player.Stop();
            current=null;
            previewUntil=0;
        }
        public void Dispose()
        {
            Stop();
            if(!Available)return;
            player.Stream.Dispose();
            player.Dispose();
        }
    }
    sealed class Shortcut : NativeWindow, IDisposable
    {
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint flags, uint key);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
        readonly Action action;
        public readonly bool Enabled;
        public Shortcut(Action callback)
        {
            action=callback;CreateHandle(new CreateParams{Parent=new IntPtr(-3)});
            Enabled=RegisterHotKey(Handle, 244,0x4003,(uint)Keys.F9);
        }
        protected override void WndProc(ref Message msg)
        {
            if(msg.Msg==0x312 && msg.WParam==(IntPtr)244) action();
            base.WndProc(ref msg);
        }
        public void Dispose(){ if(Enabled) UnregisterHotKey(Handle,244);DestroyHandle(); }
    }
    enum Command { Change, Pause, Exit, TestIdleLaugh, TestLaugh, StopPreview, Hide }
    sealed class Companion : ApplicationContext
    {
        // All NaiWaPointer builds share the same mutex and command events.
        internal const string Channel=@"Local\NaiWaPointer.v1.";
        readonly EventWaitHandle[] messages=new EventWaitHandle[2];
        readonly Preferences prefs=new Preferences();
        readonly Timer timer=new Timer();
        readonly Stopwatch watch=Stopwatch.StartNew();
        readonly PointerMark mark=new PointerMark();
        readonly NotifyIcon tray=new NotifyIcon();
        readonly ContextMenuStrip menu=new ContextMenuStrip();
        readonly ToolStripMenuItem pause,idleLaugh,laugh;
        readonly Shortcut key;
        readonly Voice voice=new Voice();
        readonly Desktop desktop=new Desktop();
        readonly Signals signals=new Signals();
        readonly Studio studio;
        Motion motion=new Motion();
        bool paused,disposed,wasActive;
        double nextStatus;
        readonly Icon icon;
        double Now {get{return watch.Elapsed.TotalSeconds;}}
        public Companion(bool startPaused,bool trayOnly=false)
        {
            prefs.Read();
            paused=startPaused;
            for(int i=0;i<2;i++) messages[i]=new EventWaitHandle(false,EventResetMode.AutoReset,Channel+i);
            icon=new Icon(Assembly.GetExecutingAssembly().GetManifestResourceStream("pointer.ico"),32,32);
            ResetMotion();
            studio=new Studio(prefs,Do){HasAudio=voice.Available};
            studio.MouseDown+=delegate {voice.CancelPreview();};
            signals.Button+=delegate(int b,bool down){
                if(paused)return;
                if(down)voice.CancelReaction();
                motion.Button(b,down,Cursor.Position,Now);
            };
            signals.Wheel+=delegate(int d){if(!paused)motion.Wheel(d,Now);};
            key=new Shortcut(delegate{Do(Command.Pause);});
            menu.Font=new Font("Microsoft YaHei UI",10);
            Add("打开控制台",Open);
            menu.Items.Add(new ToolStripSeparator());
            idleLaugh=Add("待机笑声",delegate{prefs.IdleLaughSound=!prefs.IdleLaughSound;Do(Command.Change);});
            laugh=Add("滚轮笑声",delegate{prefs.LaughSound=!prefs.LaughSound;Do(Command.Change);});
            idleLaugh.Enabled=laugh.Enabled=voice.Available;
            pause=Add("",delegate{Do(Command.Pause);});
            menu.Items.Add(new ToolStripSeparator());
            Add("退出并恢复光标",delegate{Do(Command.Exit);});
            tray.ContextMenuStrip=menu;
            tray.MouseClick+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left) Open();};
            Sync();
            tray.Visible=true;
            timer.Interval=15;timer.Tick+=Tick;timer.Start();
            if(!trayOnly)Open();
        }
        ToolStripMenuItem Add(string title,Action action)
        {
            ToolStripMenuItem m=new ToolStripMenuItem(title);
            m.Click+=delegate{action();};menu.Items.Add(m);return m;
        }
        void Open()
        {
            if(!studio.Visible) studio.Show();
            if(studio.WindowState==FormWindowState.Minimized)studio.WindowState=FormWindowState.Normal;
            studio.Activate();studio.BringToFront();
        }
        void ResetMotion()
        {
            motion=new Motion();
            motion.Laughing+=delegate {
                if(!paused && prefs.LaughSound)voice.Play(Cue.Wheel,Now);
            };
            motion.IdleLaughing+=delegate {
                if(!paused && prefs.IdleLaughSound)voice.Play(Cue.Idle,Now);
            };
            motion.LaughStopped+=voice.CancelReaction;
        }
        void Sync()
        {
            voice.Sync(prefs,paused);
            if(paused)desktop.Hide();
            if(paused || !prefs.HideArrow) mark.Restore();
            else if(!mark.Active && !mark.Activate()){prefs.HideArrow=false;studio.Warn("无法隐藏箭头，已保留系统指针");}
            wasActive=mark.Active;
            motion.RestSeconds=prefs.Rest;
            studio.Paused=paused;

            idleLaugh.Checked=voice.Available && prefs.IdleLaughSound;
            laugh.Checked=voice.Available && prefs.LaughSound;
            pause.Text=(paused?"继续":"暂停")+(key.Enabled?"     Ctrl+Alt+F9":"");
            string title="奶蛙跟班"+(paused?"（已暂停）":"");
            tray.Text=title;tray.Icon=studio.Icon=icon;
            studio.Text=title+"    |    NaiWaPointer";
            studio.ResetCanvas();
        }
        void Do(Command command)
        {
            switch(command)
            {
                case Command.Hide: voice.CancelPreview();studio.Hide();return;
                case Command.Exit: ExitThread();return;
                case Command.Pause: paused=!paused;ResetMotion();break;
                case Command.Change: desktop.Hide();break;
                case Command.TestLaugh: if(prefs.LaughSound)voice.Play(Cue.Wheel,Now,true);return;
                case Command.TestIdleLaugh: if(prefs.IdleLaughSound)voice.Play(Cue.Idle,Now,true);return;
                case Command.StopPreview: voice.CancelPreview();return;
            }
            Sync();
            if(command==Command.Change && !prefs.Save())studio.Warn("偏好只会在本次运行中保留");
        }
        void Tick(object sender,EventArgs e)
        {
            double now=Now;
            if(now>=nextStatus)
            {
                nextStatus=now+.16;
                if(messages[1].WaitOne(0)) {ExitThread();return;}
                if(messages[0].WaitOne(0)) Open();
                if(wasActive && !mark.Active) {paused=true;Sync();studio.Warn("指针已恢复，动画已暂停");}
                if(studio.InputAvailable!=signals.InputAvailable) {
                    studio.InputAvailable=signals.InputAvailable;studio.ResetCanvas();
                }
            }
            if(!paused){
                desktop.Tick(prefs,motion,now,wasActive);
                if(desktop.RenderFailed && wasActive){
                    paused=true;Sync();studio.Warn("动画显示失败，已恢复系统指针");
                }
            }
            if(studio.Visible)studio.Step();
            int period=paused?(studio.Visible?32:125):15;
            if(timer.Interval!=period)timer.Interval=period;
        }
        protected override void ExitThreadCore()
        {
            timer.Stop();voice.Stop();desktop.Hide();mark.Restore();tray.Visible=false;base.ExitThreadCore();
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing && !disposed)
            {
                disposed=true;timer.Dispose();desktop.Dispose();mark.Dispose();key.Dispose();
                signals.Dispose();voice.Dispose();studio.Dispose();tray.Dispose();menu.Dispose();
                icon.Dispose();foreach(EventWaitHandle h in messages)h.Dispose();
            }
            base.Dispose(disposing);
        }
    }
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            if(PointerMark.HandleArgs(args))return;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            bool trayOnly=Array.IndexOf(args,"--tray")>=0;
            bool exit=Array.IndexOf(args,"--exit")>=0;
            bool first;
            using(Mutex single=new Mutex(true,Companion.Channel+"Running",out first))
            {
                if(!first)
                {
                    if(trayOnly && !exit)return;
                    for(int i=0;i<14;i++)try{
                        using(EventWaitHandle h=EventWaitHandle.OpenExisting(Companion.Channel+(exit?1:0)))h.Set();
                        return;
                    }catch(WaitHandleCannotBeOpenedException){Thread.Sleep(60);}
                    return;
                }
                if(exit)return;
                try {using(Companion app=new Companion(Array.IndexOf(args,"--paused")>=0,trayOnly))Application.Run(app);}
                catch(Exception ex)
                {
                    MessageBox.Show("奶蛙跟班已停止运行。\r\n"+ex.Message, "NaiWaPointer", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                finally {single.ReleaseMutex();}
            }
        }
    }
}
