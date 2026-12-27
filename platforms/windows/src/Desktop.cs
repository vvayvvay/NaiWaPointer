using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace NaiWaPointer
{
    // Small per-pixel-alpha, non-activating window. No hit testing or mouse capture.
    sealed class Desktop : NativeWindow, IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] struct CursorInfo
        {
            internal int Size, Flags;
            internal IntPtr Cursor;
            internal Point Point;
        }
        [StructLayout(LayoutKind.Sequential, Pack=1)] struct Blend
        {
            internal byte Operation, Flags, Alpha, Format;
        }
        [DllImport("user32.dll")] static extern bool GetCursorInfo(ref CursorInfo ci);
        [DllImport("user32.dll")] static extern IntPtr LoadCursor(IntPtr module, IntPtr id);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hwnd, int cmd);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point pt, int flags);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor,int type,out uint x,out uint y);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int w,int h,int flags);
        [DllImport("user32.dll",SetLastError=true)] static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr dest, ref Point point, ref Size size, IntPtr src, ref Point origin, int key, ref Blend blend,int flags);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
        readonly IntPtr text=LoadCursor(IntPtr.Zero,(IntPtr)32513), cross=LoadCursor(IntPtr.Zero,(IntPtr)32515);
        readonly IntPtr dc=CreateCompatibleDC(IntPtr.Zero);
        IntPtr monitor;
        Rectangle bounds;
        double scale=1, checkedDpi = -5;
        bool shown;
        long lastKey=-1;
        Point lastPoint;
        Point? previousDot;
        internal bool RenderFailed {get;private set;}
        public Desktop()
        {
            CreateHandle(new CreateParams{ Caption="NaiWaPointer.Layer", Style=unchecked((int)0x80000000), ExStyle=0x80000|0x20|0x80|0x08000000|0x8});
        }
        protected override void WndProc(ref Message msg)
        {
            if(msg.Msg==0x84) {msg.Result=new IntPtr(-1);return;}
            if(msg.Msg==0x21) {msg.Result=new IntPtr(3);return;}
            base.WndProc(ref msg);
        }
        internal void Hide()
        {
            if(shown) ShowWindow(Handle,0);
            shown=false;lastKey=-1;
        }
        // In the opening stance, pin the exact projected finger to the physical
        // button-down coordinate. Never clamp the anchor to an inset rectangle.
        internal static Point FingerOrigin(Point click, Rectangle screen, int size, ref Pose pose)
        {
            // The widest of the 27 frames reaches 58.58 units behind the fingertip.
            // Allow for rasterization and use a single clearance for the whole press.
            const int stanceWidth=60;
            int clearance=(int)Math.Ceiling(stanceWidth*size/(double)Art.Span);
            pose.Angle=screen.Right-1-click.X < clearance ? 0 : Pose.StanceLeft;
            PointF f=PoseLibrary.Finger(pose);
            return new Point(click.X-(int)Math.Round((Art.OriginX+f.X)*size/Art.Span),
                             click.Y-(int)Math.Round((Art.OriginY+f.Y)*size/Art.Span));
        }
        static double MonitorScale(IntPtr screen)
        {
            uint x,y;
            return GetDpiForMonitor(screen,0,out x,out y)==0 ? x/96.0 : 1;
        }
        internal void Tick(Preferences prefs,Motion motion,double now,bool hidden)
        {
            CursorInfo ci = new CursorInfo(); ci.Size=Marshal.SizeOf(ci);
            if(!GetCursorInfo(ref ci) || ci.Flags!=1 || ci.Cursor==IntPtr.Zero) {motion.FinishWheelCycle(now);Hide();return;}
            Point p = ci.Point;
            IntPtr screen = MonitorFromPoint(p,2);
            if(screen!=monitor || now-checkedDpi>2)
            {
                scale=MonitorScale(screen);
                bounds=Screen.FromPoint(p).Bounds;
                monitor=screen;checkedDpi=now;
            }
            Pose pose=motion.Advance(p,now,scale);
            bool precision=ci.Cursor==text || ci.Cursor==cross;
            bool pin=pose.Action==Act.Kungfu;
            Rectangle clickScreen=bounds;
            double renderScale=scale;
            // A few pixels of hand jitter can cross a monitor seam while still held.
            if(pin && !bounds.Contains(motion.ClickPosition))
            {
                clickScreen=Screen.FromPoint(motion.ClickPosition).Bounds;
                renderScale=MonitorScale(MonitorFromPoint(motion.ClickPosition,2));
            }
            int width=(int)Math.Round(prefs.Width*renderScale);
            int size=(int)Math.Round(width*Art.Span/80.0);
            Point origin;
            if(pin)
                origin=FingerOrigin(motion.ClickPosition,clickScreen,size,ref pose);
            else
            {
                // The crown follows the pointer until the left hand takes over.
                // Keep the pet on the current display near its borders.
                int cx=p.X+(hidden?0:(int)Math.Round(.36*width));
                int cy=p.Y+(int)Math.Round((hidden?.53:.60)*width);
                int pad=(int)Math.Round(.52*width);
                cx=Math.Max(bounds.Left+pad,Math.Min(bounds.Right-pad,cx));
                cy=Math.Max(bounds.Top+(int)Math.Round(.65*width),Math.Min(bounds.Bottom-pad,cy));
                origin=new Point(cx-(int)Math.Round(size*(double)Art.OriginX/Art.Span),
                                 cy-(int)Math.Round(size*(double)Art.OriginY/Art.Span));
            }
            Point? dot=(hidden && prefs.PointGuide && !pin)?new Point(p.X-origin.X,p.Y-origin.Y):(Point?)null;
            Render(prefs,pose,origin,size,precision&&!pin?(byte)158:(byte)255,false,dot);
        }
        internal void Render(Preferences prefs,Pose pose,Point origin,int pixels,byte alpha,bool hiddenTest,Point? dot=null)
        {
            // Cache the exact render step and view. A quantized angle that
            // straddles two headings must never keep an old running frame.
            int frame=PoseLibrary.Step(pose);
            // Text effects can change between atlas frames.
            if(pose.Action==Act.Love || pose.Action==Act.Laugh || pose.Action==Act.LaughDown)
                frame=frame*257+(int)(pose.Phase*256);
            int view=PoseLibrary.View(pose)*2+(pose.Action!=Act.Run && pose.Angle<0?1:0);
            long key=((((long)pose.Action*65536+frame)*256+view)*4096+pixels)*512+alpha;
            if(lastKey!=key || previousDot!=dot)
            {
                using(Bitmap image=Art.Frame(pose,pixels))
                {
                    if(dot.HasValue)
                    {
                        Point c=dot.Value;
                        float r=(float)Math.Max(2,2.25*scale);
                        using(Graphics g=Graphics.FromImage(image)){
                            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                            g.FillEllipse(Brushes.Black,c.X-r-1,c.Y-r-1,2*r+2,2*r+2);
                            g.FillEllipse(Brushes.Gold,c.X-r,c.Y-r,2*r,2*r);
                        }
                    }
                    IntPtr bitmap=image.GetHbitmap(Color.FromArgb(0));
                    IntPtr old=SelectObject(dc,bitmap);
                    try
                    {
                        Point src=Point.Empty; Size sz=image.Size;
                        Blend blend=new Blend{Alpha=alpha,Format=1};
                        if(!UpdateLayeredWindow(Handle,IntPtr.Zero,ref origin,ref sz,dc,ref src,0,ref blend,2))
                        {
                            if(hiddenTest) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
                            RenderFailed=true;Hide(); return;
                        }
                    }
                    finally {SelectObject(dc,old);DeleteObject(bitmap);}
                }
                RenderFailed=false;lastKey=key;previousDot=dot;
            }
            else if(origin!=lastPoint) SetWindowPos(Handle,IntPtr.Zero,origin.X,origin.Y,0,0,0x15);
            lastPoint=origin;
            if(!shown && !hiddenTest)
            {
                SetWindowPos(Handle,new IntPtr(-1),0,0,0,0,0x53); // show without activating
                shown=true;
            }
        }
        public void Dispose() {Hide();DestroyHandle();DeleteDC(dc);}
    }
}
