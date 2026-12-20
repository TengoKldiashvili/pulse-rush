using System;
using NUnit.Framework;

namespace PulseRush.Tests
{
    public sealed class CircuitRulesTests
    {
        [Test]
        public void GeneratedCircuitsHavePlayableSolutionsAndFiniteReactionReserve()
        {
            var kinds = new int[6];
            for (int seed = 0; seed < 300; seed++)
            {
                var session = new CircuitSession(); session.Begin(seed, false);
                for (int round = 0; round < 160; round++)
                {
                    var c = session.Contract;
                    kinds[(int)c.Kind]++;
                    if (c.Kind == CircuitKind.Cut) Assert.That(c.Connections, Is.Not.EqualTo(CircuitRules.FullGraph));
                    Assert.That(c.MinimumHops, Is.InRange(1, 7));
                    Assert.That(c.Start, Is.EqualTo(c.SolutionNode(0)));
                    Assert.That(c.Goal, Is.EqualTo(c.SolutionNode(c.SolutionLength - 1)));
                    Assert.That(session.Preview.Start, Is.EqualTo(c.Goal));
                    // A delayed agent: 550ms planning, 350ms per contact. This is a design budget, not a human study.
                    float budget = .55f + .35f * c.MinimumHops;
                    Assert.That(session.Duration - budget, Is.GreaterThan(.35f), "seed " + seed + " round " + round);
                    session.Tick(.55f);
                    for (int step = 1; step < c.SolutionLength; step++)
                    {
                        session.Tick(.35f);
                        var result = session.Select(c.SolutionNode(step));
                        Assert.That(result, Is.EqualTo(step == c.SolutionLength - 1 ? CircuitEvent.Delivered : CircuitEvent.Moved));
                    }
                    Assert.That(session.Integrity, Is.EqualTo(3));
                    Assert.That(session.LastEnergy, Is.InRange(1, 3));
                    session.Tick(.4f);
                    Assert.That(session.Completed, Is.EqualTo(round + 1));
                }
            }
            foreach (int count in kinds) Assert.That(count, Is.GreaterThan(100));
        }

        [Test]
        public void RelayVisitSurvivesReturningThroughTheSameWire()
        {
            var session = new CircuitSession(); session.Begin(9, true);
            Solve(session); session.Tick(.4f);
            Solve(session); session.Tick(.4f);
            Assert.That(session.Lesson, Is.EqualTo(3));
            Assert.That(session.Select(6), Is.EqualTo(CircuitEvent.Moved));
            Assert.That(session.Select(0), Is.EqualTo(CircuitEvent.Moved));
            Assert.That(session.RelayProgress, Is.EqualTo(1));
            session.Select(6);
            Assert.That(session.Select(4), Is.EqualTo(CircuitEvent.Delivered));
        }

        [Test]
        public void FailedLinkDoesNotKillAndTimeoutRetriesTheSameImmutableCircuit()
        {
            var session = new CircuitSession(); session.Begin(3, false);
            var contract = session.Contract; var preview = session.Preview;
            Assert.That(session.Select(-1), Is.EqualTo(CircuitEvent.Rejected));
            Assert.That(session.Integrity, Is.EqualTo(3));
            Assert.That(session.Tick(100), Is.EqualTo(CircuitEvent.Overload));
            Assert.That(session.Integrity, Is.EqualTo(2));
            Assert.That(session.Tick(.9f), Is.EqualTo(CircuitEvent.BoardChanged));
            Assert.That(session.Contract, Is.SameAs(contract)); Assert.That(session.Preview, Is.SameAs(preview));
            Assert.That(session.Remaining, Is.EqualTo(session.Duration));
            session.Tick(100); session.Tick(1);
            Assert.That(session.Tick(100), Is.EqualTo(CircuitEvent.Failed));
            Assert.That(session.Dead, Is.True);
            Assert.That(session.Select(contract.Goal), Is.EqualTo(CircuitEvent.None));
            session.Revive();
            Assert.That(session.Integrity, Is.EqualTo(1));
            Assert.That(session.Contract, Is.SameAs(contract));
            Solve(session);
            Assert.That(session.LastEnergy, Is.GreaterThanOrEqualTo(2));
        }

        [Test]
        public void TutorialIsUntimedAndCannotEarnEnergyOrAdvanceLiveDifficulty()
        {
            var session = new CircuitSession(); session.Begin(19, true);
            for (int lesson = 1; lesson <= 3; lesson++)
            {
                session.Tick(1000);
                Assert.That(session.Integrity, Is.EqualTo(3));
                Assert.That(session.Remaining, Is.EqualTo(session.Duration));
                Assert.That(session.Lesson, Is.EqualTo(lesson));
                Solve(session);
                Assert.That(session.Tick(.4f), Is.EqualTo(lesson < 3 ? CircuitEvent.LessonChanged : CircuitEvent.LessonFinished));
            }
            Assert.That(session.Completed, Is.Zero); Assert.That(session.Lesson, Is.Zero);
        }

        [Test]
        public void DeadlineFloorIsChallengingWithoutDependingOnVisualSpeed()
        {
            for (int hops = 1; hops <= 7; hops++)
            {
                float early = CircuitRules.Duration(0, hops, false);
                float expert = CircuitRules.Duration(10000, hops, false);
                Assert.That(early, Is.GreaterThan(expert + 4));
                Assert.That(expert, Is.GreaterThan(.55f + .35f * hops + .35f));
                Assert.That(expert, Is.LessThan(1.4f + .7f * hops));
                Assert.That(CircuitRules.Duration(10000, hops, true), Is.GreaterThan(expert + 1));
            }
        }

        [Test]
        public void VersionSixWalletAndRunnerRecordsStaySeparateFromCircuitRecords()
        {
            string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "pulse-circuit-" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new SaveStore(folder);
                var data = store.Load(); data.version = 6; data.bestDistance = 9876; data.energyBalance = 435;
                data.nickname = "Existing"; data.energyBestScore = 71; data.autoPulseLessonComplete = true;
                store.Write(data);
                var migrated = new SaveStore(folder).Load();
                Assert.That(migrated.version, Is.EqualTo(SaveStore.CurrentVersion));
                Assert.That(migrated.circuitBestDistance, Is.Zero); Assert.That(migrated.circuitLessonComplete, Is.False);
                Assert.That(migrated.bestDistance, Is.EqualTo(9876)); Assert.That(migrated.energyBalance, Is.EqualTo(435));
                Assert.That(migrated.energyBestScore, Is.EqualTo(71));
            }
            finally { if (System.IO.Directory.Exists(folder)) System.IO.Directory.Delete(folder, true); }
        }

        static void Solve(CircuitSession session)
        {
            var c = session.Contract;
            for (int i = 1; i < c.SolutionLength; i++) session.Select(c.SolutionNode(i));
        }

        [Test]
        public void LongExplorationCannotFillTheTraceAndTrapAnUntimedLesson()
        {
            var session = new CircuitSession(); session.Begin(9, true);
            Solve(session); session.Tick(.4f); Solve(session); session.Tick(.4f);
            session.Select(6);
            for (int turn = 0; turn < 200; turn++)
            {
                Assert.That(session.Select(turn % 2 == 0 ? 0 : 6), Is.EqualTo(CircuitEvent.Moved));
            }
            Assert.That(session.Moves, Is.EqualTo(201));
            Assert.That(session.PathCount, Is.EqualTo(64));
            Assert.That(session.Select(4), Is.EqualTo(CircuitEvent.Delivered));
            Assert.That(session.LastEnergy, Is.EqualTo(2), "A trimmed trace must not create a false shortest-route bonus.");
        }

    }
}
