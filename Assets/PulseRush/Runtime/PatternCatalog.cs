using UnityEngine;

namespace PulseRush
{
    public static class PatternCatalog
    {
        public static PatternDefinition[] CreateDefaults()
        {
            return new[] {
                Make("01-needle-passage", BarrierKind.Choke, 0, 10, 1.5f, .5f),
                Make("02-wave-tunnel", BarrierKind.WaveTunnel, 80, 14, 2.0f, .35f),
                Make("03-sliding-gap", BarrierKind.SlidingGap, 650, 12, 1.55f, .25f),
                Make("04-breathing-walls", BarrierKind.BreathingWalls, 950, 12, 1.5f, .3f),
                Make("05-alternating-teeth", BarrierKind.AlternatingTeeth, 850, 18, 1.7f, .35f),
                Make("06-energy-island", BarrierKind.EnergyIsland, 120, 18, 1.95f, .3f),
                Make("07-energy-front", BarrierKind.EnergyFront, 700, 15, .9f, .3f),
                Make("08-crimson-comet", BarrierKind.CrimsonComet, 1400, 18, 1.65f, .3f),
                Make("09-compression-wave", BarrierKind.CompressionWave, 1800, 18, 1.3f, .25f),
                Make("10-double-lock", BarrierKind.DoubleLock, 320, 15, 1.65f, .3f),
                Make("11-slanted-fins", BarrierKind.SlantedFins, 550, 15, 1.6f, .3f),
                Make("12-split-route", BarrierKind.SplitRoute, 1100, 18, 1.6f, .3f),
                Make("13-route-switch", BarrierKind.RouteSwitch, 500, 22, 1.45f, .3f)
            };
        }

        static PatternDefinition Make(string id, BarrierKind kind, float after, float length, float bend, float frequency)
        {
            var item = ScriptableObject.CreateInstance<PatternDefinition>();
            item.name = item.patternId = id;
            item.kind = kind;
            item.availableAfter = after;
            item.passageLength = length;
            item.passageBend = bend;
            item.passageFrequency = frequency;
            return item;
        }
    }
}
