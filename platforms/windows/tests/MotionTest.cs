using System;
using System.Drawing;

namespace NaiWaPointer
{
    // Pure clock/input simulation. Does not open a window or touch system input.
    internal static class MotionTest
    {
        static int checks, failed;
        static readonly Point Origin = new Point(-150, 240); // also test negative screen coordinates

        static void Check(bool valid, string label)
        {
            ++checks;
            if (!valid) { ++failed; Console.Error.WriteLine("FAIL  " + label); }
        }

        sealed class Replay
        {
            internal readonly Motion Engine;
            internal int Laughs, IdleLaughs, Stops;
            readonly double dpi;
            readonly double start = 101.625;
            internal Replay(double scale = 1.0, Random random = null)
            {
                dpi = scale;
                Engine = new Motion(random);
                Engine.IdleLaughing += delegate { ++IdleLaughs; };
                Engine.Laughing += delegate { ++Laughs; };
                Engine.LaughStopped += delegate { ++Stops; };
                At(0);
            }

            Point Position(int x, int y)
            {
                return new Point(Origin.X + (int)(x*dpi), Origin.Y + (int)(y*dpi));
            }

            internal Pose At(double time, int x = 0, int y = 0)
            {
                Pose p = Engine.Advance(Position(x, y), start + time, dpi);
                Check(p.Phase >= 0 && p.Phase <= 1 && !double.IsInfinity(p.Angle) &&
                      !double.IsNaN(p.Angle), "finite pose " + p.Action);
                return p;
            }

            internal Pose Pixels(double time, int x, int y)
            {
                return Engine.Advance(new Point(Origin.X + x, Origin.Y + y), start + time, dpi);
            }
            internal Pose Expect(Act action, double time, int x = 0, int y = 0)
            {
                Pose p = At(time, x, y);
                Check(p.Action == action, String.Format("t={0:F3} expected {1}, got {2}", time, action, p.Action));
                return p;
            }

            internal void Button(int i, bool down, double time, int x = 0, int y = 0)
            { Engine.Button(i, down, Position(x, y), start + time); }
            internal void Wheel(int delta, double time) { Engine.Wheel(delta, start + time); }
            internal void Hidden(double time) { Engine.FinishWheelCycle(start + time); }
        }

        static void Metadata()
        {
            Array all = Enum.GetValues(typeof(Act));
            Check(all.Length == 8 && (int)Act.Idle == 0 && (int)Act.Kungfu == 1 &&
                  (int)Act.Run == 2 && (int)Act.LaughDown == 3 && (int)Act.Love == 4 &&
                  (int)Act.Laugh == 5 && (int)Act.Phone == 6 && (int)Act.Boxing == 7, "pose library action order");
            Check(Pose.Length.Length == all.Length && Pose.Labels.Length == all.Length &&
                  Pose.Samples.Length == all.Length, "pose tables");
            foreach (Act a in all)
            {
                Pose p = Pose.Sample(a);
                Check(Pose.Length[(int)a] > 0 && !String.IsNullOrEmpty(Pose.Labels[(int)a])
                      && p.Action == a && p.Phase > 0 && p.Phase < 1, "sample " + a);
            }
            Check(new Pose(Act.Idle, -1, 0).Phase == 0 && new Pose(Act.Kungfu, 3, 0).Phase == 1,
                  "phase clamping");
            Check(Pose.Length[(int)Act.LaughDown] == Pose.Length[(int)Act.Laugh],
                  "both wheel directions share the audio period");
        }

        // Pin the branch to test each routine without depending on a random seed.
        sealed class Choice : Random
        {
            readonly int value;
            public int Calls;
            internal Choice(Act intro) { value = intro == Act.Boxing ? 2 : intro == Act.Phone ? 1 : 0; }
            public override int Next(int maxValue)
            {
                Check(maxValue == 3, "three equally likely idle choices");
                ++Calls;
                return value;
            }
        }

