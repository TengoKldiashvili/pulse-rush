using System;
using UnityEngine;

namespace PulseRush
{
    // Every pattern carries a conservative route which works without spending Pulse.
    public sealed class PatternPlanner
    {
        public const float CorridorLength = 4.2f;
        readonly PatternDefinition[] library;
        readonly System.Random random;
        readonly float sharedHalfGap;
        PatternDefinition last;
        float previousExit;
        float previousEnd;
        bool first = true;
        int number;
        int demandingStreak;
        bool recoverNext;
        readonly bool sectorCourse;

        public PatternPlanner(PatternDefinition[] definitions, int seed, float playerY, bool sectorCourse = false)
        {
            library = definitions;
            this.sectorCourse = sectorCourse;
            random = new System.Random(seed);
            previousExit = playerY;
            sharedHalfGap = 3.65f;
            foreach (var item in definitions) if (item) sharedHalfGap = Mathf.Max(sharedHalfGap, item.passageHalfGap);
        }

        public PatternPlan Next(float minimumOrigin, float seconds, float speedLimit, float playerSpeed,
            float reactionSeconds, float targetInterval, float distance = -1)
        {
            float progress = distance < 0 ? seconds : distance;
            var definition = Select(progress);
            if (definition.kind >= BarrierKind.Choke) return Passage(definition, minimumOrigin, seconds, speedLimit, playerSpeed, progress);
            float side = random.Next(2) == 0 ? -1 : 1;
            if (definition.kind == BarrierKind.Scanner && number % 2 == 0) side = -Mathf.Sign(previousExit == 0 ? 1 : previousExit);
            float amplitude = definition.kind == BarrierKind.MovingBlock ? Mathf.Clamp(definition.motionAmplitude, 0, .7f) : 0;
            float safe = 0, center;
            switch (definition.kind)
            {
                case BarrierKind.Scanner:
                    safe = -side * 1.32f;
                    center = side * 2.20f;
                    break;
                case BarrierKind.Arm:
                    safe = -side * 1.22f;
                    center = side * 1.05f;
                    break;
                case BarrierKind.Fork:
                    center = side * 2.18f;
                    break;
                case BarrierKind.PulseGate:
                    center = side * 1.95f;
                    break;
                default:
                    center = side * Mathf.Max(2.18f + amplitude, Mathf.Abs(definition.nodeRoute.z));
                    break;
            }

            float bend = Mathf.Sign(definition.corridorBend) * Mathf.Min(Mathf.Abs(definition.corridorBend),
                playerSpeed * .60f * CorridorLength / (Mathf.PI * Mathf.Max(1, speedLimit)));
            float stride = ObstacleController.NodeSpacing;
            float maxShift = stride / Mathf.Max(1, speedLimit) * playerSpeed * .65f;
            var nodes = definition.nodeRoute * side;
            nodes.y = Mathf.MoveTowards(nodes.x, nodes.y, maxShift);
            nodes.z = Mathf.MoveTowards(nodes.y, nodes.z, maxShift);
            if (definition.kind == BarrierKind.Scanner)
                nodes.z = Mathf.MoveTowards(nodes.y, safe * .55f, maxShift);
            if (definition.kind == BarrierKind.Corridor)
            {
                nodes = new Vector3(0, side * bend * .86f, side * bend * .69f);
            }

            float end = definition.kind == BarrierKind.Arm ? 6.05f :
                definition.kind == BarrierKind.Corridor ? CorridorLength + .35f : 5.35f;
            float transition = reactionSeconds + Mathf.Abs(safe - previousExit) / (playerSpeed * .65f) + .08f;
            float origin = minimumOrigin;
            if (!first) origin = Mathf.Max(origin, previousEnd + speedLimit * transition + PlayerController.HalfWidth * 2);
            float interval = Mathf.Max(targetInterval, (end + 1.05f) / Mathf.Max(1, speedLimit));
            previousExit = safe;
            previousEnd = origin + end;
            first = false;
            last = definition;
            number++;
            return new PatternPlan(definition, side, origin, center, amplitude, nodes, safe, safe, end, interval, bend);
        }

        public void Scroll(float distance) => previousEnd -= distance;

        public PatternPlan Opening(float origin, float length, float firstNode)
        {
            var definition = library[0];
            previousEnd = origin + length;
            previousExit = 0;
            first = false;
            last = definition;
            number++;
            return new PatternPlan(definition, 1, origin, 0, 0, Vector3.zero, 0, 0, length,
                length / 2.8f, 0, sharedHalfGap, sharedHalfGap, 0, firstNode, 1.45f, opening: true);
        }

