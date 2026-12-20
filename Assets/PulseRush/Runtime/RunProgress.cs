using System;

namespace PulseRush
{
    // Distance is integrated from actual course travel, including fractional first-contact steps.
    public sealed class RunProgress
    {
        public const double MetersPerUnit = 10;
        public double Distance { get; private set; }
        public double Best { get; private set; }
        double bestAtStart;
        public bool NewBest => Distance > bestAtStart && Distance >= 1;

        public void Setup(double best) { Best = Math.Max(0, best); Reset(); }
        public void Reset() { Distance = 0; bestAtStart = Best; }
        public void Advance(float worldTravel)
        {
            if (worldTravel <= 0 || float.IsNaN(worldTravel) || float.IsInfinity(worldTravel)) return;
            Distance += worldTravel * MetersPerUnit;
            Best = Math.Max(Best, Distance);
        }
    }
}