        static void Rest()
        {
            foreach (Act intro in new[] { Act.Love, Act.Phone })
            {
                Choice choice = new Choice(intro);
                Replay r = new Replay(random: choice);
                const double start = 8;
                double laugh = start + (intro == Act.Love ? 2.1 : 2.7);
                Check(r.Engine.RestSeconds == start, "default idle delay");
                r.Expect(Act.Idle, start - .001);
                r.Expect(intro, start);
                for (int i = 1; i < 100; ++i)
                {
                    Pose p = r.Expect(intro, start + (laugh - start) * i / 100);
                    Check(Math.Abs(p.Phase - i / 100.0) < .0001, "stable intro timeline");
                }
                Check(choice.Calls == 1 && r.IdleLaughs == 0 && r.Laughs == 0, "one silent selection");
                for (int i = 0; i < 120; ++i)
                {
                    Pose p = r.Expect(i < 60 ? Act.Laugh : Act.LaughDown, laugh + i / 30.0);
                    Check(Math.Abs(p.Phase - i / 120.0) < .0001, "continuous 120-frame laughter");
                    Check(r.IdleLaughs == 1 && r.Laughs == 0 && r.Stops == 0,
                          "one idle sound, no wheel sound");
                }
                r.Expect(Act.Idle, laugh + 4);
                r.Expect(Act.Idle, laugh + 7.799);
                Check(r.Stops == 1, "one stop at the end of the idle laugh");
                r.Expect(intro, laugh + 7.8);
                Check(choice.Calls == 2, "pick again after a neutral pause");
                r.Expect(Act.Phone, 40);
                r.Expect(Act.Laugh, 42.7);
                r.Expect(Act.LaughDown, 44.7);
                r.Expect(Act.Idle, 46.7);
                r.Expect(Act.Phone, 50.5);
                Check(choice.Calls == 2, "long idle always chooses phone");
            }

            foreach (int rest in new[] { 4, 8, 18, 29, 30, 60, 300 })
            {
                Replay r = new Replay(random: new Choice(Act.Love));
                r.Engine.RestSeconds = rest;
                r.Expect(Act.Idle, rest - .001);
                r.Expect(rest < 30 ? Act.Love : Act.Phone, rest);
                r.Expect(Act.Run, rest + .01, 1);
                r.Expect(Act.Idle, rest + .2, 1);
                Check(r.IdleLaughs == 0 && r.Stops == 0, "interrupting intro sends no sound event");
            }
        }

        static void Boxing()
        {
            Choice choice = new Choice(Act.Boxing);
            Replay r = new Replay(random: choice);
            r.Expect(Act.Idle, 7.999);
            for (int i = 0; i < 180; i++)
            {
                Pose p = r.Expect(Act.Boxing, 8 + i / 30.0);
                Check(Math.Abs(p.Phase - i / 180.0) < .0001, "boxing plays one complete six-second combination");
            }
            r.Expect(Act.Idle, 14);
            r.Expect(Act.Idle, 17.799);
            Check(choice.Calls == 1, "keep the same routine until the pause ends");
            r.Expect(Act.Boxing, 17.8);
            r.Hidden(23.8);
            r.Expect(Act.Idle, 27.599);
            r.Expect(Act.Boxing, 27.6);
            r.Expect(Act.Boxing, 30);
            r.Expect(Act.Idle, 33.6);
            r.Expect(Act.Phone, 37.4);
            Check(choice.Calls == 3, "only choose phone after long idle, leaving the current boxing routine intact");
            Check(r.IdleLaughs == 0 && r.Laughs == 0 && r.Stops == 0, "no laughter or audio on boxing");

            Replay move = new Replay(random: new Choice(Act.Boxing));
            move.Expect(Act.Boxing, 8);
            move.Expect(Act.Run, 8.01, 1);
            move.Expect(Act.Idle, 16, 1);
            move.Expect(Act.Boxing, 16.01, 1);
            move.Button(0, true, 19, 1);
            move.Expect(Act.Kungfu, 19, 1);
            Check(move.IdleLaughs == 0 && move.Laughs == 0 && move.Stops == 0, "input cancels boxing silently");

            Replay wheel = new Replay(random: new Choice(Act.Boxing));
            wheel.Expect(Act.Boxing, 8);
            wheel.Wheel(120, 13.99);
            wheel.Expect(Act.Laugh, 13.99);
            wheel.Expect(Act.Idle, 17.99);
            Check(wheel.IdleLaughs == 0 && wheel.Laughs == 1 && wheel.Stops == 1, "only wheel audio after interrupted boxing");
        }

