using System;
using System.Collections.Generic;

namespace NaiWaPointer
{
    // Compile this file together with src/Signals.cs. All transitions go
    // directly to the parser. No mouse events are sent to Windows.
    internal static class SignalsTest
    {
        static void Check(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }

        [STAThread]
        static void Main()
        {
            using (Signals source = new Signals())
            {
                Check(source.InputAvailable, "mouse registration");
                List<string> buttons = new List<string>();
                List<int> deltas = new List<int>();
                Action<int, bool> log = delegate(int i, bool down) { buttons.Add(i + (down ? "+" : "-")); };
                source.Button += log;
                source.Wheel += deltas.Add;
                source.Dispatch(0x15, 0);
                source.Dispatch(0x2A, 0);
                source.Dispatch(0x0400, -120);
                source.Dispatch(0x0800, 7);
                source.Dispatch(0x0000, 120);
                source.Dispatch(0x0400, 0);
                Check(String.Join(" ", buttons) == "0+ 1+ 2+ 0- 1- 2-", "button flags");
                Check(deltas.Count == 2 && deltas[0] == -120 && deltas[1] == 7, "wheel delta");
                source.Button -= log;
                source.Wheel -= deltas.Add;
                source.Dispatch(0x0401, 120);
                Check(buttons.Count == 6 && deltas.Count == 2, "unsubscribed listeners");
                source.Button += log;
                source.Wheel += deltas.Add;
                source.Dispatch(0x0403, 1);
                Check(buttons.Count == 8 && buttons[6] == "0+" && buttons[7] == "0-" &&
                    deltas.Count == 3 && deltas[2] == 1, "combined click and precision wheel");
                source.Dispose();
                source.Dispatch(0x0401, 120);
                Check(!source.InputAvailable && buttons.Count == 8 && deltas.Count == 3, "shutdown");
                Console.WriteLine("Verified mouse registration and dispatch ({0}-bit)", IntPtr.Size * 8);
            }
            Console.WriteLine("PASS");
        }
    }
}
