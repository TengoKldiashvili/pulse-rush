using NUnit.Framework;
using UnityEngine;

namespace PulseRush.Tests
{
    public sealed class InputAndScoreTests
    {
        [TestCase(568)]
        [TestCase(1920)]
        [TestCase(2658)]
        public void DragTracksScreenDisplacementImmediatelyWithoutRegrabJumps(float screenWidth)
        {
            var root = new GameObject("Input test");
            try
            {
                var player = root.AddComponent<PlayerController>();
                player.Place(-1, 0);
                Assert.That(player.BeginDrag(7, screenWidth * .4f, false), Is.True);
                Assert.That(player.BeginDrag(8, 0, false), Is.False);
                player.DragPointer(8, 0, screenWidth, -4, 4);
                player.Step(.01f, -4, 4);
                Assert.That(player.Y, Is.Zero);
                player.DragPointer(7, screenWidth * .6f, screenWidth, -4, 4);
                float previous = player.Y;
                player.Step(.01f, -4, 4);
                Assert.That(player.Y - previous, Is.EqualTo(-FlightView.LateralSpan*.2f).Within(.001f));
                for (int i = 0; i < 200; i++) player.Step(.01f, -4, 4);
                Assert.That(player.Y, Is.InRange(-4, 0));
                player.DragPointer(7, screenWidth * .2f, screenWidth, -4, 4);
                for (int i = 0; i < 200; i++) player.Step(.01f, -4, 4);
                Assert.That(player.Y, Is.GreaterThan(-.1f));
                player.EndDrag(8);
                Assert.That(player.HasDrag, Is.True);
                player.EndDrag(7);
                Assert.That(player.BeginDrag(9, 0, true), Is.False);
                Assert.That(player.BeginDrag(10, 0, false), Is.True);
                previous = player.Y;
                player.DragPointer(10, 0, screenWidth, -4, 4);
                player.Step(.01f, -4, 4);
                Assert.That(Mathf.Abs(player.Y - previous), Is.LessThan(.03f));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [TestCase(1f / 30)]
        [TestCase(1f / 60)]
        [TestCase(1f / 120)]
        public void FastMouseDragIsNotClippedOrQueuedAcrossFrames(float dt)
        {
            var root = new GameObject("Direct mouse test");
            try
            {
                var player = root.AddComponent<PlayerController>();
                player.Place(0, 0);
                player.BeginDrag(-2, 100, false);
                player.DragPointer(-2, 400, 1000, -4.75f, 4.75f);
                player.Step(dt, -4.75f, 4.75f);
                Assert.That(player.Y, Is.EqualTo(-FlightView.LateralSpan*.3f).Within(.001f));
                player.DragPointer(-2, 200, 1000, -4.75f, 4.75f);
                player.Step(dt, -4.75f, 4.75f);
                Assert.That(player.Y, Is.EqualTo(-FlightView.LateralSpan*.1f).Within(.001f));
                player.EndDrag(-2);
                for (int i = 0; i < 10; i++) player.Step(dt, -4.75f, 4.75f);
                Assert.That(player.Y, Is.EqualTo(-FlightView.LateralSpan*.1f).Within(.001f));
                player.CancelInput();
                player.BeginDrag(-2, 900, false);
                player.Step(dt, -4.75f, 4.75f);
                Assert.That(player.Y, Is.EqualTo(-FlightView.LateralSpan*.1f).Within(.001f));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void ClampedDragReversesImmediatelyWithoutADeadZone()
        {
            var root = new GameObject("Boundary test");
            try
            {
                var player = root.AddComponent<PlayerController>();
                player.Place(0, 0);
                player.BeginDrag(1, 0, false);
                for (int i = 1; i <= 8; i++) player.DragPointer(1, i * 100, 500, -4, 4);
                for (int i = 0; i < 200; i++) player.Step(.01f, -4, 4);
                Assert.That(player.Y, Is.EqualTo(-4).Within(.005f));
                player.DragPointer(1, 750, 500, -4, 4);
                for (int i = 0; i < 10; i++) player.Step(.01f, -4, 4);
                Assert.That(player.Y, Is.GreaterThan(-3.8f));
                for (int i = 7; i >= -6; i--) player.DragPointer(1, i * 100, 500, -4, 4);
                for (int i = 0; i < 200; i++) player.Step(.01f, -4, 4);
                Assert.That(player.Y, Is.EqualTo(4).Within(.005f));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void ResumeReanchorsAHeldPointerWithoutJumpingOrRequiringAnotherTouch()
        {
            var root = new GameObject("Resume anchor");
            try
            {
                var player = root.AddComponent<PlayerController>();
                player.Place(0, .3f);
                player.BeginDrag(7, 500, false);
                player.DragPointer(7, 700, 1000, -4, 4);
                Assert.That(player.Y, Is.EqualTo(.3f));
                player.ReanchorInput();
                Assert.That(player.HasDrag, Is.True);
                player.DragPointer(7, 700, 1000, -4, 4);
                player.Step(1f / 60, -4, 4);
                Assert.That(player.Y, Is.EqualTo(.3f).Within(.001f));
                player.DragPointer(7, 800, 1000, -4, 4);
                player.Step(1f / 60, -4, 4);
                Assert.That(player.Y, Is.EqualTo(.3f-FlightView.LateralSpan*.1f).Within(.001f));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void EachCrystalScoresIndependentlyAndBestPersistsBetweenRuns()
        {
            var root = new GameObject("Score test");
            try
            {
                var score = root.AddComponent<ScoreManager>();
                score.Setup(4);
                score.ResetRun();
                score.CollectEnergy(false); score.CollectEnergy(false); score.CollectEnergy(false);
                Assert.That(score.Score, Is.EqualTo(3), "The third crystal must not trigger a chain bonus.");
                Assert.That(score.Best, Is.EqualTo(4));
                Assert.That(score.NewBest, Is.False);
                score.CollectEnergy(true);
                Assert.That(score.Score, Is.EqualTo(5));
                Assert.That(score.Best, Is.EqualTo(5));
                Assert.That(score.NewBest, Is.True);
                score.ResetRun();
                Assert.That(score.Best, Is.EqualTo(5));
                Assert.That(score.NewBest, Is.False);
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