        static void IdleInterruptions()
        {
            foreach (double t in new[] { 8.1, 10.1, 11.0, 13.0, 16.0 })
            {
                Replay r = new Replay(random: new Choice(Act.Love));
                r.Expect(Act.Love, 8);
                r.At(t);
                r.Expect(Act.Run, t + .01, 1);
                r.Expect(Act.Idle, t + 8, 1);
                r.Expect(Act.Love, t + 8.02, 1);
                int expected = t >= 10.1 && t < 14.1 ? 1 : 0;
                Check(r.IdleLaughs == expected && r.Stops == expected, "movement interrupts immediately");
            }
            foreach (int index in new[] { 0, 1, 2 })
            {
                Replay r = new Replay(random: new Choice(Act.Phone));
                r.Expect(Act.Phone, 8);
                r.Expect(Act.LaughDown, 13);
                r.Button(index, true, 13.01);
                r.Expect(index == 0 ? Act.Kungfu : Act.Idle, 13.02);
                r.Expect(index == 0 ? Act.Kungfu : Act.Idle, 60);
                r.Button(index, false, 60.01);
                r.Expect(Act.Idle, 68);
                r.Expect(Act.Phone, 68.02);
                Check(r.IdleLaughs == 1 && r.Laughs == 0 && r.Stops == 1, "button interrupts idle laugh");
            }
            Replay wheel = new Replay(random: new Choice(Act.Love));
            wheel.Expect(Act.Love, 8);
            wheel.Expect(Act.Laugh, 11);
            wheel.Wheel(-120, 11.01);
            Check(wheel.Expect(Act.LaughDown, 11.01).Phase == 0, "wheel restarts on its own clock");
            Check(wheel.Stops == 1 && wheel.Laughs == 1 && wheel.IdleLaughs == 1, "independent audio channels");
            wheel.Expect(Act.Idle, 15.01);
            Check(wheel.Stops == 2, "wheel audio also ends");

            Replay hidden = new Replay(random: new Choice(Act.Phone));
            hidden.Expect(Act.Phone, 8);
            hidden.Expect(Act.Laugh, 11);
            hidden.Hidden(14.699);
            Check(hidden.Stops == 0, "hidden cursor lets the current sound finish");
            hidden.Hidden(14.7);
            hidden.Hidden(15);
            Check(hidden.Stops == 1, "hidden cursor ends the idle sound exactly once");
            hidden.Expect(Act.Phone, 18.5);
            hidden.Hidden(120);
            hidden.Expect(Act.Phone, 121);
            Check(hidden.IdleLaughs == 1 && hidden.Stops == 1, "no delayed audio after suspension");
        }

        static void Movement()
        {
            foreach (double dpi in new double[] { 1.0, 1.5, 2.0, 4.0 })
            {
                Replay r = new Replay(dpi);
                Pose slow = r.Expect(Act.Run, .05, 6);
                Pose run = r.Expect(Act.Run, .1, 90);
                Check(slow.Angle > 0 && slow.Angle == run.Angle, "same running direction at any speed");
                r.Expect(Act.Idle, .3, 90);

                r = new Replay(dpi);
                Pose right = r.Pixels(.016, 1, 0);
                Pose up = r.Pixels(.032, 1, -1);
                Pose left = r.Pixels(.048, 0, -1);
                Pose down = r.Pixels(.064, 0, 0);
                Check(right.Action == Act.Run && up.Action == Act.Run &&
                      left.Action == Act.Run && down.Action == Act.Run, "every physical pixel starts running");
                // One-pixel steps on alternating axes commonly describe a diagonal.
                // Validate exact cardinal starts separately from continuous motion.
                Check(right.Angle==Math.PI/2 &&
                    Math.Abs(new Replay(dpi).Pixels(.016,0,-1).Angle)==Math.PI &&
                    new Replay(dpi).Pixels(.016,-1,0).Angle==-Math.PI/2 &&
                    new Replay(dpi).Pixels(.016,0,1).Angle==0, "cardinal headings on first movement");
                Check(right.Phase < up.Phase && up.Phase < left.Phase &&
                      left.Phase < down.Phase, "turns do not reset the run cycle");
            }
            Replay steady = new Replay();
            double previous = 0, cycle = Pose.Length[(int)Act.Run];
            for (int step = 1; step <= 90; ++step)
            {
                int x = step <= 15 ? step : 15 + (step - 15) * 300;
                Pose p = steady.Expect(Act.Run, step * .016, x);
                double rate = ((1 + p.Phase - previous) % 1) * cycle / .016;
                Check(rate >= .99999 && rate <= 1.25001, "continuous phase within speed limit");
                if (step <= 15) Check(Math.Abs(rate - 1) < .0001, "slow movement at native cycle");
                if (step == 90) Check(rate >= 1.24, "rapid movement bonus");
                previous = p.Phase;
            }
        }

