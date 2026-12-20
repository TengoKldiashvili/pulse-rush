using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace PulseRush.Tests
{
    public sealed class PolishRulesTests
    {
        [Serializable] sealed class Envelope { public long sequence; public string payload, digest; }

        [Test]
        public void VersionFourArchivesEarlierRulesAndKeepsNewRecordSeparateOnReopen()
        {
            string directory = Path.Combine(Path.GetTempPath(), "pulse-migration-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                string payload = "{\"version\":4,\"nickname\":\"Vector\",\"bestScore\":12,\"relayBestScore\":58,\"movementLessonComplete\":true,\"pulseLessonComplete\":true,\"autoPulseLessonComplete\":true,\"reducedEffects\":true,\"sound\":false,\"vibration\":true}";
                WriteEnvelope(Path.Combine(directory, "profile-0.json"), 7, payload);
                var store = new SaveStore(directory);
                var data = store.Load();
                Assert.That(data.version, Is.EqualTo(SaveStore.CurrentVersion));
                Assert.That(data.scoreRulesVersion, Is.EqualTo(SaveStore.CurrentScoreRules));
                Assert.That(data.energyBestScore, Is.Zero);
                Assert.That(data.legacyRelayBestScore, Is.EqualTo(58));
                Assert.That(data.relayBestScore, Is.EqualTo(58));
                Assert.That(data.bestScore, Is.EqualTo(12));
                Assert.That(data.nickname, Is.EqualTo("Vector"));
                Assert.That(data.autoPulseLessonComplete && data.movementLessonComplete && data.pulseLessonComplete && data.reducedEffects && data.vibration, Is.True);
                Assert.That(data.sound, Is.False);
                data.energyBestScore = 7;
                store.Write(data);
                var reopened = new SaveStore(directory).Load();
                Assert.That(reopened.energyBestScore, Is.EqualTo(7));
                Assert.That(reopened.legacyRelayBestScore, Is.EqualTo(58));
                string future = Path.Combine(directory, "profile-0.json");
                WriteEnvelope(future, 9, "{\"version\":5,\"scoreRulesVersion\":99,\"nickname\":\"Future\",\"energyBestScore\":100}");
                string snapshot = File.ReadAllText(future);
                var reader = new SaveStore(directory);
                reader.Load();
                Assert.That(reader.ReadOnly, Is.True);
                reader.Write(reopened);
                Assert.That(File.ReadAllText(future), Is.EqualTo(snapshot));
            }
            finally { Directory.Delete(directory, true); }
        }

        [TestCase(.5625f)]
        [TestCase(.45f)]
        [TestCase(.361f)]
        public void FrontIsReadyBeforeVisibilityAndKeepsItsOpeningOnEveryViewport(float aspect)
        {
            var defs = PatternCatalog.CreateDefaults();
            var root = new GameObject("Viewport warning");
            try
            {
                float right = 6 * aspect, playerX = -right * .4f;
                var difficulty = root.AddComponent<DifficultyManager>();
                difficulty.ConfigureViewport(right - playerX, 10.5f);
                float speed = difficulty.Speed(120);
                var d = defs.Single(item => item.kind == BarrierKind.EnergyFront);
                var plan = new PatternPlan(d, 1, right + 2, 0, 0, Vector3.zero, 0, 0, 18, 3, .9f,
                    1.8f, 1.4f, startSeconds: 120);
                var controller = root.AddComponent<ObstacleController>(); controller.Prepare();
                controller.Spawn(plan, 0, 120, playerX, speed, right);
                var feature = root.GetComponentInChildren<PassageFeatures>();
                Assert.That(feature.FrontLive, Is.True, "Front is solid and fully drawn while still offscreen.");
                float initialOffset = feature.FeatureWorldX - plan.Origin;
                float now = 120;
                for (int frame = 0; frame < 900; frame++)
                {
                    now += 1f / 120;
                    controller.Step(speed / 120, now, new Vector2(playerX, 0), new Vector2(playerX, 0),
                        true, false, Vector2.zero, Vector2.zero, _ => { }, out _);
                    Assert.That(feature.FrontLive, Is.True);
                    Assert.That(feature.FeatureWorldX - controller.X, Is.EqualTo(initialOffset).Within(.001f));
                    if (feature.FeatureWorldX - .24f <= right)
                    {
                        Assert.That(feature.FeatureWorldX - playerX - .24f,
                            Is.GreaterThanOrEqualTo(speed * .98f), "Visible reaction reserve disappeared.");
                        break;
                    }
                }

            }
            finally { UnityEngine.Object.DestroyImmediate(root); foreach (var d in defs) UnityEngine.Object.DestroyImmediate(d); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FastSwipesReportFirstContactInsteadOfTheirFreeEndPoint(bool island)
        {
            var defs = PatternCatalog.CreateDefaults();
            var root = new GameObject("First contact");
            try
            {
                var d = defs.Single(item => item.kind == (island ? BarrierKind.EnergyIsland : BarrierKind.Choke));
                var controller = root.AddComponent<ObstacleController>(); controller.Prepare();
                var p = new PatternPlan(d, 1, 0, 0, 0, Vector3.zero, 0, 0, 20, 3, 0, 1.8f, 1.8f, .1f);
                controller.Spawn(p, 0, 0, -4, 7);
                float x = island ? 20 * .52f : 4;
                var from = new Vector2(x, island ? -2 : 0);
                var to = new Vector2(x, island ? 2 : 4);
                int collected = 0;
                Assert.That(controller.Step(0, 0, from, to, false, false, Vector2.zero, Vector2.zero,
                    _ => collected++, out _), Is.True);
                Vector2 contact = Vector2.Lerp(from, to, controller.ImpactTime);
                if (island) Assert.That(contact.y, Is.InRange(-1.1f, -.8f));
                else Assert.That(contact.y, Is.EqualTo(1.8f - PlayerController.HalfHeight).Within(.005f));
                controller.FreezeAt(controller.ImpactTime, 0);
                Assert.That(Mathf.Abs(controller.Clearance(contact.x, contact.y)), Is.LessThan(.006f));
                if (!island) Assert.That(collected, Is.EqualTo(1), "A crystal reached before contact should still score.");
                else Assert.That(controller.Clearance(to.x, to.y), Is.GreaterThan(.5f));
            }
            finally { UnityEngine.Object.DestroyImmediate(root); foreach (var d in defs) UnityEngine.Object.DestroyImmediate(d); }
        }

        static void WriteEnvelope(string path, long sequence, string payload)
        {
            using var sha = SHA256.Create();
            string digest = Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(sequence + "\n" + payload)));
            File.WriteAllText(path, JsonUtility.ToJson(new Envelope { sequence = sequence, payload = payload, digest = digest }));
        }
    }
}
