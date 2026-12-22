namespace Game.Gameplay.Sky
{
    using UnityEngine;
    using Game.Gameplay.Water;

    /// <summary>
    /// How the world is lit and coloured at one moment: the light, the ambient, the fog and the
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

        [Header("Fog")]
        public Color fog;

        [Header("Water")]
        public WaterColours water;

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
            }
            else
            {
                look.lightIntensity *= Mathf.Abs(1f - 2f * t);
            }
            look.ambientSky = Mix(from.ambientSky, to.ambientSky, t);
            look.ambientEquator = Mix(from.ambientEquator, to.ambientEquator, t);
            look.ambientGround = Mix(from.ambientGround, to.ambientGround, t);
            look.reflections = Mathf.Lerp(from.reflections, to.reflections, t);
            look.fog = Mix(from.fog, to.fog, t);
            look.water = new WaterColours
            {
                shallow = Mix(from.water.shallow, to.water.shallow, t),
                deep = Mix(from.water.deep, to.water.deep, t),
                sky = Mix(from.water.sky, to.water.sky, t),
                foam = Mix(from.water.foam, to.water.foam, t),
            };
            return look;
        }

        private static Color Mix(Color from, Color to, float t) => Color.Lerp(from.linear, to.linear, t).gamma;
    }
}
