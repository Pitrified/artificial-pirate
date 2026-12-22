namespace Game.Tests.EditMode
{
    using System.Collections.Generic;
    using NUnit.Framework;
    using UnityEngine;
    using UnityEngine.Rendering;
    using Game.Gameplay.Sky;

    /// <summary>
    /// <see cref="TimeOfDay"/> over four palettes made in code: each palette's own time shows it, halfway
    /// shows the mix, the day closes, the light changes place only while dark, and the clock runs only
    /// while running and not pinned. The scene's ambient and fog are put back after each test.
    /// </summary>
    public sealed class TimeOfDayTests
    {
        private const float DayLength = 100f;
        private const float Tolerance = 1e-3f;
        private const int Steps = 2000;

        private readonly List<Object> _made = new List<Object>();
        private SO_SkyPalette[] _palettes;
        private TimeOfDay _day;
        private Light _light;
        private AmbientMode _ambientMode;
        private Color _ambientSky;
        private Color _ambientEquator;
        private Color _ambientGround;
        private Color _fog;
        private float _reflections;

        [SetUp]
        public void SetUp()
        {
            _ambientMode = RenderSettings.ambientMode;
            _ambientSky = RenderSettings.ambientSkyColor;
            _ambientEquator = RenderSettings.ambientEquatorColor;
            _ambientGround = RenderSettings.ambientGroundColor;
            _fog = RenderSettings.fogColor;
            _reflections = RenderSettings.reflectionIntensity;
            _palettes = new[]
            {
                Palette(0f, false, 20f, -100f, 1f, Color.red),
                Palette(0.25f, false, 50f, -30f, 0.8f, Color.white),
                Palette(0.5f, false, 15f, 70f, 1.2f, Color.yellow),
                Palette(0.75f, true, 40f, -20f, 0.4f, Color.blue),
            };
            var host = new GameObject("TimeOfDay");
            var sun = new GameObject("Sun");
            _made.Add(host);
            _made.Add(sun);
            _light = sun.AddComponent<Light>();
            _day = host.AddComponent<TimeOfDay>();
            _day.Configure(_palettes, DayLength, _light);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object made in _made)
            {
                Object.DestroyImmediate(made);
            }
            _made.Clear();
            RenderSettings.ambientMode = _ambientMode;
            RenderSettings.ambientSkyColor = _ambientSky;
            RenderSettings.ambientEquatorColor = _ambientEquator;
            RenderSettings.ambientGroundColor = _ambientGround;
            RenderSettings.fogColor = _fog;
            RenderSettings.reflectionIntensity = _reflections;
        }

        private SO_SkyPalette Palette(float time, bool moon, float height, float toward, float intensity, Color horizon)
        {
            var palette = ScriptableObject.CreateInstance<SO_SkyPalette>();
            palette.Set(time, new SkyLook
            {
                moon = moon, lightHeightDeg = height, lightTowardDeg = toward, lightIntensity = intensity,
                lightColour = Color.white, horizon = horizon, glow = Color.white,
            });
            _made.Add(palette);
            return palette;
        }

        [Test]
        public void APalettesOwnTime_ShowsIt()
        {
            foreach (SO_SkyPalette palette in _palettes)
            {
                _day.Pin(palette.Time);
                Assert.AreEqual(palette.Look.lightIntensity, _light.intensity, Tolerance);
                Assert.AreEqual(palette.Look.lightHeightDeg, _light.transform.eulerAngles.x, 0.01f);
                AssertColour(palette.Look.horizon, RenderSettings.fogColor);
                Assert.AreEqual(AmbientMode.Trilight, RenderSettings.ambientMode);
            }
        }

        [Test]
        public void Halfway_IsTheMixInLinearLight()
        {
            SkyLook look = _day.LookAt(_day.TimeAtStep(1));
            Assert.AreEqual(0.125f, _day.TimeAtStep(1), Tolerance);
            Assert.AreEqual(35f, look.lightHeightDeg, 0.01f);
            Assert.AreEqual(-65f, look.lightTowardDeg, 0.01f);
            Assert.AreEqual(0.9f, look.lightIntensity, Tolerance);
            AssertColour(new Color(1f, 0.5f, 0.5f, 1f).gamma, look.horizon);
        }

        [Test]
        public void TheDayCloses_FromTheLastPaletteToTheFirst()
        {
            Assert.AreEqual(0.875f, _day.TimeAtStep(7), Tolerance);
            AssertColour(new Color(0.5f, 0f, 0.5f, 1f).gamma, _day.LookAt(0.875f).horizon);
            AssertColour(Color.red, _day.LookAt(0.99999f).horizon);
        }

        [Test]
        public void ADayWhosePalettesStartLater_IsTheLastOnesBeforeThem()
        {
            _palettes[0].Set(0.1f, _palettes[0].Look);
            SkyLook look = _day.LookAt(0f);
            Assert.IsFalse(look.moon, "past halfway from the night (0.75) to the morning (1.1)");
            Assert.Less(look.lightIntensity, _palettes[0].Look.lightIntensity);
        }

        [Test]
        public void TheLight_NeverJumpsWhileLit()
        {
            SkyLook before = _day.LookAt(0f);
            for (int i = 1; i <= Steps; i++)
            {
                SkyLook now = _day.LookAt((float)i / Steps % 1f);
                Assert.Less(Mathf.Abs(now.lightIntensity - before.lightIntensity), 0.01f, $"brightness at step {i}");
                float turned = Quaternion.Angle(
                    Quaternion.Euler(now.lightHeightDeg, now.lightTowardDeg, 0f),
                    Quaternion.Euler(before.lightHeightDeg, before.lightTowardDeg, 0f));
                if (turned > 1f)
                {
                    Assert.Less(Mathf.Max(now.lightIntensity, before.lightIntensity), 0.02f, $"moved {turned} degrees while lit at step {i}");
                    Assert.Less(Mathf.Max(now.bodyHeightDeg, before.bodyHeightDeg), -3f, $"the disc under the horizon at step {i}");
                    Assert.Less(Mathf.Max(now.glow.linear.r, before.glow.linear.r), 0.03f, $"no glow at step {i}");
                }
                before = now;
            }
        }

        [Test]
        public void TheClock_RunsOnlyWhileRunningAndNotPinned()
        {
            _day.Advance(10f);
            Assert.AreEqual(0f, _day.Clock, Tolerance, "not running");
            _day.Running = true;
            _day.Advance(10f);
            Assert.AreEqual(0.1f, _day.Clock, Tolerance);
            _day.Pin(0.6f);
            _day.Advance(10f);
            Assert.AreEqual(0.6f, _day.Now, Tolerance);
            Assert.AreEqual(0.1f, _day.Clock, Tolerance, "held while pinned");
            _day.Release();
            _day.Advance(95f);
            Assert.AreEqual(0.05f, _day.Clock, Tolerance, "round into the next day");
        }

        [Test]
        public void TheClock_IsSet_AsAContinuedGameDoes()
        {
            _day.SetClock(0.4f);
            Assert.AreEqual(0.4f, _day.Clock, Tolerance);
        }

        [Test]
        public void TheUnlitTint_IsDarkerAtNight()
        {
            _day.Pin(0.25f);
            float midday = _day.UnlitTint.grayscale;
            _day.Pin(0.75f);
            Assert.Less(_day.UnlitTint.grayscale, midday);
        }

        private static void AssertColour(Color expected, Color actual)
        {
            Assert.AreEqual(expected.r, actual.r, 0.005f);
            Assert.AreEqual(expected.g, actual.g, 0.005f);
            Assert.AreEqual(expected.b, actual.b, 0.005f);
        }
    }
}
