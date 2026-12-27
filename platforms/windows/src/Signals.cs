using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace NaiWaPointer
{
    // A message-only window receives copies of mouse packets. It never takes
    // focus, consumes the original event or registers for keyboard input.
    internal sealed class Signals : NativeWindow, IDisposable
    {
        public event Action<int, bool> Button;
        public event Action<int> Wheel;
        public bool InputAvailable { get; private set; }

        bool disposed;

        public Signals()
        {
            CreateHandle(new CreateParams { Parent = new IntPtr(-3) }); // HWND_MESSAGE
            InputAvailable = Subscribe(0x100, Handle); // RIDEV_INPUTSINK
        }

        [StructLayout(LayoutKind.Sequential)]
        struct RawDevice
        {
            public ushort Page, Usage;
            public uint Flags;
            public IntPtr Target;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct RawPacket
        {
            public uint Type, Size;
            public IntPtr Device, WParam;
            // RAWMOUSE starts with a USHORT followed by a DWORD-aligned union.
            public ushort Flags, Padding, Buttons;
            public short Delta;
            public uint RawButtons;
            public int X, Y;
            public uint Extra;
        }

        [DllImport("user32.dll")]
        static extern bool RegisterRawInputDevices(ref RawDevice device, uint count, uint size);

        [DllImport("user32.dll")]
        static extern uint GetRawInputData(IntPtr input, uint command, out RawPacket packet,
                                           ref uint size, uint headerSize);

        static bool Subscribe(uint flags, IntPtr target)
        {
            RawDevice device = new RawDevice { Page = 1, Usage = 2, Flags = flags, Target = target };
            return RegisterRawInputDevices(ref device, 1, (uint)Marshal.SizeOf(typeof(RawDevice)));
        }

        static readonly uint PacketSize = (uint)Marshal.SizeOf(typeof(RawPacket));
        static readonly uint HeaderSize = (uint)(8 + IntPtr.Size * 2);

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == 0xFF && !disposed) // WM_INPUT
            {
                RawPacket packet;
                uint size = PacketSize;
                if (GetRawInputData(message.LParam, 0x10000003, out packet, ref size, HeaderSize)
                    == PacketSize && packet.Type == 0 && packet.Buttons != 0)
                    Dispatch(packet.Buttons, packet.Delta);
            }
            base.WndProc(ref message);
        }

        internal void Dispatch(ushort flags, short delta)
        {
            if (disposed) return;
            Action<int, bool> button = Button;
            if (button != null)
            {
                for (int i = 0; i < 3; ++i)
                {
                    if ((flags & (1 << (2 * i))) != 0) button(i, true);
                    if ((flags & (2 << (2 * i))) != 0) button(i, false);
                }
            }
            // Keep fractional-detent deltas from high resolution wheels and
            // touchpads. A precision touchpad can have a null device handle.
            Action<int> wheel = Wheel;
            if (wheel != null && (flags & 0x0C00) != 0 && delta != 0)
                wheel(delta);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (InputAvailable) Subscribe(1, IntPtr.Zero); // RIDEV_REMOVE
            InputAvailable = false;
            DestroyHandle();
        }
    }
}
