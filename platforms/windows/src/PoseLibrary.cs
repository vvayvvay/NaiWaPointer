using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace NaiWaPointer
{
    // NAI2 stores a complete 360-degree running cycle and per-frame finger positions.
    internal static class PoseLibrary
    {
        const int Capacity = 64;
        static readonly Stream Data;
        static readonly Clip[] Clips;
        static readonly PointF[] FingerTrack;
        static readonly LinkedList<Frame> Recent = new LinkedList<Frame>();
        static readonly ImageAttributes Edges = new ImageAttributes();
        static byte[] scratch = new byte[0];

        sealed class Frame
        {
            public long Offset;
            public int Length;
            public Bitmap Pixels;
            public LinkedListNode<Frame> Node;
        }

        sealed class Clip
        {
            public readonly int Views, Steps;
            public readonly Frame[] Frames;

            public Clip(BinaryReader reader)
            {
                Views = reader.ReadInt32();
                Steps = reader.ReadInt32();
                long count = (long)Views * Steps;
                if (Views < 1 || Steps < 1 || count > (Data.Length - Data.Position) / 4)
                    throw new InvalidDataException("Invalid pose counts in poses.bin.");
                Frames = new Frame[checked((int)count)];
                for (int i = 0; i < Frames.Length; i++)
                {
                    int length = reader.ReadInt32();
                    if (length <= 0 || length > Data.Length - Data.Position)
                        throw new InvalidDataException("Invalid frame length in poses.bin.");
                    Frames[i] = new Frame { Offset = Data.Position, Length = length };
                    Data.Position += length;
                }
            }
        }

        static PoseLibrary()
        {
            // The resource is a seekable view of the assembly. Only read the
            // index here, keeping compressed PNG bytes out of the managed heap.
            Data = typeof(PoseLibrary).Assembly.GetManifestResourceStream("poses.bin");
            if (Data == null || !Data.CanSeek)
                throw new InvalidDataException("Missing embedded poses.bin.");
            using (BinaryReader reader = new BinaryReader(Data, System.Text.Encoding.ASCII, true))
            {
                if (reader.ReadUInt32() != 0x3249414e) // NAI2 in little-endian order
                    throw new InvalidDataException("Unsupported pose library.");
                int count = reader.ReadInt32();
                if (count != Enum.GetValues(typeof(Act)).Length)
                    throw new InvalidDataException("Action count does not match poses.bin.");
                Clips = new Clip[count];
                for (int i = 0; i < count; i++) Clips[i] = new Clip(reader);
                if (Clips[(int)Act.Run].Views!=Motion.RunViews)
                    throw new InvalidDataException("Unexpected running camera count.");
                if (reader.ReadUInt32() != 0x31504954 || reader.ReadInt32()!=Clips[(int)Act.Kungfu].Steps)
                    throw new InvalidDataException("Missing fingertip projections.");
                FingerTrack = new PointF[Clips[(int)Act.Kungfu].Steps];
                for (int i=0; i<FingerTrack.Length; i++)
                {
                    float x=reader.ReadSingle(), y=reader.ReadSingle();
                    if (!(x>0 && x<60 && y<0 && y>-60))
                        throw new InvalidDataException("Invalid fingertip.");
                    FingerTrack[i]=new PointF(x,y);
                }
                if (Data.Position != Data.Length)
                    throw new InvalidDataException("Unexpected trailing bytes in poses.bin.");
            }
            Edges.SetWrapMode(WrapMode.TileFlipXY);
        }

        static Bitmap Decode(Frame frame)
        {
            if (scratch.Length < frame.Length) scratch = new byte[frame.Length];
            Data.Position = frame.Offset;
            for (int pos = 0; pos < frame.Length; )
            {
                int read = Data.Read(scratch, pos, frame.Length - pos);
                if (read <= 0) throw new EndOfStreamException();
                pos += read;
            }
            using (MemoryStream png = new MemoryStream(scratch, 0, frame.Length, false))
            using (Image source = Image.FromStream(png, false, true))
            {
                if (source.Width != source.Height)
                    throw new InvalidDataException("Expected a square pose frame.");
                // Own the decoded pixels independently of the PNG stream. Premultiply
                // alpha before resampling so transparent edges keep their colour.
                Bitmap pixels = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppPArgb);
                try
                {
                    using (Graphics copy = Graphics.FromImage(pixels))
                    {
                        copy.CompositingMode = CompositingMode.SourceCopy;
                        copy.DrawImageUnscaled(source, 0, 0);
                    }
                    return pixels;
                }
                catch { pixels.Dispose(); throw; }
            }
        }

        static Bitmap GetPixels(Frame frame)
        {
            if (frame.Node == null)
            {
                if (Recent.Count == Capacity)
                {
                    Frame oldest = Recent.Last.Value;
                    Recent.RemoveLast();
                    oldest.Node = null;
                    oldest.Pixels.Dispose();
                    oldest.Pixels = null;
                }
                frame.Pixels = Decode(frame);
                frame.Node = Recent.AddFirst(frame);
            }
            else if (frame.Node != Recent.First)
            {
                Recent.Remove(frame.Node);
                Recent.AddFirst(frame.Node);
            }
            return frame.Pixels;
        }

        public static int Step(Pose p)
        {
            int n=Clips[(int)p.Action].Steps;
            return Math.Max(0,Math.Min((int)(p.Phase*n+1e-9),n-1));
        }
        public static PointF Finger(Pose p)
        {
            if(p.Action!=Act.Kungfu)throw new ArgumentException("Expected opening stance");
            PointF pt=FingerTrack[Step(p)];
            if(p.Angle < -1)pt.X=-pt.X;
            return pt;
        }
        public static int View(Pose p)
        {
            Clip c=Clips[(int)p.Action];
            double a=Math.IEEERemainder(p.Angle,2*Math.PI);
            if(p.Action==Act.Run)
                return ((int)Math.Round(-a*c.Views/(2*Math.PI))+c.Views)%c.Views;
            return (int)Math.Floor(Math.Abs(a)/Math.PI*(c.Views-1)+.5);
        }
        public static void Draw(Graphics g, Pose p)
        {
            Clip clip = Clips[(int)p.Action];
            bool mirror = p.Action==Act.Kungfu ? p.Angle < -1 :
                p.Action!=Act.Run && clip.Views>1 && p.Angle>0;
            Frame frame = clip.Frames[View(p)*clip.Steps+Step(p)];

            // Keep the selected bitmap alive throughout DrawImage, even if two
            // surfaces request different frames concurrently.
            lock (Recent)
            {
                Bitmap pixels = GetPixels(frame);
                GraphicsState saved = g.Save();
                try
                {
                    if (mirror) g.ScaleTransform(-1, 1);
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(pixels, new Rectangle(-62, -62, 124, 124),
                                0, 0, pixels.Width, pixels.Height, GraphicsUnit.Pixel, Edges);
                }
                finally { g.Restore(saved); }
            }
        }
    }
}
