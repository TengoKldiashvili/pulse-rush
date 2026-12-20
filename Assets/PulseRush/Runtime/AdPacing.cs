using System;

namespace PulseRush
{
    public sealed class AdPacing
    {
        readonly int minimumRuns;
        readonly double minimumSeconds;
        readonly double sessionStart;
        int runs;
        double lastFullscreen = double.NegativeInfinity;

        public AdPacing(int runsBetween, double secondsBetween, double started)
        {
            minimumRuns = Math.Max(3, runsBetween);
            minimumSeconds = Math.Max(180, secondsBetween);
            sessionStart = started;
        }

        public void CompletedRun()
        {
            if (runs < minimumRuns) runs++;
        }

        public bool CanReward(double now) => now - lastFullscreen >= minimumSeconds;

        public bool CanInterrupt(double now) => runs >= minimumRuns &&
            now - Math.Max(lastFullscreen, sessionStart) >= minimumSeconds;

        public void EndedFullscreen(bool interstitial, double now)
        {
            lastFullscreen = Math.Max(lastFullscreen, now);
            if (interstitial) runs = 0;
        }
    }

    public sealed class Continuation
    {
        public bool Used { get; private set; }
        public void Reset() => Used = false;
        public bool TryGrant(bool sdkConfirmed)
        {
            if (!sdkConfirmed || Used) return false;
            Used = true;
            return true;
        }
    }
}