        PatternPlan Passage(PatternDefinition definition, float minimumOrigin, float seconds, float speed, float playerSpeed, float progress)
        {
            float side = random.Next(2) == 0 ? -1 : 1;
            float bend = Mathf.Min(1.1f, definition.passageBend * .55f) * Mathf.Lerp(.88f, 1.05f, (float)random.NextDouble());
            float mastery = sectorCourse ? 0 : Mathf.SmoothStep(0, 1, Mathf.InverseLerp(800, 3000, progress));
            bool directional = definition.kind != BarrierKind.EnergyIsland && definition.kind != BarrierKind.EnergyFront &&
                definition.kind != BarrierKind.CrimsonComet && definition.kind != BarrierKind.SplitRoute;
            if (directional) bend = Mathf.Min(1.3f, bend + mastery * .18f);
            bool recovery = recoverNext &&
                (definition.kind == BarrierKind.Choke || definition.kind == BarrierKind.WaveTunnel);
            if (recovery) bend *= .35f;
            if (definition.kind == BarrierKind.DoubleLock)
                bend = Mathf.Max(bend, CorridorGeometry.MinimumHalfGap(speed) + .45f);
            float temporal = definition.kind == BarrierKind.SlidingGap ? bend * definition.passageFrequency :
                definition.kind == BarrierKind.CompressionWave ? bend * definition.passageFrequency * 1.1f : 0;
            float slope = CorridorGeometry.RouteSlopeCoefficient(definition.kind, bend);
            float lateralBudget = playerSpeed * (definition.kind == BarrierKind.DoubleLock ? .65f : Mathf.Lerp(.42f, .58f, mastery));
            float length = Mathf.Max(definition.kind == BarrierKind.RouteSwitch ? 23 : definition.passageLength, speed * slope / Mathf.Max(1, lateralBudget - temporal));
            float comfort = progress < 420 ? .20f : progress < 1200 ? .10f : 0;
            float minimum = Mathf.Max(definition.passageTightHalfGap, CorridorGeometry.MinimumHalfGap(speed)) + comfort;
            float tight = Mathf.Min(sharedHalfGap, minimum + (random.NextDouble() < .28 ? 0 : .23f));
            if (definition.kind == BarrierKind.DoubleLock) tight = Mathf.Min(tight, bend - .30f);
            if (recovery) tight = Mathf.Max(tight, 2.5f);
            bool bonus = !recovery && progress >= 300 && (definition.kind == BarrierKind.Choke ||
                definition.kind == BarrierKind.WaveTunnel) && random.NextDouble() < .25;
            float origin = first ? minimumOrigin : previousEnd;
            var plan = new PatternPlan(definition, side, origin, 0, 0, Vector3.zero, 0, 0, length,
                length / Mathf.Max(1, speed), bend, sharedHalfGap, tight,
                (float)random.NextDouble() * Mathf.PI * 2, startSeconds: seconds, bonusRoute: bonus, recovery: recovery);
            previousEnd = origin + length;
            demandingStreak = definition.kind == BarrierKind.Choke || definition.kind == BarrierKind.WaveTunnel ? 0 : demandingStreak + 1;
            recoverNext = demandingStreak >= 2 || definition.kind == BarrierKind.EnergyIsland ||
                definition.kind == BarrierKind.EnergyFront || definition.kind == BarrierKind.CrimsonComet ||
                definition.kind == BarrierKind.CompressionWave || definition.kind == BarrierKind.SplitRoute;
            previousExit = 0;
            first = false;
            last = definition;
            number++;
            return plan;
        }

        PatternDefinition Select(float seconds)
        {
            if (number < 2 && library[0].kind < BarrierKind.Choke) return library[number % Mathf.Min(2, library.Length)];
            float total = 0;
            foreach (var item in library)
                if (Eligible(item, seconds) && PacingAllows(item)) total += item.weight;
            if (total <= 0) return library[0];
            double roll = random.NextDouble() * total;
            foreach (var item in library)
            {
                if (!Eligible(item, seconds) || !PacingAllows(item)) continue;
                roll -= item.weight;
                if (roll <= 0) return item;
            }
            return library[0];
        }

        bool PacingAllows(PatternDefinition item) => !recoverNext ||
            item.kind == BarrierKind.Choke || item.kind == BarrierKind.WaveTunnel;

        bool Eligible(PatternDefinition item, float seconds) => item != null && item != last &&
            (sectorCourse || item.availableAfter <= seconds) && item.weight > 0 && IsValid(item);

        public static bool IsValid(PatternDefinition definition)
        {
            if (definition && definition.kind >= BarrierKind.Choke)
                return !string.IsNullOrEmpty(definition.patternId) && definition.kind <= BarrierKind.RouteSwitch &&
                    definition.passageLength >= 8 && definition.passageHalfGap >= 3.4f &&
                    definition.passageTightHalfGap >= .95f && definition.passageTightHalfGap <= definition.passageHalfGap &&
                    definition.passageBend >= .5f && definition.passageBend <= 2.2f &&
                    definition.passageFrequency >= .25f && definition.passageFrequency <= .8f;
            return definition && !string.IsNullOrEmpty(definition.patternId) &&
                definition.motionAmplitude >= 0 && definition.motionAmplitude <= .7f &&
                definition.motionFrequency >= .4f && definition.motionFrequency <= 2.2f &&
                definition.corridorHalfGap >= .95f && Mathf.Abs(definition.corridorBend) <= 1.3f &&
                definition.laserWarningSeconds >= .45f && definition.laserActiveSeconds >= .25f &&
                definition.armDegreesPerSecond >= 50 && definition.armDegreesPerSecond <= 140;
        }
    }
}
