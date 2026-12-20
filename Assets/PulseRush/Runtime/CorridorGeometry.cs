using UnityEngine;

namespace PulseRush
{
    public static class CorridorGeometry
    {
        public const float OuterY = 3.8f;
        public const int Samples = 97;
        public static float MinimumHalfGap(float speed) => Mathf.Lerp(1.45f, 1.65f, Mathf.InverseLerp(2.8f, 4.9f, speed));
        static float Lobe(float t, float from, float to)
        {
            if (t <= from || t >= to) return 0;
            float w = Mathf.Sin((t - from) / (to - from) * Mathf.PI); return w * w;
        }
        public static float Platform(float t, float enter = .08f, float hold = .30f, float leave = .70f, float exit = .92f) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(enter, hold, t)) * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(leave, exit, t)));
        public static void Sample(PatternPlan p, float offset, float seconds, out float low, out float high)
        {
            float t = Mathf.Clamp01(offset / Mathf.Max(.01f, p.Length));
            float window = Platform(t), center = 0, narrow = window;
            bool chamber=false;
            switch (p.Kind)
            {
                case BarrierKind.Choke: center = p.Side * p.CorridorBend * .65f * window; break;
                case BarrierKind.WaveTunnel: center = p.Side * p.CorridorBend * window; break;
                case BarrierKind.SlidingGap: center = p.Side * p.CorridorBend * window * Mathf.Sin(seconds * p.Definition.passageFrequency + p.MotionPhase); break;
                case BarrierKind.BreathingWalls:
                    center = p.Side * p.CorridorBend * .5f * window;
                    narrow *= .5f + .5f * Mathf.Sin(seconds * p.Definition.passageFrequency + p.MotionPhase); break;
                case BarrierKind.EnergyIsland: case BarrierKind.EnergyFront: case BarrierKind.CrimsonComet:
                case BarrierKind.DoubleLock: case BarrierKind.SplitRoute: case BarrierKind.RouteSwitch:
                    narrow = 0; chamber=true; break;
                case BarrierKind.SlantedFins:
                    center = p.Side * p.CorridorBend * window * Mathf.Lerp(-1, 1, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.3f, .7f, t))); break;
                case BarrierKind.CompressionWave:
                    float sweep = .5f + .1f * Mathf.Sin((seconds - p.StartSeconds) * p.Definition.passageFrequency + p.MotionPhase);
                    narrow = Lobe(t, sweep - .25f, sweep + .25f); center = p.Side * p.CorridorBend * .5f * narrow; break;
                case BarrierKind.AlternatingTeeth:
                    float a = Lobe(t, .05f, .37f), b = Lobe(t, .34f, .66f), c = Lobe(t, .63f, .95f);
                    center = p.Side * p.CorridorBend * (a - b + c); narrow = Mathf.Max(a, Mathf.Max(b, c)); break;
            }
            float gap = chamber ? Mathf.Lerp(p.HalfGap,3.65f,window) : Mathf.Lerp(p.HalfGap, p.TightHalfGap, narrow);
            // The road itself stays straight. These profiles are concrete/steel barriers on its surface.
            low = Mathf.Clamp(center - gap, -OuterY, OuterY - .2f);
            high = Mathf.Clamp(center + gap, low + .2f, OuterY);
        }
        public static float RouteSlopeCoefficient(BarrierKind kind, float bend) => kind==BarrierKind.EnergyIsland ? 17 : kind==BarrierKind.CrimsonComet ? 14.5f : kind==BarrierKind.SplitRoute ? 20 : Mathf.Abs(bend) *
            (kind == BarrierKind.DoubleLock ? 14 : kind == BarrierKind.AlternatingTeeth ? 10 : kind == BarrierKind.SlantedFins ? 8 :
                kind == BarrierKind.SplitRoute || kind == BarrierKind.EnergyIsland ? 4.5f : kind == BarrierKind.CompressionWave ? 7 : 7);
        public static float DoubleLockY(PatternPlan p, float offset)
        {
            float t = Mathf.Clamp01(offset / p.Length);
            return p.Side * p.CorridorBend * (Lobe(t, .12f, .56f) - Lobe(t, .40f, .84f));
        }
    }
}
