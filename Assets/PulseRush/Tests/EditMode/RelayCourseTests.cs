using NUnit.Framework;
using UnityEngine;

namespace PulseRush.Tests
{
    public sealed class RelayCourseTests
    {
        [Test]
        public void ScannerChangesFromWarningToActiveAcrossTheSameLane()
        {
            var root = new GameObject("Scanner test");
            try
            {
                var chain = root.AddComponent<ObstacleController>();
                chain.Prepare();
                chain.Spawn(2 - ObstacleController.BarrierOffset, Vector3.zero, 2.20f, 0, false, 0, 0,
                    BarrierKind.Scanner);
                Assert.That(chain.Step(.2f, 0, Vector2.zero, Vector2.zero, false,
                    true, new Vector2(1.4f, 0), new Vector2(2, 0), _ => { }, out bool warningHit), Is.False);
                Assert.That(warningHit, Is.False);
                Assert.That(chain.Step(1.55f, .9f, Vector2.zero, Vector2.zero, false,
                    true, new Vector2(-.5f, 0), new Vector2(.4f, 0), _ => { }, out bool activeHit), Is.True);
                Assert.That(activeHit, Is.True);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void RotatingArmChangesTheBlockedPath()
        {
            var root = new GameObject("Rotating arm test");
            try
            {
                var chain = root.AddComponent<ObstacleController>();
                chain.Prepare();
                chain.Spawn(-ObstacleController.BarrierOffset, Vector3.zero, 1.05f, 0, false, 0, 0, BarrierKind.Arm);
                Assert.That(chain.Step(0, 0, Vector2.zero, Vector2.zero, false,
                    false, Vector2.zero, Vector2.zero, _ => { }, out _), Is.False);
                for (int frame = 1; frame <= 90; frame++)
                    chain.Step(0, frame / 120f, Vector2.zero, Vector2.zero, true,
                        false, Vector2.zero, Vector2.zero, _ => { }, out _);
                Assert.That(chain.Step(0, .75f, Vector2.zero, Vector2.zero, false,
                    false, Vector2.zero, Vector2.zero, _ => { }, out _), Is.True);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void ForkOffersSafePassageAndUnlocksThreeNodesAfterAPulse()
        {
            var root = new GameObject("Fork test");
            try
            {
                var chain = root.AddComponent<ObstacleController>();
                chain.Prepare();
                chain.Spawn(0, new Vector3(2, 2, 2), 2, 0, false, 0, 0, BarrierKind.Fork);
                int points = 0;
                System.Action<bool> collect = full => points += full ? 3 : 1;
                Assert.That(chain.Step(0, 0, new Vector2(-1, 0), new Vector2(6, 0), false,
                    false, Vector2.zero, Vector2.zero, collect, out _), Is.False);
                Assert.That(chain.Step(0, 0, new Vector2(2.05f, 2), new Vector2(6, 2), false,
                    false, Vector2.zero, Vector2.zero, collect, out _), Is.False);
                Assert.That(points, Is.Zero);

                Assert.That(chain.Step(0, 0, new Vector2(-1, 2), new Vector2(6, 2), false,
                    true, new Vector2(-1, 2), new Vector2(1.5f, 2), collect, out bool unlocked), Is.False);
                Assert.That(unlocked, Is.True);
                Assert.That(points, Is.EqualTo(5));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void SweptPickupAwardsExactlyOneBonusForAllThreeNodes()
        {
            var root = new GameObject("Pickup test");
            try
            {
                var chain = root.AddComponent<ObstacleController>();
                chain.Prepare();
                chain.Spawn(0, Vector3.zero, 2, 0, false, 0, 0);
                int pickups = 0, bonuses = 0;
                System.Action<bool> collect = full => { pickups++; if (full) bonuses++; };
                for (int i = 0; i < 2; i++)
                    Assert.That(chain.Step(0, 0, new Vector2(-1, 0), new Vector2(3.45f, 0), false,
                        false, Vector2.zero, Vector2.zero, collect, out _), Is.False);
                Assert.That(pickups, Is.EqualTo(3));
                Assert.That(bonuses, Is.EqualTo(1));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void PulseClearsOnlyTheStripedBarrier(bool breakable)
        {
            var root = new GameObject("Pulse hit test");
            try
            {
                var chain = root.AddComponent<ObstacleController>();
                chain.Prepare();
                chain.Spawn(0, Vector3.zero, 2, 0, breakable, 0, 0);
                float center = ObstacleController.BarrierOffset;
                bool crash = chain.Step(0, 0, new Vector2(center - 1.2f, 2), new Vector2(center - .55f, 2), false,
                    true, new Vector2(center - 1, 2), new Vector2(center + .15f, 2), _ => { }, out bool pulseHit);
                Assert.That(pulseHit, Is.True);
                Assert.That(chain.HasBarrier, Is.EqualTo(!breakable));
                Assert.That(crash, Is.EqualTo(!breakable));
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
