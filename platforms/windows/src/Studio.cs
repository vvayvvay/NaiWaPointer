using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace NaiWaPointer
{
    internal sealed class Studio : Form
    {
        internal bool Paused, InputAvailable=true, HasAudio=true;
        internal const int WidthD=800,HeightD=526;
        const int Ink=0x26251f,Muted=0x68665e,Gold=0xffcd41,Stage=0xf1f0ec,Paper=0xfdfcf9,LineColor=0xe9e7e0;
        readonly Preferences prefs;
        readonly Action<Command> command;
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly Dictionary<int,RectangleF> hit=new Dictionary<int,RectangleF>();
        // Thumbnail hit targets use their slot indices.
        const int PauseButton=20, QuitButton=21, CarouselButton=22, Smaller=23, Larger=24,
            IdleSound=25, WheelSound=26, Guide=27, Arrow=28, Delay=29,
            TrayButton=30, Preview=31, ViewsButton=32;
        const float GalleryLeft=20,GalleryWidth=WidthD-2*GalleryLeft;
        static readonly Act[] slots={
            Act.Run,Act.Kungfu,Act.Laugh,Act.LaughDown,Act.Idle,Act.Love,Act.Phone,Act.Boxing
        };
        static readonly Dictionary<Act,string> hints=new Dictionary<Act,string>{
            {Act.Run,"跟着鼠标跑，拖动时也会转身"}, {Act.Kungfu,"左键单击或双击，指尖对准落点"},
            {Act.Laugh,"向上滚动，仰头捧腹笑"}, {Act.LaughDown,"向下滚动，低头捧腹笑"},
            {Act.Idle,"鼠标停下，奶蛙也歇一会儿"}, {Act.Love,"待机时，忍着忍着就笑了"},
            {Act.Phone,"闲久了，看看手机再捧腹大笑"},
            {Act.Boxing,"待机时，来一套左右组合拳"}
        };
        int slot,hover=-1;
        double began,alertEnd,last;
        string alert="";
        bool carousel,views,previewPending;
        float scale;
        Bitmap background;
        double Now{get{return clock.Elapsed.TotalSeconds;}}
        Act Selected{get{return slots[slot];}}
        static Color C(int c){return Color.FromArgb(unchecked((int)0xff000000)|c);}
        public Studio(Preferences settings,Action<Command> callback)
        {
            prefs=settings;command=callback;
            FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
            AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;BackColor=C(Paper);KeyPreview=true;
            using(Graphics g=CreateGraphics())
            {
                var area=Screen.FromPoint(Cursor.Position).WorkingArea;
                scale=Math.Min(g.DpiX/96f,Math.Min((area.Width-36f)/WidthD,(area.Height-70f)/HeightD));
            }
            ClientSize=new Size((int)(WidthD*scale),(int)(HeightD*scale));
            float pitch=GalleryWidth/slots.Length;
            for(int i=0;i<slots.Length;i++)
                hit[i]=new RectangleF(GalleryLeft+pitch*i,326,pitch,110);
            hit[PauseButton]=new RectangleF(600,20,82,36);
            hit[QuitButton]=new RectangleF(691,20,83,36);
            hit[CarouselButton]=new RectangleF(26,234,106,36);
            hit[Smaller]=new RectangleF(625,233,40,36);
            hit[Larger]=new RectangleF(735,233,40,36);
            for(int i=0;i<4;i++)hit[i+IdleSound]=new RectangleF(25+i*123,464,112,42);
            hit[Delay]=new RectangleF(518,463,120,44);
            hit[TrayButton]=new RectangleF(650,463,124,44);
            hit[Preview]=new RectangleF(258,15,284,265);
            hit[ViewsButton]=new RectangleF(142,234,96,36);
            began=Now;
        }
        protected override void WndProc(ref Message m)
        {
            if(m.Msg==0x02e0 && IsHandleCreated)
            {
                float factor=((int)m.WParam&65535)/96f;
                base.WndProc(ref m);
                var area=Screen.FromHandle(Handle).WorkingArea;
                scale=Math.Min(factor,Math.Min((area.Width-36f)/WidthD,(area.Height-70f)/HeightD));
                ClientSize=new Size((int)(WidthD*scale),(int)(HeightD*scale));ResetCanvas();return;
            }
            base.WndProc(ref m);
        }
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if(e.CloseReason==CloseReason.UserClosing)
            {e.Cancel=true;command(Command.Hide);return;}
            base.OnFormClosing(e);
        }
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if(WindowState==FormWindowState.Minimized && command!=null) command(Command.Hide);
        }
        protected override void OnVisibleChanged(EventArgs e)
        {
            if(!Visible)previewPending=false;
            base.OnVisibleChanged(e);
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing && background!=null){background.Dispose();background=null;}
            base.Dispose(disposing);
        }
        public void ResetCanvas()
        {
            if(background!=null){background.Dispose();background=null;}
            Invalidate();
        }
        public void Warn(string text){alert=text;alertEnd=Now+3;ResetCanvas();}
        public void Step()
        {
            double time=Now;
            if(time-last<.031)return;
            last=time;
            if(alert!="" && time>alertEnd){alert="";ResetCanvas();}
            if(views)return;
            if(carousel && time-began>=SlideDuration(Selected))Choose(slot+1,false);
            // Audition a manual selection once, when the first laugh actually
            // begins. Replays and automatic slides stay silent.
            if(previewPending && time-began>=Pose.Length[(int)Selected])
            {
                previewPending=false;
                if(prefs.IdleLaughSound && time-began<SlideDuration(Selected))
                    command(Command.TestIdleLaugh);
            }
            Invalidate(new Rectangle((int)(248*scale),0,(int)(304*scale),(int)(285*scale)));
        }
        static double SlideDuration(Act a)
        {
            if(a==Act.Kungfu)return Pose.Length[(int)a]+1;
            return a==Act.Run?4.8:Motion.PlaybackDuration(a);
        }
        void Choose(int index,bool manual)
        {
            command(Command.StopPreview);
            views=false;slot=(index+slots.Length)%slots.Length;began=Now;
            previewPending=HasAudio && manual && Motion.HasFollowUp(Selected) && prefs.IdleLaughSound;
            if(manual)
            {
                carousel=false;
                if(HasAudio && (Selected==Act.Laugh || Selected==Act.LaughDown) && prefs.LaughSound)command(Command.TestLaugh);
            }
            ResetCanvas();
        }
        int Target(Point pt)
        {
            foreach(var item in hit) if(item.Value.Contains(pt.X/scale,pt.Y/scale))return item.Key;
            return -1;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h=Target(e.Location);
            if(hover==h)return;
            hover=h;Cursor=h==-1?Cursors.Default:Cursors.Hand;ResetCanvas();
        }
        protected override void OnMouseLeave(EventArgs e)
        {
            hover=-1;ResetCanvas();base.OnMouseLeave(e);
        }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if(e.Button!=MouseButtons.Left)return;
            int id=Target(e.Location);
            previewPending=false;
            if(id>=0 && id<slots.Length) { Choose(id,true);return; }
            if(!HasAudio && (id==IdleSound || id==WheelSound)) {
                Warn("未载入笑声音频");return;
            }
            switch(id)
            {
                case PauseButton: command(Command.Pause);ResetCanvas();return;
                case QuitButton: command(Command.Exit);return;
                case CarouselButton: views=false;carousel=!carousel;began=Now;ResetCanvas();return;
                case Smaller: prefs.Width=Math.Max(32,prefs.Width-4);break;
                case Larger: prefs.Width=Math.Min(88,prefs.Width+4);break;
                case IdleSound: prefs.IdleLaughSound=!prefs.IdleLaughSound;break;
                case WheelSound: prefs.LaughSound=!prefs.LaughSound;break;
                case Guide: prefs.PointGuide=!prefs.PointGuide;break;
                case Arrow: prefs.HideArrow=!prefs.HideArrow;break;
                case Delay: MenuForDelay();return;
                case TrayButton: command(Command.Hide);return;
                case Preview: Choose(slot,true);return;
                case ViewsButton: views=!views;carousel=false;began=Now;ResetCanvas();return;
                default:return;
            }
            command(Command.Change);ResetCanvas();
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys key)
        {
            switch(key)
            {
                case Keys.Left:case Keys.Up:Choose(slot-1,true);return true;
                case Keys.Right:case Keys.Down:Choose(slot+1,true);return true;
                case Keys.Space:Choose(slot,true);return true;
                case Keys.Escape:command(Command.Hide);return true;
            }
            return base.ProcessCmdKey(ref msg,key);
        }
        void MenuForDelay()
        {
            var menu=new ContextMenuStrip();
            menu.Items.Add("鼠标静止多久后进入待机？").Enabled=false;
            var choices=new SortedSet<int>{4,8,18,30,60,120,300,prefs.Rest};
            foreach(int seconds in choices)
            {
                var item=new ToolStripMenuItem(seconds+" 秒"+(seconds==8?"（默认）":"")){Checked=seconds==prefs.Rest};
                item.Click+=delegate {prefs.Rest=seconds;command(Command.Change);ResetCanvas();};
                menu.Items.Add(item);
            }
            menu.Closed+=delegate {BeginInvoke(new Action(menu.Dispose));};
            menu.Show(Cursor.Position);
        }
        static void Round(Graphics g,int color,float x,float y,float w,float h,float radius)
        {
            float r=radius*2;
            using(GraphicsPath path=new GraphicsPath())
            using(Brush b=new SolidBrush(C(color)))
            {
                path.AddArc(x,y,r,r,180,90);path.AddArc(x+w-r,y,r,r,270,90);
                path.AddArc(x+w-r,y+h-r,r,r,0,90);path.AddArc(x,y+h-r,r,r,90,90);
                path.CloseFigure();g.FillPath(b,path);
            }
        }
        static void Txt(Graphics g,string text,float x,float y,float size,int color,bool bold=false,bool center=false)
        {
            using(Font font=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
            using(StringFormat fmt=new StringFormat{Alignment=center?StringAlignment.Center:StringAlignment.Near,LineAlignment=StringAlignment.Center})
            using(Brush b=new SolidBrush(C(color)))g.DrawString(text,font,b,x,y,fmt);
        }
        void Btn(Graphics g,int id,string label,int fill,int color,bool strong=false)
        {
            RectangleF r=hit[id];
            Round(g,hover==id?(fill==Ink?0x47463d:0xffdf76):fill,r.X,r.Y,r.Width,r.Height,r.Height/2);
            Txt(g,label,r.X+r.Width/2,r.Y+r.Height/2,13,color,strong,true);
        }
        void Toggle(Graphics g,int id,string label,bool on)
        {
            RectangleF r=hit[id];
            float y=r.Y+21;
            if(hover==id)Round(g,Stage,r.X-5,r.Y,r.Width+6,r.Height,12);
            Round(g,on?Gold:0xd6d5cf,r.X+1,y-10,35,20,10);
            Round(g,on?Ink:Paper,r.X+(on?19:4),y-7,14,14,7);
            Txt(g,label,r.X+43,y,13,Ink,true);
        }
        static void Quality(Graphics g)
        {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        }
        void LayoutArt(Graphics g)
        {
            g.Clear(C(Paper));Quality(g);
            using(SolidBrush b=new SolidBrush(C(Stage)))g.FillRectangle(b,0,0,WidthD,284);
            using(SolidBrush b=new SolidBrush(C(0xe1dfd8)))
                for(int y=12;y<280;y+=18) for(int x=195;x<600;x+=18)
                    if((x-400)*(x-400)+(y-148)*(y-148)<39200)g.FillEllipse(b,x,y,1.65f,1.65f);
            Round(g,Paused?0xa4a298:0x30a274,32,34,9,9,4.5f);
            Txt(g,Paused?"已暂停":"运行中",48,38,13,Ink,true);
            Btn(g,PauseButton,Paused?"继续":"暂停",Paper,Ink,true);Btn(g,QuitButton,"退出",Paper,Ink);
            Txt(g,views?"三视图":Pose.Labels[(int)Selected],27,123,29,Ink,true);
            Txt(g,views?"正面  ·  侧面  ·  背面":hints[Selected],30,162,15,Muted);
            if(!views)
            {
                if(Selected==Act.Kungfu)Txt(g,"按住不动，保持亮掌",30,185,15,Muted);
                if(Selected==Act.Idle)Txt(g,"静止 "+prefs.Rest+" 秒后进入待机",30,185,15,Muted);
                if(Motion.HasFollowUp(Selected))Txt(g,"先仰头笑，再低头笑",30,185,15,Muted);
                if(Selected==Act.Boxing)Txt(g,"打完收拳，移动鼠标即可打断",30,185,15,Muted);
            }
            Btn(g,CarouselButton,carousel?"停止轮播":"自动轮播",carousel?Gold:Paper,Ink,true);
            Btn(g,ViewsButton,views?"返回动作":"三视图",views?Gold:Paper,Ink,true);
            Txt(g,"光标大小",699,215,12,Muted,false,true);
            Round(g,Paper,625,233,150,36,18);
            Btn(g,Smaller,"−",Paper,Ink,true);Btn(g,Larger,"＋",Paper,Ink,true);
            Txt(g,prefs.Width+" px",700,251,14,Ink,true,true);
            Txt(g,"动作图鉴",28,309,16,Ink,true);
            if(alert!="")Txt(g,alert,115,309,13,0x86631a);
            else if(!InputAvailable)Txt(g,"鼠标输入暂不可用",115,309,13,0x86631a);
            else Txt(g,"单击预览，方向键切换，空格键重播",115,309,13,Muted);
            for(int i=0;i<slots.Length;i++)
            {
                RectangleF r=hit[i]; float x=r.X+r.Width/2,y=r.Y+49;
                Act a=slots[i];
                bool selected=i==slot && !views;
                if(i==hover)Round(g,Stage,x-46,r.Y+3,92,106,16);
                if(selected)
                {
                    using(Brush b=new SolidBrush(C(Gold)))g.FillEllipse(b,x-30,y+14,60,19);
                }
                var save=g.Save();
                g.SetClip(r);
                Art.Draw(g,Pose.Sample(a),x,y,.65);
                g.Restore(save);
                Txt(g,Pose.Labels[(int)a],x,y+44,13.5f,selected?Ink:0x56554f,selected,true);
            }
            using(Pen pen=new Pen(C(LineColor),1))g.DrawLine(pen,25,445,775,445);
            if(HasAudio) {
                Toggle(g,IdleSound,"待机笑声",prefs.IdleLaughSound);
                Toggle(g,WheelSound,"滚轮笑声",prefs.LaughSound);
            }
            else Txt(g,"未载入笑声音频",32,485,13,Muted,true);
            Toggle(g,Guide,"定位点",prefs.PointGuide);Toggle(g,Arrow,"隐藏箭头",prefs.HideArrow);
            Btn(g,Delay,prefs.Rest+" 秒后待机",Stage,Ink);Btn(g,TrayButton,"收进托盘",Ink,Paper,true);
        }
        internal void PaintAt(Graphics g,float factor,double time)
        {
            Quality(g);
            var state=g.Save();g.ScaleTransform(factor,factor);
            LayoutArt(g);DrawHero(g,time);g.Restore(state);
        }
        void DrawHero(Graphics g,double elapsed)
        {
            if(views)
            {
                for(int j=0;j<3;j++)
                {
                    var state=g.Save();g.TranslateTransform(293+j*107,151);g.ScaleTransform(1.72f,1.72f);
                    PoseLibrary.Draw(g,new Pose(Act.Idle,0,-j*Math.PI/2));g.Restore(state);
                }
                return;
            }
            var saved=g.Save();g.SetClip(new RectangleF(248,0,304,284));
            Pose p;
            if(Motion.IsRoutine(Selected))
                p=Motion.IdlePose(Selected,elapsed%SlideDuration(Selected));
            else
            {
                p=Pose.Sample(Selected);
                double duration=Pose.Length[(int)Selected];
                double period=Selected==Act.Kungfu?SlideDuration(Selected):duration;
                p.Phase=Math.Min(1,elapsed%period/duration);
                if(Selected==Act.Run)p.Angle=elapsed*2*Math.PI/SlideDuration(Selected);
            }
            double zoom=Motion.HasFollowUp(Selected)||Selected==Act.Laugh||Selected==Act.LaughDown?2:2.32;
            Art.Draw(g,p,400,163,zoom);
            g.Restore(saved);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            if(background==null)
            {
                background=new Bitmap(Math.Max(1,ClientSize.Width),Math.Max(1,ClientSize.Height));
                using(Graphics g=Graphics.FromImage(background)){g.ScaleTransform(scale,scale);LayoutArt(g);}
            }
            e.Graphics.DrawImageUnscaled(background,0,0);Quality(e.Graphics);e.Graphics.ScaleTransform(scale,scale);
            DrawHero(e.Graphics,Now-began);
        }
    }
}
