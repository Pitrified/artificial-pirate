namespace Game.Core
{
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.Rendering;
    using UnityEngine.Rendering.Universal;
    using Game.Gameplay;

    /// <summary>
    /// Keeps shadows drawn within a fixed reach of the followed ship's stern, whatever the view.
    /// URP measures its shadow distance from the camera, so before each frame renders it is set to the
    /// camera's distance from the stern plus the reach: all within the reach of the stern that is in
    /// view casts, and a change of view no longer makes shadows appear or vanish. The render pipeline
    /// asset's own value is put back when this goes, so the Editor never saves the changed asset.
    /// See docs/systems/camera-controller.md, "Shadows".
    /// </summary>
    public sealed class ShadowReach : MonoBehaviour
    {
        private Camera _camera;
        private Transform _ship;
        private float _halfLength;
        private float _reach;
        private UniversalRenderPipelineAsset _pipeline;
        private float _assetDistance;

        /// <summary>The shadow distance set for the last frame, in metres.</summary>
        public float Distance { get; private set; }

        /// <summary>Starts keeping the shadows within <paramref name="reach"/> metres of the ship's stern.</summary>
        public void Configure(Camera view, Transform ship, float halfLength, float reach)
        {
            _camera = view;
            _ship = ship;
            _halfLength = halfLength;
            _reach = reach;
            _pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (_pipeline != null)
            {
                _assetDistance = _pipeline.shadowDistance;
                RenderPipelineManager.beginContextRendering += BeforeRender;
            }
        }

        /// <summary>The point the reach is measured from: the ship's root less its half length along its heading.</summary>
        public Vector3 Stern => _ship.position - _ship.forward * _halfLength;

        private void BeforeRender(ScriptableRenderContext context, List<Camera> cameras) => Apply();

        /// <summary>Sets the shadow distance for where the camera and the ship are now.</summary>
        internal void Apply()
        {
            if (_camera == null || _ship == null || _pipeline == null)
            {
                return;
            }
            Distance = Vector3.Distance(_camera.transform.position, Stern) + _reach;
            _pipeline.shadowDistance = Distance;
        }

        private void OnDestroy() => Release();

        /// <summary>Stops setting the shadow distance and puts the asset's own back.</summary>
        internal void Release()
        {
            if (_pipeline != null)
            {
                RenderPipelineManager.beginContextRendering -= BeforeRender;
                _pipeline.shadowDistance = _assetDistance;
                _pipeline = null;
            }
        }
    }
}
