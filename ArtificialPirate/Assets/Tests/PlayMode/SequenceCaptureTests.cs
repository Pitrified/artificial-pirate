namespace Game.Tests.PlayMode
{
    using System;
    using System.Collections;
    using System.Globalization;
    using System.IO;
    using NUnit.Framework;
    using UnityEngine;
    using UnityEngine.SceneManagement;
    using UnityEngine.TestTools;
    using Game.Core;
    using Game.Gameplay;
    using Game.Gameplay.Sky;
    using Game.Gameplay.World;

    /// <summary>
    /// Plays the Game scene for a few seconds of fixed-step time and, when asked, writes frames
    /// from a camera pose: the sequence capture of docs/headless-unity.md, for things a still
    /// cannot show (waves, bobbing, ripples, the wake). Without the environment variables it is a
    /// plain test that the scene plays through without an error logged.
    /// Environment: CAPTURE_SEQUENCE_DIR (writes frames there), CAPTURE_SECONDS (default 4),
    /// CAPTURE_THROTTLE and CAPTURE_STEERING (-1 to 1, held on the ship from the start; default 0),
    /// CAPTURE_START ("x,z,yaw": where the ship starts; default: where the scene has it),
    /// CAPTURE_FPS (frames written per second, default 10), CAPTURE_EYE and CAPTURE_TARGET
    /// ("x,y,z"; default: the game's own chase camera), CAPTURE_SIZE ("960x540"), CAPTURE_HUD
    /// (any value: the HUD drawn through the capture camera, which an overlay canvas is not),
    /// CAPTURE_MAP (a PNG path: the full map's picture of the cells explored, at the end),
    /// CAPTURE_DAMAGE (0 to 1: health the ship's hull loses at the start, struck on its starboard side),
    /// CAPTURE_BREAK_MAST (a mast's number: brought down at the start on every ship that has it),
    /// CAPTURE_CAMERA (Chase, BirdsEye, Helm or HelmRiding: the game's camera shows that view, the
    /// settings untouched), CAPTURE_SHIP (Sloop, Brig, Frigate or Giant: the ship sailed, set in the settings for the
    /// run, which the suite puts back after), CAPTURE_RANDOM_SEED (an int: Unity's random state set
    /// before the game starts, so a new game's world seed, and its islands, are the same every run),
    /// CAPTURE_SWITCH ("View@seconds": the camera changes to that view, easing as the game's button does,
    /// that many seconds into the frames), CAPTURE_QUALITY (a quality level's name, such as Mobile:
    /// set for the run and put back after), CAPTURE_TIME_OF_DAY (a HeldTime, such as Night or Dusk, or a
    /// share of the day from 0 to 1; "from&gt;to" goes from one to the other over the frames; default Midday).
    /// Run alone with <c>-testFilter Game.Tests.PlayMode.SequenceCaptureTests</c>.
    /// </summary>
    public sealed class SequenceCaptureTests
    {
        private const int WaitFrames = 900;
        internal const float SimulationFps = 30f;
        private const float DefaultSeconds = 4f;
        private const float DefaultCaptureFps = 10f;
        private const float WarmUpSeconds = 0.5f;
        private const float MinSailedMetres = 1f;

        [SetUp]
        public void SetUp()
        {
            // Fixed steps: the same frames come out however slowly the machine renders them.
            Time.captureDeltaTime = 1f / SimulationFps;
        }

        private int _quality = -1;

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            if (_quality >= 0)
            {
                QualitySettings.SetQualityLevel(_quality, true);
                _quality = -1;
            }
        }

        [UnityTearDown]
        public IEnumerator UnityTearDown() => PlayModeTestReset.DestroyPersistentGameManager();

        [UnityTest]
        public IEnumerator GameScene_PlaysThrough_AndCapturesWhenAsked()
        {
            string randomSeed = Environment.GetEnvironmentVariable("CAPTURE_RANDOM_SEED");
            if (randomSeed != null)
            {
                UnityEngine.Random.InitState(int.Parse(randomSeed, System.Globalization.CultureInfo.InvariantCulture));
            }
            string quality = Environment.GetEnvironmentVariable("CAPTURE_QUALITY");
            if (quality != null)
            {
                int level = Array.IndexOf(QualitySettings.names, quality);
                Assert.That(level, Is.GreaterThanOrEqualTo(0), $"no quality level {quality}");
                _quality = QualitySettings.GetQualityLevel();
                QualitySettings.SetQualityLevel(level, true);
            }
            yield return SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
            yield return WaitForState(GameState.Menu);

            string kind = Environment.GetEnvironmentVariable("CAPTURE_SHIP");
            if (kind != null)
            {
                GameManager.Instance.Settings.SetShip((Game.Systems.PlayerShipKind)Enum.Parse(typeof(Game.Systems.PlayerShipKind), kind));
            }
            var start = GameManager.Instance.StartNewGameAsync();
            while (!start.IsCompleted)
            {
                yield return null;
            }
            yield return WaitForState(GameState.Playing);

            string dir = Environment.GetEnvironmentVariable("CAPTURE_SEQUENCE_DIR");
            float seconds = EnvFloat("CAPTURE_SECONDS", DefaultSeconds);
            float captureFps = EnvFloat("CAPTURE_FPS", DefaultCaptureFps);
            int every = Mathf.Max(1, Mathf.RoundToInt(SimulationFps / captureFps));

            ShipController ship = GameManager.Instance.PlayerShip;
            Assert.IsNotNull(ship, "The Game scene has a ship");
            float throttle = EnvFloat("CAPTURE_THROTTLE", 0f);
            float steering = EnvFloat("CAPTURE_STEERING", 0f);
            string shipStart = Environment.GetEnvironmentVariable("CAPTURE_START");
            if (shipStart != null)
            {
                Vector3 pose = ParseVector(shipStart);
                ship.Teleport(new Vector3(pose.x, 0f, pose.y), pose.z);
            }
            if (throttle != 0f || steering != 0f)
            {
                ship.Inject(null); // the held input below, not the (idle) input system
                ship.SetInput(throttle, steering);
            }
            float damage = EnvFloat("CAPTURE_DAMAGE", 0f);
            if (damage > 0f)
            {
                ship.GetComponent<ShipDamage>().Hit(ship.transform.position + ship.transform.right, damage);
            }
            string view = Environment.GetEnvironmentVariable("CAPTURE_CAMERA");
            if (view != null)
            {
                bool riding = view == "HelmRiding";
                CameraController follow = UnityEngine.Object.FindAnyObjectByType<CameraController>();
                follow.SetView((Game.Systems.CameraView)Enum.Parse(typeof(Game.Systems.CameraView), riding ? "Helm" : view), riding);
                follow.SnapToTarget();
            }
            string breakMast = Environment.GetEnvironmentVariable("CAPTURE_BREAK_MAST");
            if (breakMast != null)
            {
                int index = int.Parse(breakMast, CultureInfo.InvariantCulture);
                foreach (ShipMasts masts in UnityEngine.Object.FindObjectsByType<ShipMasts>(FindObjectsInactive.Exclude))
                {
                    if (index < masts.Count)
                    {
                        masts.Break(index, 1f);
                    }
                }
            }
            string[] times = (Environment.GetEnvironmentVariable("CAPTURE_TIME_OF_DAY") ?? nameof(Game.Systems.HeldTime.Midday)).Split('>');
            TimeOfDay day = UnityEngine.Object.FindAnyObjectByType<TimeOfDay>();
            float dayFrom = ParseTime(day, times[0]);
            float daySpan = Mathf.Repeat(ParseTime(day, times[^1]) - dayFrom, 1f);
            day.Pin(dayFrom);
            Vector3 startPosition = ship.transform.position;

            Camera camera = SetUpCamera();
            if (Environment.GetEnvironmentVariable("CAPTURE_HUD") != null)
            {
                ShowHud(camera);
            }
            RenderTexture target = null;
            Texture2D image = null;
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
                Vector2Int size = EnvSize("CAPTURE_SIZE", new Vector2Int(960, 540));
                target = new RenderTexture(size.x, size.y, 24);
                image = new Texture2D(size.x, size.y, TextureFormat.RGB24, false);
            }

            int warmUp = Mathf.RoundToInt(WarmUpSeconds * SimulationFps);
            for (int i = 0; i < warmUp; i++)
            {
                yield return null;
            }

            int frames = Mathf.RoundToInt(seconds * SimulationFps);
            int written = 0;
            string viewSwitch = Environment.GetEnvironmentVariable("CAPTURE_SWITCH");
            int switchFrame = -1;
            Game.Systems.CameraView switchTo = default;
            if (viewSwitch != null)
            {
                string[] parts = viewSwitch.Split('@');
                switchTo = (Game.Systems.CameraView)Enum.Parse(typeof(Game.Systems.CameraView), parts[0]);
                switchFrame = Mathf.RoundToInt(float.Parse(parts[1], CultureInfo.InvariantCulture) * SimulationFps);
            }
            for (int i = 0; i < frames; i++)
            {
                if (i == switchFrame)
                {
                    UnityEngine.Object.FindAnyObjectByType<CameraController>().SetView(switchTo, false);
                    Debug.Log($"SequenceCapture: the view changes to {switchTo} at frame {i}");
                }
                if (daySpan > 0f)
                {
                    day.Pin(dayFrom + daySpan * i / frames);
                }
                yield return null; // WaitForEndOfFrame never fires in batch mode; the camera renders on demand below
                if (target != null && i % every == 0)
                {
                    WriteFrame(camera, target, image, Path.Combine(dir, $"frame_{written:000}.png"));
                    written++;
                }
            }

            Assert.AreEqual(GameState.Playing, GameManager.Instance.CurrentState, "The game kept playing");
            float sailed = Vector3.Distance(startPosition, ship.transform.position);
            if (throttle != 0f)
            {
                Assert.That(sailed, Is.GreaterThan(MinSailedMetres), "The ship sailed under the held throttle");
            }
            Debug.Log($"SequenceCapture: the ship moved {sailed:F1} m");
            string mapPath = Environment.GetEnvironmentVariable("CAPTURE_MAP");
            if (mapPath != null)
            {
                WorldMap map = UnityEngine.Object.FindAnyObjectByType<WorldMap>();
                Vector3 at = ship.transform.position;
                Texture2D picture = map.ComposeExplored(map.World.CellAt(at.x, at.z), out Rect area);
                File.WriteAllBytes(mapPath, picture.EncodeToPNG());
                Debug.Log($"SequenceCapture: the map of {map.Explored.Count} cells over {area} -> {mapPath}");
            }
            if (target != null)
            {
                File.WriteAllText(Path.Combine(dir, "sequence.json"),
                    "{\"frames\": " + written + ", \"fps\": " + (SimulationFps / every).ToString(CultureInfo.InvariantCulture)
                    + ", \"seconds\": " + seconds.ToString(CultureInfo.InvariantCulture) + "}");
                Debug.Log($"SequenceCapture: {written} frames -> {dir}");
                target.Release();
            }
        }

        private static Camera SetUpCamera()
        {
            CameraController chase = UnityEngine.Object.FindAnyObjectByType<CameraController>();
            Camera camera = chase != null ? chase.GetComponent<Camera>() : Camera.main;
            string eye = Environment.GetEnvironmentVariable("CAPTURE_EYE");
            if (eye == null)
            {
                return camera;
            }
            if (chase != null)
            {
                chase.enabled = false; // hold the pose; the chase camera would move it every frame
            }
            camera.transform.position = ParseVector(eye);
            camera.transform.LookAt(ParseVector(Environment.GetEnvironmentVariable("CAPTURE_TARGET") ?? "0,0,0"));
            return camera;
        }

        private const float HudPlaneDistance = 1f;

        private static void ShowHud(Camera camera)
        {
            foreach (Canvas canvas in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude))
            {
                if (canvas.isRootCanvas && canvas.renderMode == RenderMode.ScreenSpaceOverlay)
                {
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = camera;
                    canvas.planeDistance = HudPlaneDistance;
                }
            }
        }

        /// <summary>A time of day as CAPTURE_TIME_OF_DAY gives it: a held time's name or a share of the day.</summary>
        private static float ParseTime(TimeOfDay day, string text) =>
            Enum.TryParse(text, out Game.Systems.HeldTime held) && Enum.IsDefined(typeof(Game.Systems.HeldTime), held) && !char.IsDigit(text[0])
                ? day.TimeAtStep((int)held - 1)
                : float.Parse(text, CultureInfo.InvariantCulture);

        internal static void WriteFrame(Camera camera, RenderTexture target, Texture2D image, string path)
        {
            RenderTexture previous = camera.targetTexture;
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            image.Apply();
            RenderTexture.active = null;
            camera.targetTexture = previous;
            File.WriteAllBytes(path, image.EncodeToPNG());
        }

        internal static IEnumerator WaitForState(GameState state)
        {
            for (int i = 0; i < WaitFrames; i++)
            {
                if (GameManager.Instance != null && GameManager.Instance.CurrentState == state)
                {
                    yield break;
                }
                yield return null;
            }
            Assert.Fail($"Timed out waiting for {state}");
        }

        internal static float EnvFloat(string name, float fallback)
        {
            string value = Environment.GetEnvironmentVariable(name);
            return value == null ? fallback : float.Parse(value, CultureInfo.InvariantCulture);
        }

        internal static Vector2Int EnvSize(string name, Vector2Int fallback)
        {
            string value = Environment.GetEnvironmentVariable(name);
            if (value == null)
            {
                return fallback;
            }
            string[] parts = value.Split('x');
            return new Vector2Int(int.Parse(parts[0], CultureInfo.InvariantCulture), int.Parse(parts[1], CultureInfo.InvariantCulture));
        }

        private static Vector3 ParseVector(string text)
        {
            string[] p = text.Split(',');
            return new Vector3(
                float.Parse(p[0], CultureInfo.InvariantCulture),
                float.Parse(p[1], CultureInfo.InvariantCulture),
                float.Parse(p[2], CultureInfo.InvariantCulture));
        }
    }
}
