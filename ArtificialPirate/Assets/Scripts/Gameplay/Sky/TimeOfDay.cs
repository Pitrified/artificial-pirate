namespace Game.Gameplay.Sky
{
    using UnityEngine;
    using UnityEngine.Rendering;
    using Game.Gameplay.Water;
    using Game.Systems;

    /// <summary>
    /// The time of day: goes round the palettes and sets the scene's light, ambient, fog and the
    /// water's colours to the blend of the two it is between. It moves only while
    /// <see cref="Running"/>, which the Game scene ties to the game being played; a setting, a
    /// capture or a test can pin it. In the Editor it shows one fixed time.
    /// See docs/systems/sky.md.
    /// </summary>
    [ExecuteAlways]
    public sealed class TimeOfDay : MonoBehaviour
    {
        [Tooltip("The palettes, in order of their time.")]
        [SerializeField] private SO_SkyPalette[] _palettes = System.Array.Empty<SO_SkyPalette>();

        [Tooltip("How long a whole day lasts (s).")]
        [SerializeField] private float _dayLength = 720f;

        [Tooltip("The time shown while the game is not running, in the Editor.")]
        [Range(0f, 1f)]
        [SerializeField] private float _editorTime = 0.25f;

        [Tooltip("The scene's one directional light: the sun, and the moon by night.")]
        [SerializeField] private Light _light;

        private bool _pinned;
        private float _pinnedTime;

        /// <summary>Whether the day goes on; set false while the game is not being played.</summary>
        public bool Running { get; set; }

        /// <summary>The day's own time, which a pin does not move.</summary>
        internal float Clock { get; private set; }

        /// <summary>The time shown, from 0 (the morning) up to 1: the clock's, unless it is pinned.</summary>
        public float Now => _pinned ? _pinnedTime : Application.isPlaying ? Clock : _editorTime;

        /// <summary>Shows <paramref name="time"/> and holds it, until <see cref="Release"/>.</summary>
        public void Pin(float time)
        {
            _pinned = true;
            _pinnedTime = Mathf.Repeat(time, 1f);
            Apply();
        }

        /// <summary>Goes back to the clock, where it was when the time was pinned.</summary>
        public void Release()
        {
            _pinned = false;
            Apply();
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

        /// <summary>Moves the clock on by <paramref name="seconds"/> while running.</summary>
        internal void Advance(float seconds)
        {
            if (Running && !_pinned)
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
            _light.transform.rotation = Quaternion.Euler(look.lightHeightDeg, look.lightTowardDeg, 0f);
            _light.color = look.lightColour;
            _light.intensity = look.lightIntensity;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = look.ambientSky;
            RenderSettings.ambientEquatorColor = look.ambientEquator;
            RenderSettings.ambientGroundColor = look.ambientGround;
            RenderSettings.reflectionIntensity = look.reflections;
            RenderSettings.fogColor = look.fog;
            WaterSurface.UseColours(look.water);
        }
    }
}
