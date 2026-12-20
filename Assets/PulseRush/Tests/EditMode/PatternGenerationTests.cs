using System;
using NUnit.Framework;
using UnityEngine;

namespace PulseRush.Tests
{
    public sealed class PatternGenerationTests
    {
        [Test]
        public void OneThousandSeedsKeepContinuousReachablePassagesWithSpeedAwareClearance()
        {
            var library = Resources.LoadAll<PatternDefinition>("Patterns");
            Assert.That(library.Length, Is.EqualTo(13));
            int encountered = 0;
            for (int seed = 0; seed < 1000; seed++)
            {
                float speed = Mathf.Lerp(3.4f, 7, seed % 23 / 22f);
                var planner = new PatternPlanner(library, seed, 0);
                float end = 0, previousGap = 3.65f;
                for (int segment = 0; segment < 80; segment++)
                {
                    var plan = planner.Next(end, segment * 40, speed, 10.5f, .34f, 1.8f);
                    Assert.That(plan.IsPassage && PatternPlanner.IsValid(plan.Definition), Is.True);
                    Assert.That(plan.Origin, Is.EqualTo(end).Within(.001f));
                    Assert.That(plan.HalfGap, Is.EqualTo(previousGap).Within(.001f));
                    Assert.That(plan.TightHalfGap, Is.GreaterThanOrEqualTo(CorridorGeometry.MinimumHalfGap(speed) - .001f));
                    encountered |= 1 << ((int)plan.Kind - (int)BarrierKind.Choke);
                    for (int phase = 0; phase < 3; phase++)
                    {
                        float now = phase * 4.1f;
                        for (int sample = 0; sample <= 32; sample++)
                        {
                            float offset = plan.Length * sample / 32;
                            CorridorGeometry.Sample(plan, offset, now, out float low, out float high);
                            if (high-low < plan.TightHalfGap*2-.001f) Assert.Fail("Closed passage for seed " + seed);
                            float velocity = Mathf.Abs(plan.SafeY(offset + speed * .001f, now + .001f) - plan.SafeY(offset, now)) / .001f;
                            float mastery = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(800, 3000, segment * 40));
                            float budget = plan.Kind == BarrierKind.DoubleLock ? .68f : Mathf.Lerp(.45f, .61f, mastery);
                            if (velocity > 10.5f * budget) Assert.Fail("Unreachable slope for " + plan.Kind + " seed " + seed + " velocity " + velocity);
                        }
                        Assert.That(plan.SafeY(0, now), Is.EqualTo(0).Within(.001f));
                        Assert.That(plan.SafeY(plan.Length, now), Is.EqualTo(0).Within(.001f));
                    }
                    end = plan.Origin + plan.Length;
                    previousGap = plan.HalfGap;
                }
            }
            Assert.That(encountered, Is.EqualTo(8191));
        }

        [TestCase(2.16f, 7)]
        [TestCase(3f, 11)]
        [TestCase(4.5f, 29)]
        [TestCase(6f, 74)]
        public void DelayedSpeedBoundedPilotSurvivesPooledPassagesWithoutPulse(float right, int seed)
        {
            var root = new GameObject("Certified route");
            try
            {
                const float dt = 1f / 120;
                float seconds = 90, reactAt = 0;
                var player = root.AddComponent<PlayerController>();
                var settings = root.AddComponent<DifficultyManager>();
                var spawner = root.AddComponent<ObstacleSpawner>();
                player.Place(-right * .4f, 0);
                spawner.Setup(settings, player);
                spawner.ResetCourse(right, seconds, 1.2f, seed, 1800);
                var pool = root.GetComponentsInChildren<ObstacleController>(true);
                ObstacleController tracked = null;
                Action collect = () => { };
                for (int step = 0; step < 120 * 120; step++)
                {
                    ObstacleController current = null;
                    foreach (var chain in pool)
                    {
                        if (!chain.isActiveAndEnabled || chain.X > player.X + .002f || chain.End < player.X - .002f) continue;
                        if (current == null || chain.X > current.X) current = chain;
                    }
                    Assert.That(current, Is.Not.Null, "The continuous corridor has a hole.");
                    if (current != tracked) { tracked = current; reactAt = seconds + settings.ReactionReserve; }
                    float target = player.Y;
                    if (seconds >= reactAt)
                        target = current.Plan.SafeY(player.X - current.X + settings.Speed((float)spawner.DistanceMeters) * .12f, seconds + .12f);
                    float old = player.Y;
                    player.Place(player.X, Mathf.MoveTowards(old, target, dt * player.Speed * .70f));
                    seconds += dt;
                    if (spawner.Step(dt, seconds, -right, right, old, false, collect))
                        Assert.Fail("Certified route collided with " + current.Kind + " for seed " + seed + " at " + seconds);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [Test]
        public void WallsRejectOuterBypassesAndRapidVerticalCrossings()
        {
            var root = new GameObject("Passage collision");
            var defs = PatternCatalog.CreateDefaults();
            try
            {
                var controller = root.AddComponent<ObstacleController>();
                controller.Prepare();
                var plan = new PatternPlan(defs[0], 1, -5, 0, 0, Vector3.zero, 0, 0, 10, 2, 1.5f, 1.8f, 1.1f);
                controller.Spawn(plan, 0, 0, 0, 7);
                foreach(float y in new[]{-5f,5f})
                    Assert.That(controller.Step(0,0,new Vector2(0,y),new Vector2(0,y),false,false,Vector2.zero,Vector2.zero,_=>{},out _),Is.True);
                Assert.That(controller.Step(0,0,new Vector2(0,1.5f),new Vector2(0,1.5f),false,false,Vector2.zero,Vector2.zero,_=>{},out _),Is.False);
                Assert.That(controller.Step(0,0,new Vector2(0,1.5f),new Vector2(0,-3),false,false,Vector2.zero,Vector2.zero,_=>{},out _),Is.True);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); foreach(var d in defs)UnityEngine.Object.DestroyImmediate(d); }
        }
    }
}
