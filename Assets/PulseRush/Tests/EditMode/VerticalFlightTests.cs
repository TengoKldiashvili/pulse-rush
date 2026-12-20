using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace PulseRush.Tests
{
    public sealed class VerticalFlightTests
    {
        [TestCase(360, 640)]
        [TestCase(540, 1200)]
        [TestCase(768, 1024)]
        public void RotatedViewKeepsTheWholeOriginalCourseAndMapsForwardToScreenUp(int width, int height)
        {
            var root = new GameObject("Vertical view projection");
            try
            {
                var camera = root.AddComponent<Camera>();
                camera.orthographic = true; camera.rect = FlightView.Viewport(new Rect(0, 0, width, height), width, height); camera.aspect = FlightView.ReferenceAspect;
                camera.orthographicSize = FlightView.ForwardHalfSpan(width, height);
                root.transform.position = new Vector3(0, 0, -12);
                root.transform.rotation = FlightView.CameraRotation;
                float span = camera.orthographicSize;
                Vector3 bottomLeft = camera.WorldToViewportPoint(new Vector3(-span, FlightView.LateralSpan*.5f));
                Vector3 topRight = camera.WorldToViewportPoint(new Vector3(span, -FlightView.LateralSpan*.5f));
                Assert.That(bottomLeft.x, Is.EqualTo(0).Within(.0001f));
                Assert.That(bottomLeft.y, Is.EqualTo(0).Within(.0001f));
                Assert.That(topRight.x, Is.EqualTo(1).Within(.0001f));
                Assert.That(topRight.y, Is.EqualTo(1).Within(.0001f));
                var origin = camera.WorldToViewportPoint(Vector3.zero);
                var ahead = camera.WorldToViewportPoint(Vector3.right);
                Assert.That(ahead.y, Is.GreaterThan(origin.y));
                Assert.That(ahead.x, Is.EqualTo(origin.x).Within(.0001f));
                var approachingGate = camera.WorldToViewportPoint(new Vector3(3, 0));
                Assert.That(approachingGate.y, Is.LessThan(camera.WorldToViewportPoint(new Vector3(4, 0)).y));
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [TestCase(360, 640)]
        [TestCase(540, 1200)]
        [TestCase(768, 1024)]
        public void FingerMotionProjectsToTheSameHorizontalPixelDisplacement(int width, int height)
        {
            var root = new GameObject("One to one horizontal drag");
            try
            {
                var camera = root.AddComponent<Camera>(); camera.orthographic = true;
                camera.rect = FlightView.Viewport(new Rect(0, 0, width, height), width, height); camera.aspect = FlightView.ReferenceAspect; camera.orthographicSize = FlightView.ForwardHalfSpan(width, height);
                root.transform.SetPositionAndRotation(new Vector3(0, 0, -12), FlightView.CameraRotation);
                var origin = camera.WorldToViewportPoint(Vector3.zero);
                foreach (float delta in new[] { -width * .2f, width * .2f })
                {
                    float viewportWidth = FlightView.Viewport(new Rect(0, 0, width, height), width, height).width * width;
                    float y = FlightView.LateralDisplacement(delta, viewportWidth);
                    var projected = camera.WorldToViewportPoint(new Vector3(0, y));
                    Assert.That((projected.x - origin.x) * viewportWidth, Is.EqualTo(delta).Within(.001f));
                    Assert.That(projected.y, Is.EqualTo(origin.y).Within(.0001f));
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [Test]
        public void MigrationRetainsRunnerAndCircuitRecordsAndRequestsTheNewControlLesson()
        {
            string folder = Path.Combine(Path.GetTempPath(), "pulse-vertical-" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new SaveStore(folder); var data = store.Load();
                data.version = 7; data.nickname = "Existing"; data.bestDistance = 1700;
                data.energyBalance = 590; data.circuitBestDistance = 160; data.circuitLessonComplete = true;
                data.autoPulseLessonComplete = data.movementLessonComplete = true;
                store.Write(data);
                var loaded = new SaveStore(folder).Load();
                Assert.That(loaded.version, Is.EqualTo(SaveStore.CurrentVersion));
                Assert.That(loaded.verticalFlightLessonComplete, Is.False);
                Assert.That(loaded.bestDistance, Is.EqualTo(1700));
                Assert.That(loaded.energyBalance, Is.EqualTo(590));
                Assert.That(loaded.circuitBestDistance, Is.EqualTo(160));
                Assert.That(loaded.circuitLessonComplete, Is.True);
            }
            finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        }

        [Test]
        public void ActiveSceneStartsOnlyTheLivingMachine()
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/PulseRush/Scenes/PulseRush.unity", UnityEditor.SceneManagement.OpenSceneMode.Additive);
            try
            {
                var roots=scene.GetRootGameObjects();Assert.That(roots.Length,Is.EqualTo(1));
                var root=roots[0];Assert.That(root.GetComponent<MachineGame>(),Is.Not.Null);
                Assert.That(root.GetComponents<MonoBehaviour>().Length,Is.EqualTo(1));
                Assert.That(root.GetComponent<GameManager>(),Is.Null);Assert.That(root.GetComponentInChildren<PlayerController>(),Is.Null);
            }
            finally { UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