        static void Buttons()
        {
            Replay r = new Replay();
            r.Button(0, true, .01);
            r.Expect(Act.Kungfu, .02);
            r.Button(0, false, .05);
            r.Expect(Act.Kungfu, .14);
            r.Button(0, true, .19);
            Check(r.Expect(Act.Kungfu, .20).Phase < .05, "new click restarts the same reaction");
            r.Button(0, false, .24);
            r.Expect(Act.Kungfu, .28);
            r.Expect(Act.Idle, .27 + Pose.Length[(int)Act.Kungfu]);
            Check(r.Laughs == 0 && r.IdleLaughs == 0, "single and double clicks never play a laugh");

            Replay chord = new Replay();
            chord.Button(-1, true, .01);
            chord.Button(3, true, .02);
            chord.Expect(Act.Idle, .03);
            chord.Button(0, true, .04);
            chord.Button(1, true, .07);
            chord.Expect(Act.Kungfu, .1);
            chord.Button(1, false, .16);
            chord.Expect(Act.Kungfu, .2);
            chord.Button(0, false, .89);
            chord.Expect(Act.Idle, 1.5);
            chord.Button(1, true, 1.8);
            chord.Button(2, true, 1.83);
            chord.Expect(Act.Idle, 1.87);
            chord.Button(2, false, 1.9);
            chord.Button(1, false, 2.8);
            chord.Expect(Act.Idle, 2.88);
        }

        static void Hold()
        {
            Replay r = new Replay();
            r.Button(0, true, .1);
            r.Expect(Act.Kungfu, .649);
            Pose first = r.Expect(Act.Kungfu, .65);
            Pose held = r.Expect(Act.Kungfu, 1.7);
            Check(first.Angle < -1 && held.Angle < -1, "left-facing opening and hold");
            Check(first.Phase>.5 && held.Phase==1, "hold completes the stance once");
            r.Button(0, false, 1.8);
            r.Expect(Act.Idle, 1.81);
            r.Button(0, true, 2);
            r.Button(0, false, 2.54);
            r.Expect(Act.Kungfu, 2.59);
            r.Button(0, true, 3);
            r.Button(0, false, 3.56); // just over the threshold between animation ticks
            r.Expect(Act.Kungfu, 3.6);
            r = new Replay(4);
            r.Button(0, true, .1);
            Check(r.Pixels(.3, 1, 0).Action == Act.Kungfu, "one pixel of click jitter");
            Check(r.Pixels(.55, 2, 0).Action == Act.Kungfu, "two pixels of click jitter");
            Check(r.Pixels(.66, 1, 0).Action == Act.Kungfu, "hold survives click jitter");
            Check(r.Pixels(.7, 2, 0).Action == Act.Kungfu, "hold tolerates small jitter");
            Check(r.Pixels(.72, 3, 0).Action == Act.Run, "slow drag escapes cumulative click tolerance");
            Check(r.Pixels(.82, 3, 0).Action == Act.Idle, "drag stop returns to neutral");
            Check(r.Pixels(.9, 0, 0).Action == Act.Run, "drag resumes immediately");
            r.Button(0, false, .91);
            r.Expect(Act.Idle, .93);
            r.Expect(Act.Idle, 1.2);
            r = new Replay();
            r.Expect(Act.Run, .05, 20);
            r.Button(0, true, .1, 25);
            r.Button(0, false, .15, 26);
            Check(r.Expect(Act.Kungfu, .17, 26).Angle < -1, "single click opens left after release");
            Check(r.Engine.ClickPosition == new Point(Origin.X + 25, Origin.Y),
                  "kungfu stays anchored on the actual press point");
            r.Expect(Act.Run, .19, 33);
            r.Button(0, true, .2, 33);
            Check(r.Expect(Act.Kungfu, .21, 34).Angle < -1, "second click opens left");
            Check(r.Engine.ClickPosition == new Point(Origin.X + 33, Origin.Y),
                  "second press updates the click anchor");
            r.Expect(Act.Kungfu, .22, 35);
            r.Expect(Act.Run, .23, 36);
            r.Expect(Act.Idle, .85, 36);
            r.Button(0, false, .88, 36);
            r.Expect(Act.Idle, .9, 36);
        }

