namespace Game.Gameplay.Sky
{
    using UnityEngine;
    using Game.Gameplay.Water;

    /// <summary>
    /// How the world is lit and coloured at one moment: the light, the ambient, the sky and the
    /// water's colours. A palette holds one, and <see cref="Blend"/> makes the ones in between.
    /// See docs/systems/sky.md.
    /// </summary>
    [System.Serializable]
    public struct SkyLook
    {
        [Header("Light")]
        [Tooltip("The light is the moon's. Between a sun and a moon the light fades out, changes place while it is dark, and fades in.")]
        public bool moon;

        [Tooltip("The light's height over the horizon (degrees); no lower than about 15, where shadows grow long and coarse.")]
        public float lightHeightDeg;

        [Tooltip("Where the light shines toward, clockwise from +Z (degrees); not wrapped, so it blends the way it is meant to turn.")]
        public float lightTowardDeg;

        public Color lightColour;
        public float lightIntensity;

        [Header("Ambient")]
        public Color ambientSky;
        public Color ambientEquator;
        public Color ambientGround;

        [Tooltip("How strongly shiny things reflect the sky's cube, which is made once, by day.")]
        [Range(0f, 1f)] public float reflections;

        [Header("Sky")]
        public Color zenith;
        public Color middle;

        [Tooltip("At the horizon, and what far things fade into.")]
        public Color horizon;

        [Tooltip("Added round the sun or moon; black for none.")]
        public Color glow;

        [Tooltip("The sun's or moon's disc.")]
        public Color body;

        public Color cloudLit;
        public Color cloudShade;
        [Range(0f, 1f)] public float stars;

        [Header("Water")]
        public WaterColours water;

        /// <summary>
        /// How high the sun or moon is drawn (degrees): the light's height, but it sets and rises where the
        /// light only fades, so no shadow is cast from the horizon. Worked out by <see cref="Blend"/>.
        /// </summary>
        [System.NonSerialized] public float bodyHeightDeg;

        // Under the horizon by more than the disc's radius, where one body gives way to the other.
        private const float SetHeightDeg = -4f;

        // The glow holds until this close to the change, as a share of the way from it, then goes.
        private const float GlowFadeShare = 0.35f;

        /// <summary>
        /// The look <paramref name="t"/> of the way from <paramref name="from"/> to <paramref name="to"/>,
        /// colours mixed in linear light. Between a sun and a moon the light keeps the place and colour of
        /// the nearer one, at nothing halfway.
        /// </summary>
        public static SkyLook Blend(in SkyLook from, in SkyLook to, float t)
        {
            SkyLook look = t < 0.5f ? from : to;
            if (from.moon == to.moon)
            {
                look.lightHeightDeg = Mathf.Lerp(from.lightHeightDeg, to.lightHeightDeg, t);
                look.lightTowardDeg = Mathf.Lerp(from.lightTowardDeg, to.lightTowardDeg, t);
                look.lightColour = Mix(from.lightColour, to.lightColour, t);
                look.lightIntensity = Mathf.Lerp(from.lightIntensity, to.lightIntensity, t);
                look.bodyHeightDeg = look.lightHeightDeg;
                look.glow = Mix(from.glow, to.glow, t);
                look.body = Mix(from.body, to.body, t);
            }
            else
            {
                float fromChange = Mathf.Abs(1f - 2f * t);
                look.lightIntensity *= fromChange;
                look.bodyHeightDeg = Mathf.Lerp(SetHeightDeg, look.lightHeightDeg, fromChange);
                look.glow = Mix(Color.black, look.glow, Mathf.Clamp01(fromChange / GlowFadeShare));
            }
            look.ambientSky = Mix(from.ambientSky, to.ambientSky, t);
            look.ambientEquator = Mix(from.ambientEquator, to.ambientEquator, t);
            look.ambientGround = Mix(from.ambientGround, to.ambientGround, t);
            look.reflections = Mathf.Lerp(from.reflections, to.reflections, t);
            look.zenith = Mix(from.zenith, to.zenith, t);
            look.middle = Mix(from.middle, to.middle, t);
            look.horizon = Mix(from.horizon, to.horizon, t);
            look.cloudLit = Mix(from.cloudLit, to.cloudLit, t);
            look.cloudShade = Mix(from.cloudShade, to.cloudShade, t);
            look.stars = Mathf.Lerp(from.stars, to.stars, t);
            look.water = new WaterColours
            {
                shallow = Mix(from.water.shallow, to.water.shallow, t),
                deep = Mix(from.water.deep, to.water.deep, t),
                foam = Mix(from.water.foam, to.water.foam, t),
            };
            return look;
        }

        /// <summary>
        /// The colour for things drawn unlit (smoke, splashes): what the ambient and half the light give a
        /// white surface, against a clear midday's, and no brighter than white.
        /// </summary>
        public Color UnlitTint()
        {
            Color light = (ambientEquator.linear + lightColour.linear * (lightIntensity * LightShare)) / MiddayLight;
            return new Color(Mathf.Clamp01(light.r), Mathf.Clamp01(light.g), Mathf.Clamp01(light.b)).gamma;
        }

        private const float LightShare = 0.5f;
        private const float MiddayLight = 0.72f; // what the sum comes to at midday, linear

        private static Color Mix(Color from, Color to, float t) => Color.Lerp(from.linear, to.linear, t).gamma;
    }
}
