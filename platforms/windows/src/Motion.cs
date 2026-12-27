using System;
using System.Drawing;

namespace NaiWaPointer
{
    // The order is shared by poses.bin and both desktop clients.
    internal enum Act { Idle, Kungfu, Run, LaughDown, Love, Laugh, Phone, Boxing }

    internal struct Pose
    {
        public const double StanceLeft = -Math.PI;
        public Act Action;
        public double Phase, Angle;
        public Pose(Act action, double phase, double angle)
        {
            Action = action;
            Phase = Math.Max(0, Math.Min(1, phase));
            Angle = angle;
        }
        public static readonly double[] Length = { 3.8, .90, 14.0 / 30, 4.0, 2.1, 4.0, 2.7, 6.0 };
        public static readonly string[] Labels = { "捧肚待机", "起手式", "公路狂奔", "低头笑", "绷不住了", "仰头笑", "看手机", "组合拳" };
        public static readonly double[] Samples = { .14, .72, .68, .38, .59, .51, .45, .125 };
        public static Pose Sample(Act a)
        {
            double angle = a == Act.Run ? 1.18 : a == Act.Kungfu ? StanceLeft : 0;
            return new Pose(a, Samples[(int)a], angle);
        }
    }

    // Time is monotonic, in seconds. Input, animation and renderer share no global state.
    internal sealed class Motion
    {
        public int RestSeconds = 8;
        public event Action Laughing;
        public event Action IdleLaughing;
        public event Action LaughStopped;
        public Point ClickPosition { get { return press; } }

        const double RunGrace = .085, WheelGrace = .26, PhoneAfter = 30, Epsilon = 1e-9;
        static readonly Act[] Routines = { Act.Love, Act.Phone, Act.Boxing };
        readonly Random random;
        int buttons;
        Point prev, press;
        bool initialized, dragging, idleLaughStarted;
        double last, lastActivity, eventTime, phase, speed, nextRoutine;
        double lastMotion = -10, lastWheel = -10;
        Act effect = Act.Idle;

        internal Motion(Random random = null)
        {
            this.random = random ?? new Random();
        }

        // Estimate the bearing from recent displacements, independently of the
        // actual cursor position and the animation clock. Integer cursor samples
        // can alternate horizontal and vertical on a perfectly straight diagonal.
        internal const int RunViews = 64;
        const double Sector = 2 * Math.PI / RunViews;
        struct Travel { public double X, Y, Time; }
        readonly Travel[] path = new Travel[24];
        int tail, samples;
        double heading, sumX, sumY;

        void DropOldest()
        {
            int i = (tail + path.Length - samples) % path.Length;
            sumX -= path[i].X;
            sumY -= path[i].Y;
            samples--;
        }

        bool IsWheel { get { return effect == Act.Laugh || effect == Act.LaughDown; } }
        internal static bool IsRoutine(Act a) { return Array.IndexOf(Routines, a) >= 0; }
        internal static bool HasFollowUp(Act a) { return a == Act.Love || a == Act.Phone; }
        static double Duration(Act a) { return Pose.Length[(int)a]; }
        internal static double PlaybackDuration(Act a)
        {
            return Duration(a) + (HasFollowUp(a) ? Duration(Act.Laugh) : 0);
        }

        bool NearPress(Point p)
        {
            // A couple of physical pixels of finger movement can accompany a click.
            // Measure displacement from the press, so even very slow drags escape.
            return Math.Abs(p.X - press.X) <= 2 && Math.Abs(p.Y - press.Y) <= 2;
        }

        void FaceMovement(double dx, double dy, double now, double dpi)
        {
            double length = Math.Sqrt(dx * dx + dy * dy);
            double forward = dx * Math.Sin(heading) + dy * Math.Cos(heading);
            bool start = now - lastMotion >= RunGrace || samples == 0;
            // A reversal or a definite corner takes priority over old travel.
            // One small sideways tick by itself is not a corner.
            bool opposite = forward < -.72 * length && (length >= 3 * dpi || samples <= 1);
            bool turn = opposite || (length >= 7 * dpi && forward < .48 * length);
            if (start || turn) { sumX = sumY = 0; samples = 0; }
            while (samples > 0)
            {
                int oldest = (tail + path.Length - samples) % path.Length;
                double age = now - path[oldest].Time;
                // Shorten the window at high speed to avoid lag while rounding a bend.
                bool fast = samples >= 3 && sumX * sumX + sumY * sumY > 120 * 120 * dpi * dpi;
                if (!fast && samples < path.Length && age <= .16 && (age <= .088 || samples < 6)) break;
                DropOldest();
            }
            path[tail] = new Travel { X = dx, Y = dy, Time = now };
            tail = (tail + 1) % path.Length;
            samples++;
            sumX += dx;
            sumY += dy;
            double span = Math.Sqrt(sumX * sumX + sumY * sumY);
            if (span < .5) return;
            double target = Math.Atan2(sumX, sumY);
            // Stay in a sector until the averaged path has crossed its boundary
            // by a margin. A one-pixel ambiguity matters more on short paths.
            double center = Math.Round(heading / Sector) * Sector;
            double change = Math.Abs(Math.IEEERemainder(target - center, 2 * Math.PI));
            double margin = Math.Max(.81 * Sector, Math.Atan2(1.1, span));
            if (samples == 1 || change > margin) heading = target;
        }

        // A real input interrupts either stage of an idle routine. Keep the
        // wheel and idle sound channels separate even though they share frames.
        void BeginInput(Act action, double now)
        {
            bool stop = IsWheel || idleLaughStarted;
            effect = action;
            eventTime = lastActivity = now;
            nextRoutine = 0;
            idleLaughStarted = false;
            if (stop && LaughStopped != null) LaughStopped();
        }

