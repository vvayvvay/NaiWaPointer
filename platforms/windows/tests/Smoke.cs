using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Windows.Forms;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.IO;
using System.Security.Cryptography;
using NaiWaPointer;

class Smoke
{
    [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool DrawIconEx(IntPtr dc,int x,int y,IntPtr icon,int width,int height,int step,IntPtr brush,uint flags);
    [DllImport("user32.dll")] static extern bool DestroyCursor(IntPtr cursor);

    static void BlankPointer()
    {
        IntPtr handle=PointerMark.MakeCursor();
        try{
            if(handle==IntPtr.Zero)throw new Exception("Could not create transparent cursor");
            foreach(Color color in new[]{Color.Black,Color.White,Color.DeepSkyBlue}){
                using(Bitmap bmp=new Bitmap(64,64,PixelFormat.Format24bppRgb)){
                    using(Graphics g=Graphics.FromImage(bmp)){
                        g.Clear(color);IntPtr dc=g.GetHdc();
                        try{if(!DrawIconEx(dc,0,0,handle,64,64,0,IntPtr.Zero,3))throw new Exception("DrawIconEx failed");}
                        finally{g.ReleaseHdc(dc);}
                    }
                    for(int y=0;y<64;y++)for(int x=0;x<64;x++)
                        if(bmp.GetPixel(x,y).ToArgb()!=color.ToArgb())throw new Exception("Pointer left visible pixels");
                }
            }
        }finally{if(handle!=IntPtr.Zero)DestroyCursor(handle);}
        Console.WriteLine("Transparent pointer changed zero pixels on three backgrounds.");
    }

    static void Anchors()
    {
        int count=0;double worst=0;
        int steps=PoseLibrary.Step(new Pose(Act.Kungfu,1,0))+1;
        if(PoseLibrary.Finger(Pose.Sample(Act.Kungfu)).X >= 0)
            throw new Exception("Stance preview must point left");
        foreach(Rectangle display in new[]{new Rectangle(-1920,-80,1920,1080),new Rectangle(1920,0,2560,1440)})
        foreach(int size in new[]{72,135,162,198,203,243,324,396})
        {
            int edgePixels=(size+2)/3; // At 88 px and 100% DPI, only the last 66 columns face right.
            foreach(int gap in new[]{display.Width-1,display.Width/2,edgePixels,edgePixels-1,0})
            for(int i=0;i<steps;i++)
            {
                Point click=new Point(display.Right-1-gap,gap==0 ? display.Bottom-1 : display.Top+130);
                Pose p=new Pose(Act.Kungfu,i==steps-1?1:(i+.5)/steps,Pose.StanceLeft);
                Point origin=Desktop.FingerOrigin(click,display,size,ref p);
                PointF tip=PoseLibrary.Finger(p);
                if(gap < edgePixels ? tip.X <= 0 : tip.X >= 0)
                    throw new Exception("Wrong fingertip direction at gap "+gap+" in frame "+i);
                double xx=(Art.OriginX+tip.X)*size/Art.Span,yy=(Art.OriginY+tip.Y)*size/Art.Span;
                double error=Math.Max(Math.Abs(click.X-origin.X-xx),Math.Abs(click.Y-origin.Y-yy));
                if(error>.501) throw new Exception("Detached finger");
                worst=Math.Max(error,worst);
                using(Bitmap bmp=Art.Frame(p,size)){
                    int x=click.X-origin.X,y=click.Y-origin.Y;
                    bool found=false;
                    for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++)
                        if(bmp.GetPixel(x+dx,y+dy).A>=110)found=true;
                    if(!found)throw new Exception("Finger does not touch the anchor");
                }
                ++count;
            }
        }
        Console.WriteLine("Fingertip anchors {0}, max rounding {1:F3}px per axis",count,worst);
    }