        static void SustainedPress()
        {
            Replay r=new Replay();
            r.Engine.RestSeconds=4;
            r.Button(0,true,.01,10,22);
            Point pinned=r.Engine.ClickPosition;
            for(int i=0;i<600;i++){
                double t=1+i*.055;
                Pose p=r.Expect(Act.Kungfu,t,10+i%3,22-(i%2));
                Check(p.Phase==1 && r.Engine.ClickPosition==pinned,"stable fingertip even beyond rest timeout");
            }
            r.Button(0,false,34,10,22);
            r.Expect(Act.Idle,34.01,10,22);
            r.Button(0,true,35,10,22);
            r.Expect(Act.Kungfu,46,10,22);
            r.Expect(Act.Run,46.02,18,25);
            r.Expect(Act.Idle,46.15,18,25);
            r.Button(0,false,46.20,18,25);
            r.Expect(Act.Idle,46.23,18,25);
        }

        static void Laughter()
        {
            double cycle = Pose.Length[(int)Act.Laugh];
            foreach (int sign in new[] { -1, 1 })
            {
                Replay r = new Replay();
                r.Wheel(0, .01);
                r.Expect(Act.Idle, .02);
                Act first = sign > 0 ? Act.Laugh : Act.LaughDown;
                Act second = sign > 0 ? Act.LaughDown : Act.Laugh;
                r.Wheel(sign * 120, .1);
                Pose p = r.Expect(first, .1);
                Check(r.Laughs == 1 && r.Stops == 0 && p.Phase < .0001, "first wheel sound");
                r.Wheel(-sign * 20, .13);
                Pose reversed = r.Expect(second, .15, 4);
                Check(Math.Abs(reversed.Phase - .05 / cycle) < .00001 && r.Laughs == 1 && r.Stops == 0,
                      "reversing the wheel does not restart the laugh");
                r.Expect(second, .1 + cycle - .001, 4);
                r.Expect(Act.Idle, .1 + cycle, 4);
                r.Expect(Act.Idle, .1 + cycle + .3, 4);
                Check(r.Laughs == 1 && r.Stops == 1, "one stop after the last cycle");

                r = new Replay();
                r.Wheel(sign * 120, .1);
                r.Expect(first, .11);
                r.Expect(first, .35, 1);
                r.Expect(Act.Run, .37, 2);
                r.Expect(Act.Idle, .5, 2);
                Check(r.Stops == 1 && r.Laughs == 1, "ordinary movement ends wheel audio after grace");
                r.Wheel(sign, .6);
                r.Button(0, true, .61, 2);
                r.Expect(Act.Kungfu, .62, 2);
                r.Button(0, false, .64, 2);
                r.Expect(Act.Kungfu, .65, 2);
                Check(r.Stops == 2 && r.Laughs == 2, "click immediately ends wheel audio");
                r.Wheel(-sign, .66);
                r.Expect(second, .67, 2);
                r.Button(2, true, .68, 2);
                r.Expect(Act.Idle, .69, 2);
                r.Button(2, false, .7, 2);
                Check(r.Stops == 3 && r.Laughs == 3, "middle click stops wheel audio exactly once");
            }
            Replay loop = new Replay();
            // Dense touchpad deltas and 30 fps must yield one sound per visual cycle.
            const double start = .1;
            int count = (int)Math.Round(cycle * 30);
            Act direction = Act.Laugh;
            for (int i = 0; i < count * 3; ++i)
            {
                double time = start + i * cycle / count;
                if (i < count * 2 + 4 && i % 2 == 0)
                {
                    direction = i % 4 == 0 ? Act.Laugh : Act.LaughDown;
                    loop.Wheel(i % 4 == 0 ? 9 : -5, time);
                }
                Pose pose = loop.Expect(direction, time);
                Check(loop.Laughs == 1 + i / count && loop.Stops == 0, "single callback at each loop boundary");
                Check(Math.Abs(pose.Phase - (i % count) / (double)count) < .00001, "wheel phase continuity");
            }
            loop.Expect(Act.Idle, start + 3 * cycle + .12);
            Check(loop.Laughs == 3 && loop.Stops == 1, "stop after the third complete cycle");
            foreach (double age in new[] { .24, .28 })
            {
                Replay r = new Replay();
                r.Wheel(120, .25);
                double end = .25 + cycle;
                r.Wheel(120, end - age);
                if (age < .26)
                {
                    Pose next = r.Expect(Act.Laugh, end + .009);
                    Check(r.Laughs == 2 && r.Stops == 0 && Math.Abs(next.Phase - .009 / cycle) < .00001,
                          "frame jitter preserves the sound timeline");
                    r.Expect(Act.Idle, end + cycle + .02);
                }
                else
                {
                    r.Expect(Act.Idle, end + .009);
                    Check(r.Laughs == 1, "stale wheel packets do not schedule more audio");
                }
                Check(r.Stops == 1, "one stop at an inactive boundary");
            }
            Replay delayed = new Replay();
            delayed.Wheel(120, .1);
            delayed.Wheel(-120, .1 + cycle * 5);
            Pose restart = delayed.Expect(Act.LaughDown, .1 + cycle * 5);
            Check(delayed.Laughs == 2 && delayed.Stops == 1 && restart.Phase < .001,
                  "no catch-up after a long pause");

            // When the cursor is hidden Desktop.Tick omits rendering and Advance.
            Replay hidden = new Replay();
            hidden.Wheel(-120, .1);
            hidden.Hidden(.1 + cycle - .01);
            Check(hidden.Laughs == 1 && hidden.Stops == 0, "hidden cursor keeps current sound");
            hidden.Hidden(.1 + cycle);
            hidden.Hidden(.1 + cycle + .015);
            hidden.Expect(Act.Idle, .1 + cycle + .03);
            Check(hidden.Laughs == 1 && hidden.Stops == 1, "hidden cursor stops audio once at expiry");
            hidden = new Replay();
            hidden.Wheel(120, .1);
            hidden.Wheel(-10, .1 + cycle - .08);
            hidden.Hidden(.1 + cycle + .015);
            hidden.Hidden(.1 + cycle + .03);
            Check(hidden.Laughs == 2 && hidden.Stops == 0, "hidden cursor continues an active scroll");
            Pose resumed = hidden.Expect(Act.LaughDown, .1 + cycle + .05);
            Check(Math.Abs(resumed.Phase - .05 / cycle) < .00001, "visible cursor resumes on sound clock");
            hidden.Hidden(.1 + cycle * 2 + .01);
            Check(hidden.Laughs == 2 && hidden.Stops == 1, "looping sound ends while hidden");
        }

