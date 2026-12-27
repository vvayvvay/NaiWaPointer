using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace NaiWaPointer
{
    // Run with tests/test.ps1.
    internal static class ArtTest
    {
        [DllImport("user32.dll")]
        static extern uint GetGuiResources(IntPtr process, uint flags);

        static int checkedFrames, failures, minBorder;
        static int[] pixels = new int[0];

        static void Fail(string why, Pose p, int width)
        {
            if (++failures <= 8)
                Console.Error.WriteLine("{0} {1} phase {2:F2}, angle {3:F2}, {4}px",
                    why, p.Action, p.Phase, p.Angle, width);
        }

        // Inspect the complete alpha mask including antialiased extremities.
        // Count sufficiently opaque pixels to avoid mistaking a shadow for a pet.
        static int Inspect(Bitmap bmp, Pose p)
        {
            int n = bmp.Width;
            if (bmp.Height != n || bmp.PixelFormat != PixelFormat.Format32bppPArgb)
                throw new InvalidOperationException("Unexpected frame format");
            if (pixels.Length < n * n) pixels = new int[n * n];
            BitmapData data = bmp.LockBits(new Rectangle(0, 0, n, n),
                ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            try
            {
                if (data.Stride != n * 4) throw new InvalidOperationException("Unexpected frame stride");
                Marshal.Copy(data.Scan0, pixels, 0, n * n);
            }
            finally { bmp.UnlockBits(data); }

            int opaque = 0, border = n, signature = 1;
            for (int y = 0, i = 0; y < n; ++y)
            {
                int rowDistance = Math.Min(y, n - 1 - y);
                for (int x = 0; x < n; ++x, ++i)
                {
                    int pixel = pixels[i];
                    if (pixel == 0) continue;
                    if (pixel < 0) ++opaque;
                    border = Math.Min(border, Math.Min(rowDistance, Math.Min(x, n - 1 - x)));
                    signature = unchecked(31 * signature + pixel + i);
                }
            }
            if (opaque < n * n / 40) Fail("Empty or too small", p, n);
            if (border == 0) Fail("Pixels touch frame edge", p, n);
            minBorder = Math.Min(minBorder, border);
            ++checkedFrames;
            return signature;
        }

        static void Series(Act action, int width, double angle)
        {
            HashSet<int> variants = new HashSet<int>();
            foreach (double phase in new double[] { 0, .125, .25, .48, .67, .75, .9, 1 })
            {
                Pose pose = new Pose(action, phase, angle);
                try
                {
                    using (Bitmap bmp = Art.Frame(pose, width))
                        variants.Add(Inspect(bmp, pose));
                }
                catch (Exception error)
                {
                    Fail(error.GetType().Name, pose, width);
                    if (failures == 1) Console.Error.WriteLine(error.StackTrace);
                }
            }
            if (variants.Count < 2) Fail("Static sequence", Pose.Sample(action), width);
        }

        static void Suite(int width)
        {
            minBorder = width;
            int start = checkedFrames;
            foreach (Act action in Enum.GetValues(typeof(Act)))
            {
                if (action == Act.Run)
                    for (int i = 0; i < 8; ++i)
                        Series(action, width, Math.PI * i / 4);
                else
                {
                    Series(action, width, Pose.Sample(action).Angle);
                    if (action == Act.Kungfu) Series(action, width, 0);
                }
            }
            Console.WriteLine("{0}px  {1} frames  smallest transparent margin {2}px",
                width, checkedFrames - start, minBorder);
        }

        static long Snapshot(Process self, out uint gdi)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            self.Refresh();
            gdi = GetGuiResources(self.Handle, 0);
            return self.PrivateMemorySize64;
        }

        // Render both laugh views at every frame across a range of display
        // scales. Use the same width-to-bitmap conversion as Desktop.Tick.
        static void LaughSweep()
        {
            int start = checkedFrames;
            foreach (Act action in new[] { Act.Laugh, Act.LaughDown })
            for (int i = 0; i < 120; ++i)
            {
                Pose pose = new Pose(action, i / 120.0, 0);
                // Reuse the decoded frame across sizes, as the desktop does.
                for (int width = 20; width <= 160; width += 4)
                {
                    int n = (int)Math.Round(width * Art.Span / 80.0);
                    try
                    {
                        using (Bitmap bmp = Art.Frame(pose, n))
                            Inspect(bmp, pose);
                    }
                    catch (Exception error) { Fail(error.GetType().Name, pose, n); }
                }
            }
            Console.WriteLine("Laugh sweep  {0} frames", checkedFrames - start);
        }

        static void Check(bool ok, string label)
        {
            if (ok) return;
            ++failures;
            Console.Error.WriteLine("Art test failed: " + label);
        }

        static void AnimationChecks()
        {
            foreach (Act a in new[] { Act.Laugh, Act.LaughDown })
            using (Bitmap first = Art.Frame(new Pose(a, 0, 0), 180))
            using (Bitmap last = Art.Frame(new Pose(a, 1, 0), 180))
                Check(Inspect(first, Pose.Sample(a)) == Inspect(last, Pose.Sample(a)), "continuous wheel-loop seam");
            for (int k = 0; k < 120; ++k)
            {
                Pose up = new Pose(Act.Laugh, k / 120.0, 0);
                Pose down = new Pose(Act.LaughDown, k / 120.0, 0);
                using (Bitmap one = Art.Frame(up, 136))
                using (Bitmap two = Art.Frame(down, 136))
                    Check(Inspect(one, up) != Inspect(two, down), "different up/down attitude");
                foreach (Act intro in new[] { Act.Love, Act.Phone })
                {
                    Pose idle = Motion.IdlePose(intro, Pose.Length[(int)intro] + k / 30.0);
                    Check(idle.Action == (k < 60 ? Act.Laugh : Act.LaughDown) && PoseLibrary.Step(idle) == k,
                          "idle laughter uses the original 120-frame sequence");
                }
            }
            for (int k = 0; k < 24; ++k)
            {
                Pose left = new Pose(Act.Run, k / 24.0, -Math.PI / 2);
                Pose right = new Pose(Act.Run, k / 24.0, Math.PI / 2);
                using (Bitmap one = Art.Frame(left, 180))
                using (Bitmap two = Art.Frame(right, 180))
                    Check(Inspect(one, left) != Inspect(two, right), "running has distinct directions throughout stride");
            }
            for (int k = 0; k < 180; ++k)
            {
                Pose p = Motion.IdlePose(Act.Boxing, k / 30.0);
                Check(p.Action == Act.Boxing && PoseLibrary.Step(p) == k, "boxing uses each frame once in order");
            }
            Console.WriteLine("Verified wheel loops, both standby laughs, boxing and 24 left/right running frame pairs");
        }

        static void AllViews()
        {
            int start = checkedFrames;
            int[] expectedViews = { 5, 1, 64, 1, 1, 1, 1, 1 };
            int[] expectedSteps = { 36, 27, 24, 120, 54, 120, 46, 180 };
            using (Stream data = typeof(PoseLibrary).Assembly.GetManifestResourceStream("poses.bin"))
            using (BinaryReader reader = new BinaryReader(data))
            {
                reader.ReadInt32();
                int count = reader.ReadInt32();
                if (count != expectedSteps.Length)
                    throw new InvalidDataException("Expected eight clips in the shared pose library.");
                for (int a = 0; a < count; a++)
                {
                    int views = reader.ReadInt32(), n = reader.ReadInt32();
                    Check(views == expectedViews[a] && n == expectedSteps[a], "clip shape for " + (Act)a);
                    var signatures = new HashSet<int>();
                    for (int v = 0; v < views; v++)
                    for (int i = 0; i < n; i++)
                    {
                        int len = reader.ReadInt32();
                        data.Seek(len, SeekOrigin.Current);
                        double heading = a == (int)Act.Run ? -2 * Math.PI * v / views :
                                         views > 1 ? -Math.PI * v / (views - 1) : 0;
                        var pose = new Pose((Act)a, (i + .4) / n, heading);
                        if (PoseLibrary.View(pose) != v || PoseLibrary.Step(pose) != i)
                            Fail("Mismatched view or phase", pose, 136);
                        using (Bitmap bmp = Art.Frame(pose, 136))
                        {
                            int hash = Inspect(bmp, pose);
                            if (i == 0 && !signatures.Add(hash)) Fail("Duplicated camera view", pose, 136);
                        }
                    }
                }
            }
            Console.WriteLine("Inspected all {0} embedded frames and checked distinct cameras", checkedFrames - start);
        }

        static int Main()
        {
            Stopwatch timer = Stopwatch.StartNew();
            using (Process self = Process.GetCurrentProcess())
            {
                // Warm up the font and GDI+ caches, then repeat the identical workload.
                Suite(64);
                Suite(Art.Span);
                uint before, after;
                long bytes = Snapshot(self, out before);
                Suite(Art.Span);
                long growth = Snapshot(self, out after) - bytes;
                Console.WriteLine("GDI handles {0} -> {1}, private memory delta {2:F2} MiB",
                    before, after, growth / 1048576.0);
                // GDI+ also owns native heap objects that are not GDI handles.
                // This catches substantial sustained growth, not every small leak.
                if (after > before + 2 || growth > 12 * 1048576)
                {
                    ++failures;
                    Console.Error.WriteLine("Possible native resource leak");
                }
            }
            AllViews();
            AnimationChecks();
            LaughSweep();
            Console.WriteLine("{0} frames, {1} failures, {2:F2}s",
                checkedFrames, failures, timer.Elapsed.TotalSeconds);
            return failures == 0 ? 0 : 1;
        }
    }
}