    const BindingFlags PrivateInstance=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.DeclaredOnly;
    static readonly MethodInfo ClickMethod=typeof(Studio).GetMethod("OnMouseClick",PrivateInstance);
    static readonly MethodInfo KeyMethod=typeof(Studio).GetMethod("ProcessCmdKey",PrivateInstance);
    static readonly PropertyInfo Selection=typeof(Studio).GetProperty("Selected",PrivateInstance);
    static readonly PropertyInfo Now=typeof(Studio).GetProperty("Now",PrivateInstance);
    static readonly FieldInfo Began=typeof(Studio).GetField("began",PrivateInstance);
    static readonly FieldInfo Last=typeof(Studio).GetField("last",PrivateInstance);
    const float PreviewScale=1.5f;
    // Advance the hidden form without sending system input or waiting in real time.
    static void StepAt(Studio studio,double elapsed)
    {
        Began.SetValue(studio,(double)Now.GetValue(studio,null)-elapsed);
        Last.SetValue(studio,-1.0);
        studio.Step();
    }
    static void ClickAt(Studio studio,double x,double y,MouseButtons button=MouseButtons.Left)
    {
        double scale=studio.ClientSize.Width/(double)Studio.WidthD;
        MouseEventArgs click=new MouseEventArgs(button,1,(int)Math.Round(x*scale),(int)Math.Round(y*scale),0);
        ClickMethod.Invoke(studio,new object[]{click});
    }
    static Act Press(Studio studio,Keys key)
    {
        if(!(bool)KeyMethod.Invoke(studio,new object[]{new Message(),key}))
            throw new Exception("Gallery key not handled: "+key);
        return (Act)Selection.GetValue(studio,null);
    }
    static readonly Act[] ExpectedSlots={
        Act.Run,Act.Kungfu,Act.Laugh,Act.LaughDown,Act.Idle,Act.Love,Act.Phone,Act.Boxing
    };
    static double SlotCenter(Act action)
    {
        return 20+760.0*(Array.IndexOf(ExpectedSlots,action)+.5)/ExpectedSlots.Length;
    }
    static void SelectAction(Studio studio,Act action)
    {
        ClickAt(studio,SlotCenter(action),375);
        if((Act)Selection.GetValue(studio,null)!=action)throw new Exception("Expected thumbnail: "+action);
    }
    static void Gallery(Studio studio,Bitmap bmp,Graphics g)
    {
        if(studio.AllowDrop)throw new Exception("Gallery must not accept dropped files");
        Act[] expected=ExpectedSlots;
        if(Enum.GetValues(typeof(Act)).Length!=expected.Length)throw new Exception("Action count mismatch");
        foreach(Act a in Enum.GetValues(typeof(Act)))
            if(Array.IndexOf(expected,a)<0)throw new Exception("Missing thumbnail: "+a);

        const float factor=PreviewScale;
        for(int i=0;i<expected.Length;i++)
        {
            Act actual=expected[i];
            double x=SlotCenter(actual),y=375;
            SelectAction(studio,actual);
            studio.PaintAt(g,factor,.28);
            g.Flush();
            // Look above the selection marker and away from the caption.
            int ink=0;
            for(int dy=-30;dy<=6;dy+=2)
            for(int dx=-27;dx<=27;dx+=2)
            {
                Color c=bmp.GetPixel((int)((x+dx)*factor),(int)((y+dy)*factor));
                if(c.R<230 || c.G<230 || c.B<230)ink++;
            }
            if(ink<8)throw new Exception("Blank thumbnail: "+actual);
            if(actual==Act.Kungfu)
            {
                double duration=Pose.Length[(int)actual];
                Rectangle preview=new Rectangle(390,32,420,365);
                studio.PaintAt(g,factor,duration+.05);
                g.Flush();
                using(Bitmap held=bmp.Clone(preview,PixelFormat.Format32bppArgb))
                {
                    studio.PaintAt(g,factor,duration+.95);
                    g.Flush();
                    for(int py=0;py<preview.Height;py+=5)
                    for(int px=0;px<preview.Width;px+=5)
                        if(held.GetPixel(px,py).ToArgb()!=bmp.GetPixel(preview.X+px,preview.Y+py).ToArgb())
                            throw new Exception("Opening stance does not hold its last frame");
                }
            }
            if(Press(studio,Keys.Down)!=expected[(i+1)%expected.Length] || Press(studio,Keys.Up)!=actual)
                throw new Exception("Incorrect vertical navigation: "+actual);
            if(Press(studio,Keys.Right)!=expected[(i+1)%expected.Length] || Press(studio,Keys.Left)!=actual ||
               Press(studio,Keys.Space)!=actual)throw new Exception("Incorrect horizontal navigation: "+actual);
        }
        ClickAt(studio,79,252);
        foreach(Act expectedSlide in expected)
        {
            StepAt(studio,100);
            if((Act)Selection.GetValue(studio,null)!=expectedSlide)
                throw new Exception("Carousel skipped "+expectedSlide);
        }
        Console.WriteLine("Gallery: {0} thumbnails, keyboard navigation, held stance and carousel.",expected.Length);
    }

    static void Expect(List<Command> commands,params Command[] expected)
    {
        if(!System.Linq.Enumerable.SequenceEqual(commands,expected))
            throw new Exception("Expected ["+String.Join(", ",expected)+"], got ["+String.Join(", ",commands)+"]");
        commands.Clear();
    }