        static void Bearings()
        {
            Replay r = new Replay();
            int x = 0, y = 0;
            for (int i=0;i<64;i++)
            {
                double theta=i*Math.PI/32;
                int dx=(int)Math.Round(Math.Sin(theta)*100);
                int dy=(int)Math.Round(Math.Cos(theta)*100);
                Pose fresh=new Replay().Expect(Act.Run,.02,dx,dy);
                Check(Math.Abs(Math.IEEERemainder(fresh.Angle-Math.Atan2(dx,dy),2*Math.PI))<.00001,
                    "all 64 starting headings");
                x+=dx; y+=dy;
                Pose p=r.Expect(Act.Run,.016*(i+1),x,y);
                Check(Math.Abs(Math.IEEERemainder(p.Angle-theta,2*Math.PI))<.31,
                    "smooth path follows the bend without sticking");
            }
            r = new Replay();
            double right = r.Expect(Act.Run, .016, 100).Angle;
            Check(r.Expect(Act.Run, .032, 200, 1).Angle == right, "ignore tiny horizontal jitter");
            Check(r.Expect(Act.Run, .048, 300, 0).Angle == right, "stable bearing for opposite jitter");
            double up = r.Expect(Act.Run, .064, 301, -100).Angle;
            Check(r.Expect(Act.Run, .080, 300, -200).Angle == up, "stable bearing across +/-pi");
            Check(r.Expect(Act.Run, .096, 200, -200).Angle == -Math.PI / 2, "instant deliberate turn");

            foreach (bool vertical in new[] { false, true })
            foreach (int distance in new[] { 1, 60, 210 })
            foreach (double interval in new[] { .016, .06, .09 })
            {
                r = new Replay(2);
                for (int i = 1; i <= 20; ++i)
                {
                    int offset = i % 2 * distance;
                    Pose p = r.Expect(Act.Run, i * interval, vertical ? 0 : offset, vertical ? offset : 0);
                    double target = vertical ? (i % 2 == 0 ? Math.PI : 0)
                                             : (i % 2 == 0 ? -Math.PI / 2 : Math.PI / 2);
                    Check(Math.Abs(p.Angle - target) < .00001, "fast reversal faces new direction");
                }
                r.Expect(Act.Idle, 20 * interval + .11);
                Check(r.Laughs == 0 && r.Stops == 0, "repeated reversals stay silent");
            }

            r = new Replay();
            r.Button(0, true, .01);
            for (int i = 1; i <= 20; ++i) r.Expect(Act.Run, i * .04, (i % 2) * 210);
            r.Expect(Act.Idle, .92);
            r.Button(0, false, .94);
            r.Expect(Act.Idle, .97);
            Check(r.Laughs == 0 && r.Stops == 0, "drag reversals stay silent");
        }

