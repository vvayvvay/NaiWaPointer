using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace NaiWaPointer
{
    // Build-time only. The icon and the animated pointer share the same artwork.
    internal static class IconMaker
    {
        static readonly int[] Sizes = { 16, 20, 24, 32, 40, 48, 64, 96, 128, 256 };

        static Bitmap Portrait()
        {
            // Frame the eyes and belly even at tray sizes, rounding off the lower edge.
            const int n = 1024;
            Bitmap image = new Bitmap(n, n, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(image))
            using (GraphicsPath clip = new GraphicsPath())
            {
                clip.AddArc(0, 0, n, n, 0, 180);
                clip.AddLine(0, n / 2, 0, 0);
                clip.AddLine(0, 0, n, 0);
                clip.CloseFigure();
                g.SetClip(clip);
                double scale = n / 51.0;
                Art.Draw(g, new Pose(Act.Idle, 0.05, -0.56), n * 0.5, 46 * scale, scale);
            }
            return image;
        }

        static byte[] Encode(Bitmap portrait, int side)
        {
            using (Bitmap bitmap = new Bitmap(side, side, PixelFormat.Format32bppArgb))
            using (MemoryStream stream = new MemoryStream())
            {
                using (Graphics g = Graphics.FromImage(bitmap))
                using (ImageAttributes options = new ImageAttributes())
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    options.SetWrapMode(WrapMode.TileFlipXY);
                    g.DrawImage(portrait, new Rectangle(0, 0, side, side), 0, 0,
                                portrait.Width, portrait.Height, GraphicsUnit.Pixel, options);
                }
                if (side >= 128)
                    bitmap.Save(stream, ImageFormat.Png);
                else
                    WriteBitmap(stream, bitmap);
                return stream.ToArray();
            }
        }

        // Small sizes use 32-bit uncompressed DIBs, supported by the Framework
        // Icon(Stream, width, height) constructor. Each row starts on a DWORD.
        static void WriteBitmap(Stream output, Bitmap image)
        {
            int n = image.Width, stride = (n + 31) / 32 * 4, opaque = 0;
            byte[] mask = new byte[stride * n];
            using (BinaryWriter w = new BinaryWriter(output, System.Text.Encoding.UTF8, true))
            {
                w.Write(40); w.Write(n); w.Write(2 * n);
                w.Write((short)1); w.Write((short)32);
                w.Write(0); w.Write(4 * n * n + mask.Length);
                w.Write(0); w.Write(0); w.Write(0); w.Write(0);
                for (int row = 0; row < n; row++)
                    for (int x = 0; x < n; x++)
                    {
                        Color pixel = image.GetPixel(x, n - 1 - row);
                        w.Write(pixel.ToArgb()); // BGRA, bottom row first
                        if (pixel.A < 128) mask[row * stride + x / 8] |= (byte)(128 >> (x % 8));
                        else opaque++;
                    }
                if (opaque < n * n / 20) throw new InvalidDataException("Empty built-in Idle pose.");
                w.Write(mask);
            }
        }

        static void WriteIcon(string path)
        {
            byte[][] images = new byte[Sizes.Length][];
            using (Bitmap portrait = Portrait())
                for (int i = 0; i < Sizes.Length; i++) images[i] = Encode(portrait, Sizes[i]);

            using (BinaryWriter w = new BinaryWriter(File.Create(path)))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)Sizes.Length);
                int offset = 6 + 16 * Sizes.Length;
                for (int i = 0; i < Sizes.Length; i++)
                {
                    byte size = (byte)(Sizes[i] == 256 ? 0 : Sizes[i]);
                    w.Write(size); w.Write(size); w.Write((short)0);
                    w.Write((short)1); w.Write((short)32);
                    w.Write(images[i].Length); w.Write(offset);
                    offset += images[i].Length;
                }
                foreach (byte[] bytes in images) w.Write(bytes);
            }
        }

        static int Main(string[] args)
        {
            try
            {
                if (args.Length != 1) throw new ArgumentException("Usage: IconMaker.exe output.ico");
                WriteIcon(args[0]);
                return 0;
            }
            catch (Exception error)
            {
                Console.Error.WriteLine(error.Message);
                return 1;
            }
        }
    }
}