    // Use a command recorder in place of the live sound player and preference
    // writer. This also checks that a preview stays silent after interruption.
    static void Previews(Studio studio,Preferences prefs,List<Command> commands)
    {
        commands.Clear();
        if(!prefs.IdleLaughSound || !prefs.LaughSound)throw new Exception("Incorrect sound defaults");
        SelectAction(studio,Act.Laugh);
        Expect(commands,Command.StopPreview,Command.TestLaugh);
        SelectAction(studio,Act.Phone);
        ClickAt(studio,SlotCenter(Act.Run),375,MouseButtons.Right);
        if((Act)Selection.GetValue(studio,null)!=Act.Phone)throw new Exception("Right click changed the preview");
        StepAt(studio,3.0);
        Expect(commands,Command.StopPreview,Command.TestIdleLaugh);

        SelectAction(studio,Act.Phone);
        StepAt(studio,1.0);
        ClickAt(studio,81,485);
        if(prefs.IdleLaughSound || !prefs.LaughSound)throw new Exception("Idle toggle changed wheel setting");
        StepAt(studio,3.0);
        Expect(commands,Command.StopPreview,Command.Change);
        SelectAction(studio,Act.Phone);
        StepAt(studio,3.0);
        Expect(commands,Command.StopPreview);
        SelectAction(studio,Act.LaughDown);
        Expect(commands,Command.StopPreview,Command.TestLaugh);
        ClickAt(studio,81,485);
        if(!prefs.IdleLaughSound || !prefs.LaughSound)throw new Exception("Idle toggle did not restore sound");
        ClickAt(studio,204,485);
        if(!prefs.IdleLaughSound || prefs.LaughSound)throw new Exception("Wheel toggle changed idle setting");
        Expect(commands,Command.Change,Command.Change);

        foreach(Act action in new[]{Act.Love,Act.Phone})
        {
            SelectAction(studio,action);
            double intro=action==Act.Love?2.1:2.7;
            StepAt(studio,intro-.4);
            Expect(commands,Command.StopPreview);
            StepAt(studio,intro+.1);
            StepAt(studio,intro+2.1);
            StepAt(studio,intro+4.2);
            Expect(commands,Command.TestIdleLaugh);
        }
        SelectAction(studio,Act.Boxing);
        StepAt(studio,3.0);
        StepAt(studio,6.1);
        Expect(commands,Command.StopPreview);
        SelectAction(studio,Act.Phone);
        StepAt(studio,1.0);
        SelectAction(studio,Act.Laugh);
        StepAt(studio,3.0);
        Expect(commands,Command.StopPreview,Command.StopPreview);
        ClickAt(studio,204,485);
        Press(studio,Keys.Space);
        Press(studio,Keys.Right);
        Expect(commands,Command.Change,Command.StopPreview,Command.TestLaugh,Command.StopPreview,Command.TestLaugh);
        SelectAction(studio,Act.Love);
        ClickAt(studio,79,252);
        StepAt(studio,5.5);
        if((Act)Selection.GetValue(studio,null)!=Act.Love)throw new Exception("Carousel cut the idle laugh short");
        StepAt(studio,6.3);
        StepAt(studio,3.0);
        if((Act)Selection.GetValue(studio,null)!=Act.Phone)throw new Exception("Carousel skipped phone");
        StepAt(studio,6.8);
        StepAt(studio,5.9);
        if((Act)Selection.GetValue(studio,null)!=Act.Boxing)throw new Exception("Carousel cut the combination short");
        StepAt(studio,6.1);
        if((Act)Selection.GetValue(studio,null)!=Act.Run)throw new Exception("Carousel added a laugh after boxing");
        Expect(commands,Command.StopPreview,Command.StopPreview,Command.StopPreview,Command.StopPreview);
        Console.WriteLine("Verified separate sound settings, delayed idle previews, cancellation and silent carousel.");
    }