        static void DiagonalJitter()
        {
            foreach(int sx in new[]{-1,1})foreach(int sy in new[]{-1,1})
            foreach(double interval in new[]{.008,.016,.025,.033,.057})
            foreach(int[,] steps in new int[][,] {
                new int[,]{{6,5},{5,6}}, new int[,]{{1,0},{0,1}},
                new int[,]{{5,4},{4,6},{6,5},{4,4},{4,5},{6,5},{5,5},{4,5}}
            })
            {
                Replay r=new Replay();
                int x=0, y=0, previous=0, flips=0;
                double target=Math.Atan2(sx,sy),t=0;
                for(int i=0;i<120;i++)
                {
                    int j=i%steps.GetLength(0);
                    x+=sx*steps[j,0]; y+=sy*steps[j,1]; t+=interval;
                    Pose p=r.Expect(Act.Run,t,x,y);
                    int view=(int)Math.Round(p.Angle*Motion.RunViews/(2*Math.PI));
                    if(i>=10){
                        Check(Math.Abs(Math.IEEERemainder(p.Angle-target,2*Math.PI))<.13,
                            "stable diagonal within 7.5 degrees");
                        if(previous!=view)flips++;
                    }
                    previous=view;
                }
                Check(flips<=2,"small input noise cannot keep switching cameras, "+flips);
                Pose reversed=r.Expect(Act.Run,t+interval,x-sx*15,y-sy*15);
                Check(Math.Abs(Math.IEEERemainder(reversed.Angle-target-Math.PI,2*Math.PI))<.001,
                    "deliberate reversal is immediate");
                Pose corner=r.Expect(Act.Run,t+2*interval,x,y-sy*30);
                Check(Math.Abs(corner.Angle-Math.Atan2(sx,-sy))<.001,"deliberate 90-degree turn is immediate");
            }
        }

        static int Main()
        {
            Metadata();
            Rest();
            Boxing();
            IdleInterruptions();
            Movement();
            Buttons();
            Hold();
            SustainedPress();
            DiagonalJitter();
            Laughter();
            Bearings();
            Console.WriteLine("Motion  {0} checks, {1} failures", checks, failed);
            return failed == 0 ? 0 : 1;
        }
    }
}
