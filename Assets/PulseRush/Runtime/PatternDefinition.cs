using UnityEngine;

namespace PulseRush
{
    [CreateAssetMenu(menuName = "Pulse Rush/Obstacle Pattern", fileName = "Pattern")]
    public sealed class PatternDefinition : ScriptableObject
    {
        public string patternId = "relay";
        public BarrierKind kind;
        [Min(0)] public float availableAfter;
        [Range(.1f, 5)] public float weight = 1;
        public Vector3 nodeRoute = new Vector3(.5f, 1.45f, 2.35f);
        public bool destructible;
        public bool escortBlock;
        [Range(0, .7f)] public float motionAmplitude;
        [Range(.4f, 2.2f)] public float motionFrequency = 1;
        [Range(50, 140)] public float armDegreesPerSecond = 95;
        [Range(.45f, 1.5f)] public float laserWarningSeconds = .8f;
        [Range(.25f, 1)] public float laserActiveSeconds = .48f;
        [Range(-1.3f, 1.3f)] public float corridorBend = 1;
        [Range(.95f, 1.5f)] public float corridorHalfGap = 1.12f;

        [Header("Continuous passages")]
        [Min(8)] public float passageLength = 10;
        [Range(3.4f, 3.75f)] public float passageHalfGap = 3.65f;
        [Range(1.4f, 2.1f)] public float passageTightHalfGap = 1.55f;
        [Range(.5f, 2.2f)] public float passageBend = 1.65f;
        [Range(.25f, .8f)] public float passageFrequency = .55f;
    }

    public readonly struct PatternPlan
    {
        public readonly PatternDefinition Definition;
        public readonly float Side, Origin, Center, Amplitude, SafeEntry, SafeExit, EndOffset, Interval, CorridorBend;
        public readonly Vector3 Nodes;
        public readonly float Length, HalfGap, TightHalfGap, MotionPhase, NodeStart, NodeStride, StartSeconds;
        public readonly bool BonusRoute, Recovery, Opening;
        public BarrierKind Kind => Definition.kind;
        public bool IsPassage => Kind >= BarrierKind.Choke && Kind <= BarrierKind.RouteSwitch;

        public PatternPlan(PatternDefinition definition, float side, float origin, float center, float amplitude,
            Vector3 nodes, float safeEntry, float safeExit, float endOffset, float interval, float corridorBend,
            float halfGap = 3.65f, float tightHalfGap = 1.55f, float motionPhase = 0,
            float nodeStart = -1, float nodeStride = -1, float startSeconds = 0,
            bool bonusRoute = false, bool recovery = false, bool opening = false)
        {
            Definition = definition;
            StartSeconds = startSeconds;
            BonusRoute = bonusRoute;
            Recovery = recovery;
            Opening = opening;
            Side = side;
            Origin = origin;
            Center = center;
            Amplitude = amplitude;
            Nodes = nodes;
            SafeEntry = safeEntry;
            SafeExit = safeExit;
            EndOffset = endOffset;
            Interval = interval;
            CorridorBend = corridorBend;
            Length = endOffset;
            HalfGap = halfGap;
            TightHalfGap = tightHalfGap;
            MotionPhase = motionPhase;
            NodeStart = nodeStart < 0 ? endOffset * .20f : nodeStart;
            NodeStride = nodeStride < 0 ? endOffset * .29f : nodeStride;
        }

        public float SafeY(float offset)
        {
            if (IsPassage) return SafeY(offset, 0);
            if (Kind != BarrierKind.Corridor) return SafeEntry;
            float t = Mathf.Clamp01(offset / PatternPlanner.CorridorLength);
            return Side * CorridorBend * Mathf.Sin(t * Mathf.PI);
        }

        public float SafeY(float offset, float seconds)
        {
            if (!IsPassage) return SafeY(offset);
            CorridorGeometry.Sample(this, offset, seconds, out float low, out float high);
            float t = Mathf.Clamp01(offset / Length);
            float window = CorridorGeometry.Platform(t,.04f,.28f,.80f,.98f);
            if (Kind == BarrierKind.EnergyIsland) return Side * 1.95f * window;
            if (Kind == BarrierKind.CrimsonComet) return -Side * 1.65f * window;
            if (Kind == BarrierKind.EnergyFront) return Side * .9f * window;
            if (Kind == BarrierKind.DoubleLock) return CorridorGeometry.DoubleLockY(this, offset);
            if (Kind == BarrierKind.SplitRoute) return -Side * 1.9f * window;
            return (low + high) * .5f;
        }

        public float NodeX(int index) => NodeStart + NodeStride * index;

        public float BranchY(float offset, bool risk)
        {
            float t = Mathf.Clamp01(offset / Length);
            if (!risk) return -Side * 1.9f * CorridorGeometry.Platform(t,.04f,.28f,.84f,.99f);
            // Stay in the narrow branch until the entire divider, including the player's width, is behind.
            float enter = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.04f, .26f, t));
            float leave = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.84f, .99f, t));
            return Side * 2.05f * enter * leave;
        }

        public float PickupY(int index, float seconds)
        {
            if(Kind==BarrierKind.RouteSwitch)return (index<3?-Side:Side)*1.45f;
            if (Kind == BarrierKind.SplitRoute)
            {
                return BranchY(NodeX(index % 3), index >= 3);
            }
            float offset = NodeX(index);
            if (!BonusRoute) return SafeY(offset, seconds);
            CorridorGeometry.Sample(this, offset, seconds, out float low, out float high);
            return (low + high) * .5f + Side * Mathf.Max(0, (high - low) * .5f - .70f);
        }
    }
}
