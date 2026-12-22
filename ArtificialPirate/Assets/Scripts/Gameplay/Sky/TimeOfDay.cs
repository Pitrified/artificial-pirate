namespace Game.Gameplay.Sky
{
    using UnityEngine;
    using UnityEngine.Rendering;
    using Game.Gameplay.Water;
    using Game.Systems;

    /// <summary>
    /// The time of day: goes round the palettes and sets the scene's light, ambient, fog, sky
    /// and the water's colours to the blend of the two it is between, and drifts the clouds with the wind. It moves only while
    /// <see cref="Running"/>, which the Game scene ties to the game being played; a setting, a
    /// capture or a test can pin it. In the Editor it shows one fixed time.
    /// See docs/systems/sky.md.
    /// </summary>
    [ExecuteAlways]
    public sealed class TimeOfDay : MonoBehaviour
    {
        private static readonly int Zenith = Shader.PropertyToID("_SkyZenith");
        private static readonly int Middle = Shader.PropertyToID("_SkyMiddle");
        private static readonly int Horizon = Shader.PropertyToID("_SkyHorizon");
        private static readonly int Glow = Shader.PropertyToID("_SkyGlow");
        private static readonly int Body = Shader.PropertyToID("_SkyBody");
        private static readonly int BodyColour = Shader.PropertyToID("_SkyBodyColour");
        private static readonly int CloudLit = Shader.PropertyToID("_SkyCloudLit");
        private static readonly int CloudShade = Shader.PropertyToID("_SkyCloudShade");
        private static readonly int CloudDrift = Shader.PropertyToID("_SkyCloudDrift");

        [Tooltip("The palettes, in order of their time.")]
        [SerializeField] private SO_SkyPalette[] _palettes = System.Array.Empty<SO_SkyPalette>();

        [Tooltip("How long a whole day lasts (s).")]
        [SerializeField] private float _dayLength = 720f;

        [Tooltip("The time shown while the game is not running, in the Editor.")]
        [Range(0f, 1f)]
        [SerializeField] private float _editorTime = 0.25f;

        [Tooltip("The light turns in steps of this (degrees), so shadow edges stand still between them; 0 turns it smoothly.")]
        [SerializeField] private float _lightStepDeg = 0.25f;

        [Tooltip("The scene's one directional light: the sun, and the moon by night.")]
        [SerializeField] private Light _light;

        [Tooltip("How fast the clouds drift with the wind, in repeats of their texture a second.")]
        [SerializeField] private float _cloudSpeed = 0.002f;

        private Vector2 _wind;
        private Vector2 _drift;
        private bool _pinned;
        private float _pinnedTime;

        /// <summary>Whether the day goes on; set false while the game is not being played.</summary>
        public bool Running { get; set; }

        /// <summary>The day's own time, which a pin does not move.</summary>
        public float Clock { get; private set; }

        /// <summary>The light on what is drawn without lighting of its own, against midday's: the particles.</summary>
        public Color UnlitTint { get; private set; } = Color.white;

        /// <summary>The time shown, from 0 (the morning) up to 1: the clock's, unless it is pinned.</summary>
        public float Now => _pinned ? _pinnedTime : Application.isPlaying ? Clock : _editorTime;

        /// <summary>Shows <paramref name="time"/> and holds it, until <see cref="Release"/>.</summary>
        public void Pin(float time)
        {
            _pinned = true;
            _pinnedTime = Mathf.Repeat(time, 1f);
            Apply();
        }

        /// <summary>Sets the day's own time (a continued game's).</summary>
        public void SetClock(float time)
        {
            Clock = Mathf.Repeat(time, 1f);
            Apply();
        }

        /// <summary>Goes back to the clock, where it was when the time was pinned.</summary>
        public void Release()
        {
            _pinned = false;
            Apply();
        }

        /// <summary>Drifts the clouds with a wind from <paramref name="fromDeg"/> (degrees clockwise from +Z).</summary>
        public void UseWind(float fromDeg)
        {
            float rad = fromDeg * Mathf.Deg2Rad;
            _wind = new Vector2(Mathf.Sin(rad), Mathf.Cos(rad)); // the texture is read upwind of where it shows
        }

        /// <summary>
        /// The time of a step round the day in halves: an even step is a palette's own time, an odd
        /// one is halfway from it to the next.
        /// </summary>
        public float TimeAtStep(int halfSteps)
        {
            int index = halfSteps / 2 % _palettes.Length;
            float start = _palettes[index].Time;
            return halfSteps % 2 == 0 ? start : Mathf.Repeat(start + Span(index) / 2f, 1f);
        }

        /// <summary>The look at <paramref name="time"/>: eased, so each palette holds a while and changes in between.</summary>
        internal SkyLook LookAt(float time)
        {
            int from = _palettes.Length - 1; // before the first palette's time it is still the last one's
            for (int i = 0; i < _palettes.Length && _palettes[i].Time <= time; i++)
            {
                from = i;
            }
            float t = Mathf.Repeat(time - _palettes[from].Time, 1f) / Span(from);
            return SkyLook.Blend(_palettes[from].Look, _palettes[(from + 1) % _palettes.Length].Look, Mathf.SmoothStep(0f, 1f, t));
        }

        /// <summary>Moves the clock and the clouds on by <paramref name="seconds"/> while running; a pin holds only the clock.</summary>
        internal void Advance(float seconds)
        {
            if (!Running)
            {
                return;
            }
            _drift += _wind * (_cloudSpeed * seconds);
            if (!_pinned)
            {
                Clock = Mathf.Repeat(Clock + seconds / _dayLength, 1f);
            }
        }

        /// <summary>Uses these palettes, day and light (a day made in code: tests).</summary>
        internal void Configure(SO_SkyPalette[] palettes, float dayLength, Light sun)
        {
            _palettes = palettes;
            _dayLength = dayLength;
            _light = sun;
        }

        /// <summary>From a palette to the next, as a share of the day; the whole day when there is only one.</summary>
        private float Span(int index)
        {
            float span = Mathf.Repeat(_palettes[(index + 1) % _palettes.Length].Time - _palettes[index].Time, 1f);
            return span > 0f ? span : 1f;
        }

        private float Stepped(float degrees) => _lightStepDeg > 0f ? Mathf.Round(degrees / _lightStepDeg) * _lightStepDeg : degrees;

        private void OnEnable()
        {
            if (_palettes.Length == 0 || _light == null)
            {
                if (Application.isPlaying)
                {
                    Log.Warn(LogCat.Gameplay, "TimeOfDay: no palettes or no light assigned");
                }
                return;
            }
            Apply();
        }

        private void Update()
        {
            if (Application.isPlaying)
            {
                Advance(Time.deltaTime);
            }
            Apply();
        }

        private void Apply()
        {
            if (_palettes.Length == 0 || _light == null)
            {
                return;
            }
            SkyLook look = LookAt(Now);
            _light.transform.rotation = Quaternion.Euler(Stepped(look.lightHeightDeg), Stepped(look.lightTowardDeg), 0f);
            _light.color = look.lightColour;
            _light.intensity = look.lightIntensity;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = look.ambientSky;
            RenderSettings.ambientEquatorColor = look.ambientEquator;
            RenderSettings.ambientGroundColor = look.ambientGround;
            RenderSettings.reflectionIntensity = look.reflections;
            RenderSettings.fogColor = look.horizon; // what is drawn with URP's own shaders: one colour all round
            // Linear: unlike a material's colours, a global is handed to the shader as it is.
            Shader.SetGlobalColor(Zenith, look.zenith.linear);
            Shader.SetGlobalColor(Middle, look.middle.linear);
            Shader.SetGlobalColor(Horizon, look.horizon.linear);
            Shader.SetGlobalColor(Glow, look.glow.linear);
            Shader.SetGlobalVector(Body, Quaternion.Euler(look.bodyHeightDeg, look.lightTowardDeg, 0f) * Vector3.back);
            Shader.SetGlobalColor(BodyColour, look.body.linear);
            Shader.SetGlobalColor(CloudLit, look.cloudLit.linear);
            Shader.SetGlobalColor(CloudShade, look.cloudShade.linear);
            Shader.SetGlobalVector(CloudDrift, new Vector4(_drift.x, _drift.y, look.stars, 0f));
            UnlitTint = look.UnlitTint();
            WaterSurface.UseColours(look.water);
        }
    }
}
