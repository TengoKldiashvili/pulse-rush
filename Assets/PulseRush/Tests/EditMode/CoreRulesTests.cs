using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace PulseRush.Tests
{
    public sealed class CoreRulesTests
    {
        [Test]
        public void InterstitialNeedsThreeRunsAndThreeMinutes()
        {
            var pacing = new AdPacing(1, 1, 0);
            pacing.CompletedRun();
            pacing.CompletedRun();
            Assert.That(pacing.CanInterrupt(240), Is.False);
            pacing.CompletedRun();
            Assert.That(pacing.CanInterrupt(179.999), Is.False);
            Assert.That(pacing.CanInterrupt(180), Is.True);
            pacing.EndedFullscreen(true, 180);
            Assert.That(pacing.CanInterrupt(999), Is.False);
        }

        [Test]
        public void RewardRestartsCooldownAndOnlyConfirmedRewardConsumesContinue()
        {
            var pacing = new AdPacing(3, 180, 0);
            for (int i = 0; i < 3; i++) pacing.CompletedRun();
            Assert.That(pacing.CanReward(0), Is.True);
            pacing.EndedFullscreen(false, 190);
            Assert.That(pacing.CanInterrupt(369), Is.False);
            Assert.That(pacing.CanReward(369), Is.False);
            Assert.That(pacing.CanInterrupt(370), Is.True);
            Assert.That(pacing.CanReward(370), Is.True);

            var continuation = new Continuation();
            Assert.That(continuation.TryGrant(false), Is.False);
            Assert.That(continuation.TryGrant(true), Is.True);
            Assert.That(continuation.TryGrant(true), Is.False);
            continuation.Reset();
            Assert.That(continuation.TryGrant(true), Is.True);
        }

        [Test]
        public void SweptCollisionCatchesCrossingsBetweenSamples()
        {
            Assert.That(ObstacleMath.SweptBox(new Vector2(-5, 2), new Vector2(5, 2), -.2f, .4f, 1, 3), Is.True);
            Assert.That(ObstacleMath.SweptBox(new Vector2(-5, 0), new Vector2(5, 0), -.2f, .4f, 1, 3), Is.False);
            Assert.That(ObstacleMath.SweptBox(new Vector2(-1, -1), new Vector2(1, 1), -.2f, .4f, -.2f, .4f), Is.True);
            Assert.That(ObstacleMath.SweptBox(new Vector2(0, -5), new Vector2(0, 5), -.2f, .4f, 1, 3), Is.True);
        }

        [Test]
        public void SaveSurvivesReopenInterruptedWriteAndCorruptNewestSlot()
        {
            WithStore((folder, store) =>
            {
                var data = store.Load();
                data.nickname = "Vector";
                data.sound = false;
                data.bestScore = 10;
                store.Write(data);
                data.bestScore = 12;
                data.relayBestScore = 5;
                data.movementLessonComplete = true;
                data.pulseLessonComplete = true;
                data.autoPulseLessonComplete = true;
                data.reducedEffects = true;
                store.Write(data);
                data.bestScore = 14;
                store.Write(data); // Exercise replacement of an occupied slot.

                var reopened = new SaveStore(folder);
                File.WriteAllText(Path.Combine(folder, "profile-1.json.tmp"), "interrupted");
                Assert.That(reopened.Load().bestScore, Is.EqualTo(14));

                File.WriteAllText(Path.Combine(folder, "profile-0.json"), "damaged");
                var recovered = reopened.Load();
                Assert.That(recovered.nickname, Is.EqualTo("Vector"));
                Assert.That(recovered.bestScore, Is.EqualTo(12));
                Assert.That(recovered.relayBestScore, Is.EqualTo(5));
                Assert.That(recovered.movementLessonComplete, Is.True);
                Assert.That(recovered.pulseLessonComplete, Is.True);
                Assert.That(recovered.autoPulseLessonComplete, Is.True);
                Assert.That(recovered.reducedEffects, Is.True);
                Assert.That(recovered.sound, Is.False);
                Assert.That(recovered.vibration, Is.True);
            });
        }

        [Test]
        public void SaveMigratesOlderPayloadAndProtectsNewerFormatFromOverwrite()
        {
            WithStore((folder, store) =>
            {
                WriteEnvelope(Path.Combine(folder, "profile-0.json"), 1,
                    "{\"version\":0,\"name\":\"Legacy\",\"record\":42,\"muted\":true,\"noHaptics\":false}");
                var migrated = store.Load();
                Assert.That(migrated.version, Is.EqualTo(SaveStore.CurrentVersion));
                Assert.That(migrated.nickname, Is.EqualTo("Legacy"));
                Assert.That(migrated.bestScore, Is.EqualTo(42));
                Assert.That(migrated.relayBestScore, Is.Zero);
                Assert.That(migrated.movementLessonComplete, Is.False);
                Assert.That(migrated.sound, Is.False);
                store.Write(migrated);

                var future = Path.Combine(folder, "profile-0.json");
                WriteEnvelope(future, 3, "{\"version\":" + (SaveStore.CurrentVersion + 1) + ",\"nickname\":\"Future\",\"bestScore\":99}");
                string snapshot = File.ReadAllText(future);
                Assert.That(store.Load().bestScore, Is.EqualTo(42));
                Assert.That(store.ReadOnly, Is.True);
                migrated.bestScore++;
                store.Write(migrated);
                Assert.That(File.ReadAllText(future), Is.EqualTo(snapshot));

                WriteEnvelope(future, 4, "{\"version\":1,\"nickname\":\"Pilot\",\"bestScore\":27}");
                var previous = store.Load();
                Assert.That(store.ReadOnly, Is.False);
                Assert.That(previous.version, Is.EqualTo(SaveStore.CurrentVersion));
                Assert.That(previous.bestScore, Is.EqualTo(27));
                Assert.That(previous.relayBestScore, Is.Zero);
                Assert.That(previous.movementLessonComplete, Is.False);
                WriteEnvelope(future, 5, "{\"version\":2,\"nickname\":\"Relay\",\"bestScore\":27,\"relayBestScore\":81,\"movementLessonComplete\":true}");
                var relay = store.Load();
                Assert.That(relay.version, Is.EqualTo(SaveStore.CurrentVersion));
                Assert.That(relay.relayBestScore, Is.EqualTo(81));
                Assert.That(relay.movementLessonComplete, Is.True);
                Assert.That(relay.pulseLessonComplete, Is.False);
                WriteEnvelope(future, 6, "{\"version\":3,\"nickname\":\"Upgraded\",\"bestScore\":27,\"relayBestScore\":81,\"movementLessonComplete\":true,\"pulseLessonComplete\":true}");
                var upgraded = store.Load();
                Assert.That(upgraded.nickname, Is.EqualTo("Upgraded"));
                Assert.That(upgraded.relayBestScore, Is.EqualTo(81));
                Assert.That(upgraded.pulseLessonComplete, Is.True);
                Assert.That(upgraded.autoPulseLessonComplete, Is.False);
            });
        }

        [Serializable]
        sealed class Fixture { public long sequence; public string payload; public string digest; }

        static void WriteEnvelope(string path, long sequence, string payload)
        {
            using var sha = SHA256.Create();
            byte[] source = Encoding.UTF8.GetBytes(sequence.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\n" + payload);
            var fixture = new Fixture { sequence = sequence, payload = payload, digest = Convert.ToBase64String(sha.ComputeHash(source)) };
            File.WriteAllText(path, JsonUtility.ToJson(fixture));
        }

        static void WithStore(Action<string, SaveStore> test)
        {
            string folder = Path.Combine(Path.GetTempPath(), "pulse-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try { test(folder, new SaveStore(folder)); }
            finally { Directory.Delete(folder, true); }
        }
    }
}
