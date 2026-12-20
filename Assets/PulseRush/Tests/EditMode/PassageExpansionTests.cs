using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace PulseRush.Tests
{
    public sealed class PassageExpansionTests
    {
        [Test]
        public void NewTypesUnlockGraduallyAndAreFollowedByRecovery()
        {
            var defs = PatternCatalog.CreateDefaults();
            try
            {
                Assert.That(defs.Length, Is.EqualTo(13));
                var planner = new PatternPlanner(defs, 941, 0);
                PatternPlan previous = default;
                int newKinds = 0, bonus = 0, recoveries = 0;
                for (int i = 0; i < 1200; i++)
                {
                    float now = (i % 151) * 20;
                    var p = planner.Next(0, now, 7, 10.5f, .34f, 1.8f);
                    Assert.That(p.Definition.availableAfter, Is.LessThanOrEqualTo(now));
                    if (previous.Definition && (previous.Kind == BarrierKind.EnergyIsland || previous.Kind == BarrierKind.EnergyFront || previous.Kind == BarrierKind.CrimsonComet || previous.Kind == BarrierKind.CompressionWave || previous.Kind == BarrierKind.SplitRoute))
                    {
                        Assert.That(p.Kind == BarrierKind.Choke || p.Kind == BarrierKind.WaveTunnel, Is.True);
                        Assert.That(p.Recovery, Is.True);
                        Assert.That(p.TightHalfGap, Is.GreaterThanOrEqualTo(1.65f));
                        Assert.That(p.BonusRoute, Is.False);
                        recoveries++;
                    }
                    if (p.Kind >= BarrierKind.EnergyIsland) newKinds |= 1 << ((int)p.Kind - (int)BarrierKind.EnergyIsland);
                    if (p.BonusRoute) bonus++;
                    previous = p;
                }
                Assert.That(newKinds, Is.EqualTo(255));
                Assert.That(bonus, Is.GreaterThan(15));
                Assert.That(recoveries, Is.GreaterThan(50));
            }
            finally { foreach (var d in defs) UnityEngine.Object.DestroyImmediate(d); }
        }

        [TestCase(BarrierKind.EnergyIsland, .3f)]
        [TestCase(BarrierKind.EnergyIsland, 4f)]
        [TestCase(BarrierKind.CrimsonComet, 1.1f)]
        public void InnerHazardsHaveTwoVisibleBranchesAndRejectSweptCrossings(BarrierKind kind, float phase)
        {
            var defs = PatternCatalog.CreateDefaults();
            var root = new GameObject("Inner passage collision");
            try
            {
                var d = defs.Single(item => item.kind == kind);
                var controller = root.AddComponent<ObstacleController>();
                controller.Prepare();
                var plan = new PatternPlan(d, 1, 0, 0, 0, Vector3.zero, 0, 0, 20, 3, 1.7f,
                    1.8f, 1.4f, phase);
                controller.Spawn(plan, 0, 0, -4, 7);
                var feature = root.GetComponentInChildren<PassageFeatures>();
                float x = feature.FeatureWorldX;
                // Both sides of the island remain navigable; the comet's certified branch is the opposite side.
                foreach (float y in kind == BarrierKind.EnergyIsland ? new[] { -1.95f, 1.95f } : new[] { -1.65f })
                {
                    Assert.That(controller.Step(0, 0, new Vector2(x, y), new Vector2(x, y), false,
                        false, Vector2.zero, Vector2.zero, _ => { }, out _), Is.False);
                }
                Assert.That(controller.Step(0, 0, new Vector2(x, -2), new Vector2(x, 2), false,
                    false, Vector2.zero, Vector2.zero, _ => { }, out _), Is.True, "A fast drag crossed the visible obstacle.");
                foreach (float y in new[] { -5f, 5f })
                    Assert.That(controller.Step(0, 0, new Vector2(x, y), new Vector2(x, y), false,
                        false, Vector2.zero, Vector2.zero, _ => { }, out _), Is.True, "Outer bypass.");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); foreach (var d in defs) UnityEngine.Object.DestroyImmediate(d); }
        }

        [Test]
        public void FrontIsFullyReadyOnSpawnAndKeepsTheSameGapOnPoolReuse()
        {
            var defs = PatternCatalog.CreateDefaults();
            var root = new GameObject("Ready front");
            try
            {
                var d = defs.Single(item => item.kind == BarrierKind.EnergyFront);
                var plan = new PatternPlan(d, 1, 0, 0, 0, Vector3.zero, 0, 0, 15, 3, .9f, 1.8f, 1.4f);
                var controller = root.AddComponent<ObstacleController>(); controller.Prepare();
                for (int reuse = 0; reuse < 3; reuse++)
                {
                    controller.Spawn(plan, 0, reuse * 100, -4, 7, 6);
                    var front = root.GetComponentInChildren<PassageFeatures>();
                    Assert.That(front.FrontLive, Is.True);
                    float x = front.FeatureWorldX;
                    Assert.That(front.Hit(new Vector2(x, .9f), new Vector2(x, .9f), 0, 0), Is.False);
                    Assert.That(front.Hit(new Vector2(x, 3.3f), new Vector2(x, 3.3f), 0, 0), Is.True);
                    controller.Step(3, reuse * 100 + .4f, new Vector2(-4, 0), new Vector2(-4, 0), true,
                        false, Vector2.zero, Vector2.zero, _ => { }, out _);
                    Assert.That(front.FeatureWorldX + 3, Is.EqualTo(x).Within(.001f));
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(root); foreach (var d in defs) UnityEngine.Object.DestroyImmediate(d); }
        }

        [TestCase(BarrierKind.EnergyIsland)]
        [TestCase(BarrierKind.EnergyFront)]
        [TestCase(BarrierKind.CrimsonComet)]
        [TestCase(BarrierKind.CompressionWave)]
        [TestCase(BarrierKind.DoubleLock)]
        [TestCase(BarrierKind.SlantedFins)]
        [TestCase(BarrierKind.SplitRoute)]
        public void EachNewTypeHasACertifiedRouteAcrossSpeedsAndMotionPhases(BarrierKind kind)
        {
            var defs = PatternCatalog.CreateDefaults();
            var root = new GameObject("New type route certification");
            try
            {
                var d = defs.Single(item => item.kind == kind);
                var controller = root.AddComponent<ObstacleController>(); controller.Prepare();
                for (int seed = 0; seed < 36; seed++)
                {
                    float speed = Mathf.Lerp(2.6f, 7, seed % 9 / 8f);
                    var measure = new PatternPlanner(new[] { d }, seed, 0).Next(0, 120, speed, 10.5f, .34f, 2);
                    var p = new PatternPlan(d, measure.Side, 2, 0, 0, Vector3.zero, 0, 0,
                        measure.Length, 2, measure.CorridorBend, measure.HalfGap, measure.TightHalfGap,
                        seed * .73f, startSeconds: 120);
                    controller.Spawn(p, 0, 120, 0, speed);
                    float t = 120, offset = -2, y = 0;
                    const float dt = 1f / 120;
                    while (offset <= p.Length + .3f)
                    {
                        float old = y;
                        // Reaction delay at the segment entrance, then a conservative finite-speed follower.
                        float target = offset < speed * .34f ? 0 : p.SafeY(offset + speed * .12f, t + .12f);
                        y = Mathf.MoveTowards(y, target, 10.5f * .70f * dt);
                        t += dt; offset += speed * dt;
                        if (controller.Step(speed * dt, t, new Vector2(0, old), new Vector2(0, y), false,
                            false, Vector2.zero, Vector2.zero, _ => { }, out _))
                            Assert.Fail(kind + " route failed at speed " + speed + " seed " + seed + " offset " + offset);
                    }
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(root); foreach (var d in defs) UnityEngine.Object.DestroyImmediate(d); }
        }

        [Test]
        public void BonusPickupsAreOptionalReachableAndCollectedOnlyOnce()
        {
            var defs = PatternCatalog.CreateDefaults();
            var root = new GameObject("Risk route");
            try
            {
                var d = defs[0];
                var plan = new PatternPlan(d, 1, 2, 0, 0, Vector3.zero, 0, 0, 14, 3, .8f,
                    1.8f, 1.4f, bonusRoute: true);
                var controller = root.AddComponent<ObstacleController>(); controller.Prepare();
                controller.Spawn(plan, 0, 0, 0, 7);
                int pickups = 0;
                Action<bool> collect = _ => pickups++;
                float x = 2, y = 0;
                for (int i = 0; i < 500; i++)
                {
                    float offset = -x;
                    int node = Mathf.Clamp(Mathf.FloorToInt((offset - plan.NodeStart) / plan.NodeStride + .5f), 0, 2);
                    float target = plan.PickupY(node, 0), old = y;
                    y = Mathf.MoveTowards(y, target, 10.5f / 120 * .7f);
                    x -= 7f / 120;
                    Assert.That(controller.Step(7f / 120, 0, new Vector2(0, old), new Vector2(0, y), false,
                        false, Vector2.zero, Vector2.zero, collect, out _), Is.False);
                }
                Assert.That(pickups, Is.EqualTo(3));
            }
            finally { UnityEngine.Object.DestroyImmediate(root); foreach (var d in defs) UnityEngine.Object.DestroyImmediate(d); }
        }
    }
}
