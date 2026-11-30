namespace Game.Tests.EditMode
{
    using NUnit.Framework;
    using UnityEngine;
    using UnityEngine.Rendering;
    using UnityEngine.Rendering.Universal;
    using Game.Core;

    /// <summary>
    /// <see cref="ShadowReach"/>: the shadow distance set to the camera's distance from the ship's stern
    /// plus the reach, the same reach around the stern from any camera, and the render pipeline
    /// asset's own value put back when it goes.
    /// </summary>
    public sealed class ShadowReachTests
    {
        private const float HalfLength = 40f;
        private const float Reach = 200f;

        private UniversalRenderPipelineAsset _pipeline;
        private float _assetDistance;
        private GameObject _ship;
        private GameObject _eye;
        private ShadowReach _shadows;

        [SetUp]
        public void SetUp()
        {
            _pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            Assert.IsNotNull(_pipeline, "the project renders with URP");
            _assetDistance = _pipeline.shadowDistance;
            _ship = new GameObject("Ship");
            _ship.transform.SetPositionAndRotation(new Vector3(100f, 0f, 50f), Quaternion.Euler(0f, 90f, 0f));
            _eye = new GameObject("Camera");
            Camera view = _eye.AddComponent<Camera>();
            _shadows = _eye.AddComponent<ShadowReach>();
            _shadows.Configure(view, _ship.transform, HalfLength, Reach);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_eye);
            Object.DestroyImmediate(_ship);
            _pipeline.shadowDistance = _assetDistance;
        }

        [Test]
        public void Distance_IsTheCamerasDistanceFromTheStern_PlusTheReach()
        {
            Assert.That(Vector3.Distance(new Vector3(60f, 0f, 50f), _shadows.Stern), Is.LessThan(1e-3f), "half the length astern of the root");

            foreach (Vector3 at in new[] { new Vector3(60f, 12f, 50f), new Vector3(20f, 45f, 50f), new Vector3(-40f, 120f, 90f) })
            {
                _eye.transform.position = at;
                _shadows.Apply();
                float expected = Vector3.Distance(at, _shadows.Stern) + Reach;
                Assert.AreEqual(expected, _shadows.Distance, 1e-3f);
                Assert.AreEqual(expected, _pipeline.shadowDistance, 1e-3f, "set on the render pipeline asset");
            }
        }

        [Test]
        public void TheAssetsOwnDistance_PutBack_WhenItGoes()
        {
            _eye.transform.position = new Vector3(-40f, 120f, 90f);
            _shadows.Apply();
            Assert.AreNotEqual(_assetDistance, _pipeline.shadowDistance);

            _shadows.Release(); // what OnDestroy does, which edit mode does not call

            Assert.AreEqual(_assetDistance, _pipeline.shadowDistance);
            _shadows.Apply();
            Assert.AreEqual(_assetDistance, _pipeline.shadowDistance, "set no more once released");
        }
    }
}
