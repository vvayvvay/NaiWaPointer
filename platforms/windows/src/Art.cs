using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Drawing.Imaging;

namespace NaiWaPointer
{
    internal sealed class Art
    {
        public const int Span=180, OriginX=90, OriginY=105;
        const double Pi=Math.PI, Tau=2*Math.PI;
        const int White=0xffffff, Ink=0x181619;
        readonly Graphics g;
        readonly Pose pose;
        readonly double t;
        readonly Act act;
        static float F(double x) {return (float)x;}
        static double Clamp(double x) {return Math.Max(0,Math.Min(1,x));}
        static double Ease(double x) {x=Clamp(x);return x*x*(3-2*x);}
        static double Pulse(double t,double a,double b,double c,double d) {return Ease((t-a)/(b-a))*(1-Ease((t-c)/(d-c)));}
        static Color C(int hex) {return Color.FromArgb(unchecked((int)0xff000000)|hex);}
        static PointF P(double x,double y) {return new PointF(F(x),F(y));}
        Art(Graphics graphics,Pose p)
        {
            g=graphics;pose=p;t=p.Phase;act=p.Action;
        }
        public static Bitmap Frame(Pose p,int pixels)
        {
            Bitmap result=new Bitmap(pixels,pixels,PixelFormat.Format32bppPArgb);
            using(Graphics g=Graphics.FromImage(result))
                Draw(g,p,pixels*OriginX/(double)Span,pixels*OriginY/(double)Span,pixels/(double)Span);
            return result;
        }
        public static void Draw(Graphics g,Pose p,double x,double y,double scale)
        {
            GraphicsState saved=g.Save();
            try
            {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                g.TranslateTransform(F(x),F(y));g.ScaleTransform(F(scale),F(scale));
                new Art(g,p).Paint();
            }
            finally {g.Restore(saved);}
        }
        void Line(int color,double w,double x,double y,double X,double Y)
        {
            using(Pen pen=new Pen(C(color),F(w)){StartCap=LineCap.Round,EndCap=LineCap.Round})
                g.DrawLine(pen,P(x,y),P(X,Y));
        }
        void Text(string text,double x,double y,double size,int color)
        {
            using(Font font=new Font("Microsoft YaHei UI",F(size),FontStyle.Bold,GraphicsUnit.Pixel))
            using(Brush brush=new SolidBrush(C(color)))
            using(StringFormat fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
                g.DrawString(text,font,brush,P(x,y),fmt);
        }
        void Paint()
        {
            double u=Pulse(t,0,.20,.68,1), wave=Math.Sin(t*Tau),x,y;
            for(int i=0;i<6;i++)using(Brush shade=new SolidBrush(Color.FromArgb(7+i*2,65,44,16)))
                g.FillEllipse(shade,-29+i*3,31+i*.75f,58-i*6,10-i*1.2f);
            PoseLibrary.Draw(g,pose);
            if(act==Act.Love && u>.25) {
                Text("…",5,-61,23,Ink);
                for(int k=-1;k<=1;k+=2) for(int i=0;i<2;i++) {
                    x=k*(26+i*5+wave*1.5);
                    Line(Ink,1.5,x,-9,x+k*2,1);
                }
            }
            if((act==Act.Laugh||act==Act.LaughDown) && u>.025)
                for(int i=0;i<2;i++) {
                    // Leave both the upright and bowed faces clear.
                    double a=(t*4.0+i*.5)%1;
                    x=23+16*a;y=-28-36*a;
                    double s=(8.5+3.1*Math.Sin(Pi*a))*Pulse(a,0,.15,.80,1)*Math.Min(1,3*u);
                    if(s>2) {Text("哈",x,y,s+2,White);Text("哈",x,y,s,Ink);}
                }

        }
    }
}
