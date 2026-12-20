using UnityEngine;

namespace PulseRush
{
    public readonly struct RoadBeat
    {
        public readonly BarrierKind Kind;
        public readonly float Length, Side, Bend, Gap;
        public RoadBeat(BarrierKind kind, float length, float side = 1, float bend = .7f, float gap = 1.65f)
        { Kind = kind; Length = length; Side = side; Bend = bend; Gap = gap; }
    }

    // Authored phrases: introduction, controlled variation, recovery, then a combined finish.
    // No seed rolls or distance-based substitutions occur in these six courses.
    public static class RoadCourses
    {
        static RoadBeat B(BarrierKind k, float length = 12, float side = 1, float bend = .7f, float gap = 1.65f) => new RoadBeat(k, length, side, bend, gap);
        static readonly RoadBeat[][] courses = {
            new[] { B(BarrierKind.Choke,12,1,.3f,2.1f), B(BarrierKind.EnergyIsland,14,1), B(BarrierKind.SlantedFins,14,-1,.65f,1.9f),
                B(BarrierKind.Choke,10,1,0,2.4f), B(BarrierKind.EnergyFront,13,-1), B(BarrierKind.EnergyIsland,14,-1),
                B(BarrierKind.WaveTunnel,14,1,.8f,1.9f), B(BarrierKind.Choke,10,-1,0,2.4f), B(BarrierKind.DoubleLock,20,1,2.1f,1.65f),
                B(BarrierKind.SlantedFins,15,1,.8f), B(BarrierKind.EnergyFront,14,1), B(BarrierKind.Choke,12,1,.5f,1.8f) },
            new[] { B(BarrierKind.Choke,11,1,.5f,2), B(BarrierKind.EnergyFront,13,1), B(BarrierKind.EnergyFront,13,-1),
                B(BarrierKind.Choke,10,1,0,2.5f), B(BarrierKind.DoubleLock,21,-1,2.15f,1.65f), B(BarrierKind.EnergyIsland,15,-1),
                B(BarrierKind.AlternatingTeeth,19,1,.95f,1.7f), B(BarrierKind.Choke,10,1,0,2.4f), B(BarrierKind.SplitRoute,18,1),
                B(BarrierKind.DoubleLock,21,1,2.15f,1.65f), B(BarrierKind.SlantedFins,15,-1,.95f), B(BarrierKind.EnergyFront,14,-1) },
            new[] { B(BarrierKind.Choke,12,1,0,2.4f), B(BarrierKind.RouteSwitch,23,1), B(BarrierKind.EnergyIsland,14,-1),
                B(BarrierKind.Choke,10,1,0,2.5f), B(BarrierKind.RouteSwitch,23,-1), B(BarrierKind.SlantedFins,14,1,.8f),
                B(BarrierKind.RouteSwitch,23,1), B(BarrierKind.Choke,10,1,0,2.4f), B(BarrierKind.DoubleLock,21,-1,2.1f,1.65f),
                B(BarrierKind.RouteSwitch,23,-1), B(BarrierKind.EnergyFront,15,1) },
            new[] { B(BarrierKind.WaveTunnel,16,1,.95f,1.85f), B(BarrierKind.SlantedFins,16,-1,1.05f,1.7f),
                B(BarrierKind.DoubleLock,22,1,2.15f,1.65f), B(BarrierKind.Choke,11,1,0,2.5f), B(BarrierKind.EnergyIsland,16,1),
                B(BarrierKind.EnergyFront,15,-1), B(BarrierKind.RouteSwitch,23,-1), B(BarrierKind.Choke,10,1,0,2.5f),
                B(BarrierKind.SlantedFins,16,1,1.1f), B(BarrierKind.SplitRoute,19,-1), B(BarrierKind.DoubleLock,22,-1,2.15f,1.65f),
                B(BarrierKind.EnergyFront,16,1) },
            new[] { B(BarrierKind.SlidingGap,16,1,.65f,1.8f), B(BarrierKind.BreathingWalls,16,-1,.5f,1.7f),
                B(BarrierKind.Choke,10,1,0,2.5f), B(BarrierKind.CrimsonComet,19,1), B(BarrierKind.RouteSwitch,23,-1),
                B(BarrierKind.CompressionWave,18,1,.7f,1.7f), B(BarrierKind.Choke,11,1,0,2.5f), B(BarrierKind.SlidingGap,16,-1,.8f,1.7f),
                B(BarrierKind.CrimsonComet,19,-1), B(BarrierKind.BreathingWalls,17,1,.6f,1.65f), B(BarrierKind.RouteSwitch,23,1),
                B(BarrierKind.EnergyFront,15,1), B(BarrierKind.SlantedFins,16,-1,.9f) },
            new[] { B(BarrierKind.Choke,12,1,.65f,1.85f), B(BarrierKind.RouteSwitch,23,1), B(BarrierKind.DoubleLock,22,1,2.2f,1.65f),
                B(BarrierKind.Choke,10,1,0,2.5f), B(BarrierKind.SlantedFins,16,-1,1.1f,1.65f), B(BarrierKind.EnergyIsland,16,1),
                B(BarrierKind.BreathingWalls,17,-1,.6f,1.65f), B(BarrierKind.RouteSwitch,23,-1), B(BarrierKind.Choke,11,1,0,2.5f),
                B(BarrierKind.SplitRoute,19,-1), B(BarrierKind.AlternatingTeeth,20,1,1.1f,1.65f), B(BarrierKind.RouteSwitch,23,1),
                B(BarrierKind.DoubleLock,22,-1,2.2f,1.65f) }
        };
        public static RoadBeat[] Beats(Sector sector) => Sectors.Authored(sector) ? courses[(int)sector - 3] : null;
        public static PatternPlan Plan(Sector sector, int index, PatternDefinition[] library, float origin, float seconds, float speed)
        {
            var beats = Beats(sector);
            RoadBeat beat = beats[Mathf.Clamp(index, 0, beats.Length - 1)];
            PatternDefinition definition = null;
            foreach (var item in library) if (item.kind == beat.Kind) { definition = item; break; }
            if (!definition) throw new System.InvalidOperationException("Road course is missing " + beat.Kind);
            float minimum = CorridorGeometry.MinimumHalfGap(speed);
            float length = Mathf.Max(beat.Length, speed * CorridorGeometry.RouteSlopeCoefficient(beat.Kind, beat.Bend) / 5.5f);
            return new PatternPlan(definition, beat.Side, origin, 0, 0, Vector3.zero, 0, 0, length, length / speed,
                beat.Bend, 3.65f, Mathf.Max(minimum, beat.Gap), index * .71f, startSeconds: seconds);
        }
    }
}