    static void Resources(string[] args)
    {
        Assembly app=typeof(Voice).Assembly;
        int index=Array.IndexOf(args,"--audio-dir");
        if(index<0 || index+1>=args.Length || !Directory.Exists(args[index+1]))
            throw new ArgumentException("Expected --audio-dir pointing to the packaged audio sources.");
        string dir=args[index+1];
        var files=new Dictionary<string,string> {
            {"poses.bin","../../shared/poses.bin"}, {"pointer.ico","build/pointer.ico"},
            {"LICENSE.md","../../LICENSE.md"}, {"NOTICE.md","../../NOTICE.md"},
            {"laugh.wav",Path.Combine(dir,"laugh-full.wav")},
            {"laugh-license.txt",Path.Combine(dir,"LICENCE")},
            {"laugh-source.txt",Path.Combine(dir,"laugh-source.txt")}
        };
        if(!new HashSet<string>(app.GetManifestResourceNames()).SetEquals(files.Keys))
            throw new Exception("Unexpected packaged resources. Rebuild with the laugh audio, license and source notice.");
        using(var hash=SHA256.Create())
        foreach(var file in files)
        using(Stream resource=app.GetManifestResourceStream(file.Key))
        using(Stream source=File.OpenRead(file.Value))
            if(source.Length==0 || !System.Linq.Enumerable.SequenceEqual(hash.ComputeHash(source),hash.ComputeHash(resource)))
                throw new Exception("Embedded resource mismatch: "+file.Key);
        using(Voice voice=new Voice())
            if(!voice.Available)throw new Exception("Packaged laugh could not be loaded");
        using(Icon i=new Icon(app.GetManifestResourceStream("pointer.ico"),32,32))
            Console.WriteLine("Verified embedded laugh, license, source notice and {0} icon.",i.Size);
    }

    static Preferences ReadSettings(string path)
    {
        Preferences settings=new Preferences(path);
        settings.Read();
        return settings;
    }

    static void SoundSettings()
    {
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".ini");
        try {
            Preferences settings=ReadSettings(path);
            if(!settings.LaughSound || !settings.IdleLaughSound)throw new Exception("New install should enable both sounds");
            File.WriteAllLines(path,new[]{"idleLaugh=1","laugh=0"});
            settings=ReadSettings(path);
            if(settings.LaughSound || !settings.IdleLaughSound)throw new Exception("Setting order changed idle sound");
            File.WriteAllLines(path,new[]{"width=88","rest=9","laugh=0","sound=1","mark=0","guide=1"});
            settings=ReadSettings(path);
            if(settings.Width!=88 || settings.Rest!=9 || settings.IdleLaughSound || settings.LaughSound ||
               settings.HideArrow || !settings.PointGuide)throw new Exception("Legacy settings changed");
            foreach(bool wheel in new[]{false,true})
            foreach(bool idle in new[]{false,true})
            {
                settings.LaughSound=wheel;
                settings.IdleLaughSound=idle;
                if(!settings.Save())throw new Exception("Write preferences");
                settings=ReadSettings(path);
                if(settings.LaughSound!=wheel || settings.IdleLaughSound!=idle || File.ReadAllText(path).Contains("sound="))
                    throw new Exception("Laugh settings not persisted independently");
            }
        } finally { if(File.Exists(path))File.Delete(path); }
    }

    [STAThread]
    public static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Resources(args);
        BlankPointer();Anchors();SoundSettings();
        Preferences prefs=new Preferences();
        bool screenshots=Array.IndexOf(args,"--screenshots")>=0;
        var commands=new List<Command>();
        using(Studio studio=new Studio(prefs,commands.Add){HasAudio=true})
        using(Bitmap bmp=new Bitmap((int)(Studio.WidthD*PreviewScale),(int)(Studio.HeightD*PreviewScale)))
        using(Graphics g=Graphics.FromImage(bmp))
        {
            studio.PaintAt(g,PreviewScale,.73);
            if(screenshots)bmp.Save("build/控制面板.png",ImageFormat.Png);
            ClickAt(studio,185,245);
            studio.PaintAt(g,PreviewScale,0);
            if(screenshots)bmp.Save("build/三视图面板.png",ImageFormat.Png);
            Gallery(studio,bmp,g);
            // Exercise previews and the unavailable-audio fallback without playing sound.
            Previews(studio,prefs,commands);
            studio.HasAudio=false;
            commands.Clear();
            ClickAt(studio,81,485);
            ClickAt(studio,204,485);
            Expect(commands);
            if(!prefs.IdleLaughSound || !prefs.LaughSound)throw new Exception("Unavailable audio changed sound settings");
            SelectAction(studio,Act.Laugh);
            Expect(commands,Command.StopPreview);
            SelectAction(studio,Act.Phone);
            StepAt(studio,3.0);
            Expect(commands,Command.StopPreview);
        }
        using(Desktop overlay=new Desktop())
        {
            int n=0;
            Stopwatch w=Stopwatch.StartNew();
            foreach(Act a in Enum.GetValues(typeof(Act)))for(int i=0;i<10;i++)
            {
                overlay.Render(prefs,new Pose(a,i/10.0,-.5),new Point(-3000,-3000),135,255,true);n++;
            }
            if(IsWindowVisible(overlay.Handle))throw new Exception("Unexpected visible layer");
            Console.WriteLine("Hidden Windows compositor, "+n+" frames in "+w.ElapsedMilliseconds+"ms");
        }
        Console.WriteLine("PASS");
    }
}
