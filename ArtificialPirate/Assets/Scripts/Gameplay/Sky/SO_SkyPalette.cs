namespace Game.Gameplay.Sky
{
    using UnityEngine;

    /// <summary>
    /// The look of the world at one time of the day; <see cref="TimeOfDay"/> blends from each to the
    /// next. See docs/systems/sky.md.
    /// </summary>
    [CreateAssetMenu(menuName = "artificial-pirate/Sky Palette", fileName = "SO_SkyPalette")]
    public sealed class SO_SkyPalette : ScriptableObject
    {
        [Tooltip("When in the day the world looks exactly like this: 0 is the morning a new game starts in, 1 the next.")]
        [Range(0f, 1f)]
        [SerializeField] private float _time;

        [SerializeField] private SkyLook _look;

        /// <summary>When in the day this is the look, from 0 up to 1.</summary>
        public float Time => _time;

        /// <summary>The look at that time.</summary>
        public ref readonly SkyLook Look => ref _look;

        /// <summary>Sets the time and look (palettes made in code: tests).</summary>
        internal void Set(float time, SkyLook look)
        {
            _time = time;
            _look = look;
        }
    }
}
