using System;

namespace SaturdayTrick
{
    // One animation per column. All values refer to the unrounded duel totals.
    internal sealed class Jump
    {
        private float time = 2f, length;
        private int start;
        public int Value { get; private set; }
        public int Target { get; private set; }
        public int Delta { get; private set; }
        public float Pulse { get; private set; }
        public float Opacity { get; private set; }
        public float Travel { get; private set; }
        public bool Active => time < 1.15f;

        public void Set(int target, float stagger)
        {
            if (target == Target) return;
            Delta = target - Target;
            Target = target;
            start = Value;
            time = -stagger;
            length = Math.Min(.69f, .22f + .024f * Math.Abs(target - start));
            Pulse = Opacity = Travel = 0;
        }

        public void Step(float seconds)
        {
            if (!Active || seconds <= 0) return;
            time += seconds;
            if (time <= 0) return;
            float t = Math.Min(1, time / length);
            int steps = Math.Abs(Target - start);
            float progress = steps * (1f - (1f - t) * (1f - t));
            Value = t >= 1 ? Target : start + Math.Sign(Target - start) * (int)Math.Ceiling(progress);
            Pulse = (float)Math.Sin(Math.PI * Math.Min(1f, time / .34f));
            if (time >= .34f) Pulse = 0f;
            Travel = Math.Min(1, time / .82f);
            Opacity = Math.Max(0, Math.Min(1f, Math.Min(time / .06f, (1.15f - time) / .42f)));
        }
    }
}
