using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace PulseRush.Tests
{
    public sealed class MasteryRulesTests
    {
        [Test]
        public void InsetTriangleClearsAVisibleSlopingCornerThatItsBoundingBoxWouldHit()
        {
            float slope = -.75f;
            // A wall above a descending line touches the empty upper-right box corner.
            float intercept = .36f;
            Assert.That(intercept + slope * PlayerBody.HalfLength, Is.LessThan(PlayerBody.HalfBreadth));
            float separation = PlayerBody.StripSeparation(-.4f, intercept - slope * .4f, 2,
                .4f, intercept + slope * .4f, 2, 0, 0);
            Assert.That(separation, Is.GreaterThan(0));
            Assert.That(PlayerBody.StripSeparation(-.4f, .01f, 2, .4f, .01f, 2, 0, 0), Is.LessThan(0));
            Assert.That(PlayerBody.HalfLength, Is.LessThan(PlayerBody.VisualHalfLength));
            Assert.That(PlayerBody.HalfBreadth, Is.LessThan(PlayerBody.VisualHalfBreadth));
        }

        [TestCase(360, 640)] [TestCase(540, 1200)] [TestCase(768, 1024)]
        public void ViewportKeepsIdenticalLookAheadInsideTheSafeArea(int width, int height)
        {
            var safe = new Rect(0, 24, width, height - 50);
            var viewport = FlightView.Viewport(safe, width, height);
            Assert.That(viewport.width * width / (viewport.height * height), Is.EqualTo(FlightView.ReferenceAspect).Within(.0001f));
            Assert.That(viewport.yMin * height, Is.GreaterThanOrEqualTo(safe.yMin - .001f));
            Assert.That(viewport.yMax * height, Is.LessThanOrEqualTo(safe.yMax + .001f));
            Assert.That(FlightView.ForwardHalfSpan(width, height) * 1.4f / 4.0f, Is.InRange(3.0f,3.1f));
        }

        [Test]
        public void ContactsAreOptionalOnceOnlyAndLinkedOnlyAfterBothWindows()
        {
            var root = new GameObject("Contacts test"); var definition = ScriptableObject.CreateInstance<PatternDefinition>();
            try
            {
                definition.kind = BarrierKind.DoubleLock;
                var plan = new PatternPlan(definition, 1, 0, 0, 0, Vector3.zero, 0, 0, 20, 4, 1.65f);
                var windows = new ContactWindows(root.transform); windows.Configure(plan);
                var stats = new RunMastery(); int energy = 0;
                Action<SignalContact> receive = c => { stats.Add(c); energy += c.Energy; };
                float first = windows.Offset(0), second = windows.Offset(1);
                windows.Step(0, 0, new Vector2(first - .1f, 1.65f), new Vector2(first + .1f, 1.65f), 1, .1f, 1, receive);
                windows.Step(0, 0, new Vector2(first - .1f, 1.65f), new Vector2(first + .1f, 1.65f), 1, .1f, 1, receive);
                windows.Step(0, 0, new Vector2(second - .1f, -1.65f), new Vector2(second + .1f, -1.65f), 2, .1f, 1, receive);
                Assert.That(stats.Contacts, Is.EqualTo(2)); Assert.That(stats.Clean, Is.EqualTo(2));
                Assert.That(stats.Linked, Is.EqualTo(1)); Assert.That(energy, Is.EqualTo(7));
                windows.Configure(plan); stats.Reset();
                windows.Step(0, 0, new Vector2(first - .1f, 0), new Vector2(first + .1f, 0), 1, .1f, 1, receive);
                windows.Step(0, 0, new Vector2(second - .1f, -1.65f), new Vector2(second + .1f, -1.65f), 2, .1f, .4f, receive);
                Assert.That(stats.Contacts, Is.EqualTo(1)); Assert.That(stats.Clean, Is.Zero, "A miss is recorded without a reward, and contact after impact is suppressed.");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); UnityEngine.Object.DestroyImmediate(definition); }
        }

        [Test]
        public void SectorUnlockAndFirstClearArePermanentAndNeverDoubleChargedOrPaid()
        {
            var profile = new SaveData { energyBalance = 139, unlockedSectors = 1 };
            Assert.That(Sectors.TryUnlock(profile, Sector.Flux), Is.True);
            Assert.That(Sectors.TryUnlock(profile, Sector.Flux), Is.False); Assert.That(profile.energyBalance, Is.EqualTo(39));
            Assert.That(Sectors.TryUnlock(profile, Sector.Relay), Is.False);
            Assert.That(Sectors.Complete(profile, Sector.Flux, 3, 8, 39), Is.Zero);
            Assert.That(Sectors.Complete(profile, Sector.Flux, 8, 8, 39), Is.EqualTo(20));
            Assert.That(profile.fluxStars, Is.EqualTo(3));
            Assert.That(Sectors.Complete(profile, Sector.Flux, 4, 8, 42), Is.Zero);
            Assert.That(profile.fluxBestClean, Is.EqualTo(8)); Assert.That(profile.fluxStars, Is.EqualTo(3));
            Assert.That(profile.energyBalance, Is.EqualTo(59));
        }

        [Test]
        public void OlderProfileKeepsItsEnergyAndHistoryAndStartsFairRecordsSeparately()
        {
            string folder = Path.Combine(Path.GetTempPath(), "pulse-mastery-" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new SaveStore(folder);
                var data = store.Load(); data.version = 8; data.energyBalance = 307; data.bestDistance = 1800;
                data.nickname = "Existing"; data.verticalFlightLessonComplete = true; data.sound = false;
                data.sensitivity = 0; data.music = false; data.unlockedSectors = 0;
                store.Write(data); var loaded = new SaveStore(folder).Load();
                Assert.That(loaded.energyBalance, Is.EqualTo(307)); Assert.That(loaded.bestDistance, Is.EqualTo(1800));
                Assert.That(loaded.pureBestDistance, Is.Zero); Assert.That(loaded.sound, Is.False);
                Assert.That(loaded.music, Is.False); Assert.That(loaded.sensitivity, Is.EqualTo(1));
                Assert.That(loaded.unlockedSectors, Is.EqualTo(9)); Assert.That(loaded.verticalFlightLessonComplete, Is.True);
            }
            finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        }

        [TestCase(Sector.Relay)] [TestCase(Sector.Flux)]
        public void EveryFixedSectorOffersEnoughContactsForThreeStarsBeforeItsFinish(Sector sector)
        {
            var all = PatternCatalog.CreateDefaults();
            try
            {
                var library = Array.FindAll(all, d => Sectors.Allows(sector, d.kind));
                var planner = new PatternPlanner(library, Sectors.Seed(sector), 0, true);
                float speed = Sectors.SpeedLimit(sector), origin = 7.2f;
                int contacts = 0; var kinds = new System.Collections.Generic.HashSet<BarrierKind>();
                for (int i = 0; i < 30; i++)
                {
                    var plan = planner.Next(origin, origin / speed, speed, 10.5f, .32f, 2, origin * 10);
                    int count = plan.Kind == BarrierKind.DoubleLock || plan.Kind == BarrierKind.SlantedFins ? 2 : 1;
                    for (int c = 0; c < count; c++)
                        if ((origin + plan.Length * (count == 1 ? .52f : c == 0 ? .34f : .62f)) * 10 < Sectors.Target(sector)) contacts++;
                    kinds.Add(plan.Kind); origin += plan.Length;
                    if (origin * 10 > Sectors.Target(sector)) break;
                }
                Assert.That(contacts, Is.GreaterThanOrEqualTo(6)); Assert.That(kinds.Count, Is.GreaterThanOrEqualTo(3));
            }
            finally { foreach (var d in all) UnityEngine.Object.DestroyImmediate(d); }
        }

        [Test]
        public void ExpertContoursKeepAReachableRouteAtTheCappedSpeed()
        {
            var all = PatternCatalog.CreateDefaults(); var root = new GameObject("Expert routes");
            try
            {
                var chain = root.AddComponent<ObstacleController>(); chain.Prepare();
                foreach (var d in all)
                    for (int seed = 0; seed < 8; seed++)
                    {
                        var plan = new PatternPlanner(new[] { d }, seed, 0).Next(2, 120, 4.9f, 10.5f, .32f, 2, 6000);
                        chain.Spawn(plan, 0, 120, 0, 4.9f);
                        float seconds = 120, offset = -2, y = 0;
                        while (offset <= plan.Length + .3f)
                        {
                            float previous = y;
                            float target = offset < 4.9f * .32f ? 0 : plan.SafeY(offset + 4.9f * .12f, seconds + .12f);
                            y = Mathf.MoveTowards(y, target, 10.5f * .70f / 120);
                            seconds += 1f / 120; offset += 4.9f / 120;
                            Assert.That(chain.Step(4.9f / 120, seconds, new Vector2(0, previous), new Vector2(0, y),
                                false, false, Vector2.zero, Vector2.zero, _ => { }, out _), Is.False,
                                d.kind + " expert route, seed " + seed + " offset " + offset);
                        }
                    }
            }
            finally { UnityEngine.Object.DestroyImmediate(root); foreach (var d in all) UnityEngine.Object.DestroyImmediate(d); }
        }
    }
}