        public void Button(int index, bool down, Point p, double now)
        {
            if (index < 0 || index > 2) return;
            int bit = 1 << index;
            if (((buttons & bit) != 0) == down) return;
            if (down)
            {
                // Movement before this press belongs to the previous gesture.
                prev = p;
                lastMotion = -10;
                if (!initialized) { initialized = true; last = now; }
                buttons |= bit;
                if (index == 0)
                {
                    press = p;
                    dragging = false;
                    BeginInput(Act.Kungfu, now);
                }
                else if (effect != Act.Kungfu) BeginInput(Act.Idle, now);
                return;
            }

            if (index == 0 && !dragging && NearPress(p)) prev = p;
            buttons &= ~bit;
            if (buttons == 0)
            {
                if (dragging) lastMotion = -10;
                dragging = false;
            }
            lastActivity = now;
        }

        // Also called while the desktop cursor is hidden. No idle action or
        // audio starts here, but a current laugh must still stop at its end.
        internal void FinishWheelCycle(double now)
        {
            bool routine = IsRoutine(effect);
            if (!IsWheel && !routine) return;
            double boundary = eventTime + PlaybackDuration(effect);
            if (now + Epsilon < boundary) return;
            if (routine)
            {
                effect = Act.Idle;
                nextRoutine = boundary + Duration(Act.Idle);
                if (idleLaughStarted && LaughStopped != null) LaughStopped();
                idleLaughStarted = false;
            }
            else if (now - lastWheel <= WheelGrace)
            {
                eventTime = boundary;
                if (Laughing != null) Laughing();
            }
            else BeginInput(Act.Idle, now);
        }

        public void Wheel(int delta, double now)
        {
            if (delta == 0) return;
            Act direction = delta > 0 ? Act.Laugh : Act.LaughDown;
            FinishWheelCycle(now);
            if (IsWheel) effect = direction;
            else
            {
                BeginInput(direction, now);
                if (Laughing != null) Laughing();
            }
            lastWheel = lastActivity = now;
        }

        // The live cursor and the settings panel use the same timeline.
        // The two views share one four-second track and change halfway
        // through it without resetting the frame or restarting the sound.
        internal static Pose IdlePose(Act intro, double elapsed)
        {
            double t = elapsed - Duration(intro);
            if (!HasFollowUp(intro) || t + Epsilon < 0)
                return new Pose(intro, elapsed / Duration(intro), 0);
            Act view = t + Epsilon < Duration(Act.Laugh) / 2 ? Act.Laugh : Act.LaughDown;
            return new Pose(view, t / Duration(Act.Laugh), 0);
        }

        Pose Rest(double now)
        {
            if (IsRoutine(effect))
            {
                Pose current = IdlePose(effect, now - eventTime);
                if (!idleLaughStarted && current.Action != effect)
                {
                    idleLaughStarted = true;
                    if (IdleLaughing != null) IdleLaughing();
                }
                return current;
            }

            // Only the first routine waits for the configured delay. Later
            // routines are separated by one neutral cycle. They never count
            // as input when checking for a long period of inactivity.
            double due = nextRoutine > 0 ? nextRoutine : lastActivity + RestSeconds;
            if (buttons == 0 && now + Epsilon >= due)
            {
                effect = now - lastActivity + Epsilon >= PhoneAfter
                    ? Act.Phone : Routines[random.Next(Routines.Length)];
                eventTime = now;
                return new Pose(effect, 0, 0);
            }
            return new Pose(Act.Idle, now / Duration(Act.Idle) % 1, -.23);
        }

        public Pose Advance(Point pos, double now, double dpi)
        {
            if (!initialized) { initialized = true; prev = pos; last = lastActivity = now; }
            double dt = Math.Max(0, now - last);
            if (dt > .25) { dt = .016; speed = 0; }
            last = now;
            double dx = pos.X - prev.X, dy = pos.Y - prev.Y;
            prev = pos;
            double distance = Math.Sqrt(dx * dx + dy * dy) / dpi;
            speed += (distance / Math.Max(.001, dt) - speed) * (1 - Math.Exp(-dt * 16));
            FinishWheelCycle(now);

            // Only a left press tolerates jitter. Every ordinary physical
            // pixel, including high-DPI movement, starts a run.
            bool clickJitter = !dragging && NearPress(pos) &&
                ((buttons & 1) != 0 || (effect == Act.Kungfu && now - eventTime < .09));
            if (!clickJitter && (dx != 0 || dy != 0))
            {
                FaceMovement(dx, dy, now, dpi);
                if (buttons != 0) dragging = true;
                if (!IsWheel || now - lastWheel > WheelGrace)
                    BeginInput(Act.Idle, now);
                lastMotion = lastActivity = now;
            }
            if (IsWheel)
                return new Pose(effect, (now - eventTime) / Duration(effect), 0);
            if (now - lastMotion < RunGrace)
            {
                double extra = .25 * Math.Max(0, Math.Min(1, (speed - 180) / 1300));
                phase = (phase + dt * (1 + extra) / Duration(Act.Run)) % 1;
                return new Pose(Act.Run, phase, heading);
            }

            // Hold the last frame and its projected fingertip only while
            // the stationary left button remains down.
            bool hold = (buttons & 1) != 0 && !dragging;
            if (effect == Act.Kungfu)
            {
                double progress = (now - eventTime) / Duration(Act.Kungfu);
                if (hold || progress < 1 - Epsilon)
                    return new Pose(Act.Kungfu, progress, Pose.StanceLeft);
                effect = Act.Idle;
            }
            if (hold) return new Pose(Act.Kungfu, 1, Pose.StanceLeft);
            return Rest(now);
        }
    }
}
