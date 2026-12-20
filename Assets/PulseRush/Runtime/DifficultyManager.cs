using UnityEngine;

namespace PulseRush
{
    public sealed class DifficultyManager : MonoBehaviour
    {
        [SerializeField, Min(1)] float initialSpeed = 2.8f;
        [SerializeField, Min(1)] float maximumSpeed = 4.0f;
        [SerializeField, Min(.2f)] float reactionReserve = .32f;
        [SerializeField, Min(.8f)] float lookAheadSeconds = 1.0f;
        float viewportSpeedLimit = float.PositiveInfinity;
        float sectorSpeedLimit = float.PositiveInfinity;
        public void ConfigureSector(Sector sector) => sectorSpeedLimit = Sectors.SpeedLimit(sector);

        public float SpeedLimit => Mathf.Min(Mathf.Min(Mathf.Max(initialSpeed, maximumSpeed), viewportSpeedLimit), sectorSpeedLimit);
        public float DecisionLead => Mathf.Max(.8f, lookAheadSeconds);
        public void ConfigureViewport(float lookAhead, float playerSpeed)
        {
            viewportSpeedLimit = Mathf.Max(.5f, lookAhead / DecisionLead);
        }
        public float ReactionReserve => Mathf.Max(.2f, reactionReserve);
        // Ramps alternate with plateaus; progression uses traveled meters, never menu or ad time.
        public float Speed(float distance)
        {
            float start = SpeedLimit * Mathf.Clamp(initialSpeed / Mathf.Max(initialSpeed, maximumSpeed), .5f, 1);
            float ramp = .33f * Smooth(distance, 180, 420) + .33f * Smooth(distance, 650, 950) +
                .34f * Smooth(distance, 1200, 1800);
            return Mathf.Lerp(start, SpeedLimit, ramp);
        }
        public float InteractionSeconds(float distance) => Mathf.Lerp(2.5f, 1.8f, Mathf.Clamp01(distance / 1800));
        public float BypassWidth(float distance) => Mathf.Lerp(3.2f, 2.6f, Mathf.Clamp01(distance / 1800));
        public float Spacing(float distance) => Speed(distance) * InteractionSeconds(distance);
        public float Sway(float distance) => .25f * Mathf.Clamp01((distance - 650) / 700);
        public bool Complex(float distance) => distance >= 650;
        static float Smooth(float value, float from, float to) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(from, to, value));
    }
}
