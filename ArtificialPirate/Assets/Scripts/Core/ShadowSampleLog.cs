namespace Game.Core
{
    using System;
    using System.Globalization;
    using System.Text;
    using UnityEngine;
    using UnityEngine.Rendering;
    using UnityEngine.Rendering.Universal;
    using Game.Gameplay;
    using Game.Systems;

    /// <summary>
    /// Development builds only: writes to the log, every few seconds and on each change of view, what
    /// the main light's shadows depend on, so a report copied off the phone can be matched to a
    /// screenshot by its wall-clock time. Once: the render pipeline asset, its shadow distance,
    /// cascades and shadow map size. Each sample: the time of day on the phone, the view, the camera's
    /// position, pitch, yaw and field of view, the sun's angles, and the colliders within the shadow
    /// distance of the camera (islands, ships, the fort): how many, and the largest, with its size and
    /// its centre's distance from the camera. The line's text allocates, once a sample.
    /// See docs/systems/logging.md, "Shadow samples".
    /// </summary>
    public sealed class ShadowSampleLog : MonoBehaviour
    {
        private const float IntervalSeconds = 3f;
        private const int MostColliders = 64;        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        private Camera _camera;
        private CameraController _follow;
        private Light _sun;
        private ShadowReach _reach;
        private float _shadowDistance;
        private float _next;
        private CameraView _lastView;
        private readonly StringBuilder _sb = new StringBuilder(256);
        private readonly Collider[] _near = new Collider[MostColliders];

        /// <summary>Starts sampling the camera's view and the scene's sun.</summary>
        public void Configure(CameraController follow, Light sun, ShadowReach reach)
        {
            _reach = reach;
            _follow = follow;
            _camera = follow != null ? follow.GetComponent<Camera>() : null;
            _sun = sun;
            _lastView = follow != null ? follow.View : CameraView.Chase;
            LogSettings();
            _next = 0f;
        }

        private void LogSettings()
        {
            var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            string[] qualities = QualitySettings.names;
            int level = QualitySettings.GetQualityLevel();
            _sb.Clear().Append("Shadows: quality ").Append(level >= 0 && level < qualities.Length ? qualities[level] : "?");
            if (pipeline == null)
            {
                _shadowDistance = QualitySettings.shadowDistance;
                _sb.Append(" | not URP, shadow distance ").Append(F0(_shadowDistance));
            }
            else
            {
                _shadowDistance = pipeline.shadowDistance;
                _sb.Append(" | ").Append(pipeline.name).Append(" | distance ").Append(F0(_shadowDistance))
                  .Append(" m | cascades ").Append(pipeline.shadowCascadeCount)
                  .Append(" | map ").Append(pipeline.mainLightShadowmapResolution)
                  .Append(" | depth bias ").Append(F1(pipeline.shadowDepthBias))
                  .Append(" | normal bias ").Append(F1(pipeline.shadowNormalBias));
            }
            if (_sun != null)
            {
                _sb.Append(" | light bias ").Append(F2(_sun.shadowBias)).Append(" normal ").Append(F2(_sun.shadowNormalBias))
                  .Append(" near ").Append(F2(_sun.shadowNearPlane));
            }
            if (_camera != null)
            {
                _sb.Append(" | camera near ").Append(F2(_camera.nearClipPlane)).Append(" far ").Append(F0(_camera.farClipPlane));
            }
            Log.Info(LogCat.Gameplay, _sb.ToString());
        }

        private void LateUpdate()
        {
            if (_camera == null)
            {
                return;
            }
            bool viewChanged = _follow.View != _lastView;
            if (!viewChanged && Time.unscaledTime < _next)
            {
                return;
            }
            _lastView = _follow.View;
            _next = Time.unscaledTime + IntervalSeconds;
            Sample();
        }

        private void Sample()
        {
            Transform eye = _camera.transform;
            Vector3 at = eye.position;
            Vector3 angles = eye.eulerAngles;
            _sb.Clear().Append("Shadows: ").Append(DateTime.Now.ToString("HH:mm:ss", Invariant))
              .Append(" | ").Append(_follow.View)
              .Append(" | camera ").Append(F0(at.x)).Append(',').Append(F1(at.y)).Append(',').Append(F0(at.z))
              .Append(" pitch ").Append(F1(Signed(angles.x))).Append(" yaw ").Append(F0(angles.y))
              .Append(" fov ").Append(F0(_camera.fieldOfView));
            if (_sun != null)
            {
                Vector3 sun = _sun.transform.eulerAngles;
                _sb.Append(" | sun ").Append(F1(Signed(sun.x))).Append(',').Append(F1(Signed(sun.y)));
            }
            float distance = _reach != null && _reach.Distance > 0f ? _reach.Distance : _shadowDistance;
            _sb.Append(" | shadows to ").Append(F0(distance)).Append(" m");
            AppendCasters(at, distance);
            Log.Info(LogCat.Gameplay, _sb.ToString());
        }

        private void AppendCasters(Vector3 at, float distance)
        {
            int found = Physics.OverlapSphereNonAlloc(at, distance, _near, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            Collider largest = null;
            float largestSize = 0f;
            for (int i = 0; i < found; i++)
            {
                float size = _near[i].bounds.size.magnitude;
                if (size > largestSize)
                {
                    largestSize = size;
                    largest = _near[i];
                }
            }
            _sb.Append(" | colliders ").Append(found).Append(found == _near.Length ? "+" : "");
            if (largest != null)
            {
                Bounds b = largest.bounds;
                _sb.Append(", largest ").Append(largest.name).Append(' ')
                  .Append(F0(b.size.x)).Append('x').Append(F0(b.size.y)).Append('x').Append(F0(b.size.z))
                  .Append(" m, centre at ").Append(F0(Vector3.Distance(at, b.center))).Append(" m");
            }
        }

        private static float Signed(float degrees) => degrees > 180f ? degrees - 360f : degrees;

        private static string F0(float v) => v.ToString("0", Invariant);
        private static string F1(float v) => v.ToString("0.0", Invariant);
        private static string F2(float v) => v.ToString("0.00", Invariant);
    }
}
