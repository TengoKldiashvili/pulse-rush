using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace PulseRush.Tests
{
    public sealed class RunnerRulesTests
    {
        [Serializable] sealed class Envelope { public long sequence; public string payload, digest; }

        [Test]
        public void VersionFiveKeepsHistoricalRecordsAndStartsDistanceAndWalletWithoutInventingCurrency()
        {
            string directory = Path.Combine(Path.GetTempPath(), "pulse-runner-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                string payload = "{\"version\":5,\"scoreRulesVersion\":1,\"nickname\":\"Pilot\",\"energyBestScore\":73,\"legacyRelayBestScore\":58,\"sound\":true,\"autoPulseLessonComplete\":true}";
                using var sha = SHA256.Create();
                string digest = Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes("1\n" + payload)));
                File.WriteAllText(Path.Combine(directory, "profile-0.json"), JsonUtility.ToJson(new Envelope { sequence = 1, payload = payload, digest = digest }));
                var store = new SaveStore(directory);
                var data = store.Load();
                Assert.That(data.version, Is.EqualTo(SaveStore.CurrentVersion));
                Assert.That(data.energyBestScore, Is.EqualTo(73));
                Assert.That(data.legacyRelayBestScore, Is.EqualTo(58));
                Assert.That(data.bestDistance, Is.Zero);
                Assert.That(data.energyBalance, Is.Zero);
                Assert.That(data.nickname == "Pilot" && data.sound && data.autoPulseLessonComplete, Is.True);
                data.bestDistance = 1234.567;
                data.energyBalance = 10000000000L;
                store.Write(data);
                var reopened = new SaveStore(directory).Load();
                Assert.That(reopened.bestDistance, Is.EqualTo(data.bestDistance).Within(.000001));
                Assert.That(reopened.energyBalance, Is.EqualTo(data.energyBalance));
                Assert.That(reopened.energyBestScore, Is.EqualTo(73));
            }
            finally { Directory.Delete(directory, true); }
        }

        [Test]
        public void DistanceIntegratesOnlyActualTravelAndResetKeepsTheRecord()
        {
            var progress = new RunProgress();
            progress.Setup(12);
            progress.Advance(.8f);
            Assert.That(progress.Distance, Is.EqualTo(8).Within(.00001));
            Assert.That(progress.NewBest, Is.False);
            progress.Advance(.6f * .25f); // only the first-contact fraction was traveled
            progress.Advance(0);
            progress.Advance(float.NaN);
            progress.Advance(float.PositiveInfinity);
            Assert.That(progress.Distance, Is.EqualTo(9.5).Within(.00001));
            progress.Advance(1);
            Assert.That(progress.Best, Is.EqualTo(19.5).Within(.00001));
            Assert.That(progress.NewBest, Is.True);
            progress.Reset();
            Assert.That(progress.Distance, Is.Zero);
            Assert.That(progress.Best, Is.EqualTo(19.5).Within(.00001));
            Assert.That(progress.NewBest, Is.False);
        }

        [TestCase(.361f)]
        [TestCase(.45f)]
        [TestCase(.5625f)]
        public void SpeedHasPlateausAndAlwaysReservesVisibleDecisionTime(float aspect)
        {
            var root = new GameObject("Runner speed");
            try
            {
                var settings = root.AddComponent<DifficultyManager>();
                float lookAhead = FlightView.ForwardHalfSpan(aspect * 1000, 1000) * 1.4f;
                settings.ConfigureViewport(lookAhead, 10.5f);
                float last = 0;
                for (int meter = 0; meter < 6000; meter++)
                {
                    float speed = settings.Speed(meter);
                    Assert.That(speed, Is.GreaterThanOrEqualTo(last));
                    Assert.That(lookAhead / speed, Is.GreaterThanOrEqualTo(settings.DecisionLead - .0001f));
                    Assert.That(speed, Is.LessThanOrEqualTo(settings.SpeedLimit));
                    last = speed;
                }
                Assert.That(settings.Speed(450), Is.EqualTo(settings.Speed(640)));
                Assert.That(settings.Speed(1000), Is.EqualTo(settings.Speed(1190)));
                Assert.That(settings.Speed(1800), Is.EqualTo(settings.Speed(6000)));
                Assert.That(settings.Speed(6000) / settings.Speed(0), Is.InRange(1.35f, 1.5f));
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [TestCase(false, 1f)]
        [TestCase(true, 1f)]
        [TestCase(false, -1f)]
        [TestCase(true, -1f)]
        public void BothSplitBranchesStayPassableAndTheirPickupsHaveDifferentValues(bool risk, float side)
        {
            var definitions = PatternCatalog.CreateDefaults();
            var root = new GameObject("Split route");
            try
            {
                var d = definitions.Single(item => item.kind == BarrierKind.SplitRoute);
                var p = new PatternPlan(d, side, 2, 0, 0, Vector3.zero, 0, 0, 18, 3, 1.6f, 1.8f, 1.3f);
                var chain = root.AddComponent<ObstacleController>(); chain.Prepare();
                chain.Spawn(p, 0, 0, 0, 4.9f);
                int energy = 0, pickups = 0;
                float offset = -2, y = 0;
                const float dt = 1f / 120;
                while (offset <= p.Length + 1)
                {
                    float old = y;
                    float target = p.BranchY(offset + .12f * 4.9f, risk);
                    y = Mathf.MoveTowards(y, target, 10.5f * .7f * dt);
                    offset += 4.9f * dt;
                    Assert.That(chain.Step(4.9f * dt, 0, new Vector2(0, old), new Vector2(0, y), false,
                        false, Vector2.zero, Vector2.zero, _ => { pickups++; energy += chain.LastPickupBonus ? 2 : 1; }, out _), Is.False,
                        "Branch " + risk + " side " + side + " offset " + offset + " y " + y);
                }
                Assert.That(pickups, Is.EqualTo(3));
                Assert.That(energy, Is.EqualTo(risk ? 6 : 3));
                // Reusing this pooled chain as an ordinary passage must hide all extra branch pickups.
                var normal = new PatternPlan(definitions[0], 1, 0, 0, 0, Vector3.zero, 0, 0, 14, 3, 1);
                chain.Spawn(normal, 0, 0, -4, 3.4f);
                Assert.That(chain.ActiveNodeCount, Is.EqualTo(3));
                Assert.That(root.GetComponentsInChildren<Transform>().Count(t => t.name.StartsWith("Energy node ")), Is.EqualTo(3));
            }
            finally { UnityEngine.Object.DestroyImmediate(root); foreach (var d in definitions) UnityEngine.Object.DestroyImmediate(d); }
        }

        [Test]
        public void DoubleLockRequiresChangingHeightAndTheWallsPreventOutsideBypasses()
        {
            var definitions = PatternCatalog.CreateDefaults();
            var root = new GameObject("Double lock geometry");
            try
            {
                var d = definitions.Single(item => item.kind == BarrierKind.DoubleLock);
                var chain = root.AddComponent<ObstacleController>(); chain.Prepare();
                for (int seed = 0; seed < 48; seed++)
                {
                    var p = new PatternPlanner(new[] { d }, seed, 0).Next(0, 120, 4.9f, 10.5f, .32f, 2, 1800);
                    chain.Spawn(p, 0, 120, -4, 4.9f);
                    foreach (float at in new[] { .34f, .62f })
                    {
                        float x = p.Length * at;
                        Assert.That(chain.Clearance(x, 0), Is.LessThan(0), "The center bypassed a gate.");
                        Assert.That(chain.Clearance(x, p.SafeY(x)), Is.GreaterThan(.7f));
                        Assert.That(chain.Clearance(x, 5), Is.LessThan(0));
                        Assert.That(chain.Clearance(x, -5), Is.LessThan(0));
                    }
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(root); foreach (var d in definitions) UnityEngine.Object.DestroyImmediate(d); }
        }
    }
}
