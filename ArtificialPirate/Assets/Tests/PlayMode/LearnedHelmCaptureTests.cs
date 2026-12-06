namespace Game.Tests.PlayMode
{
    using System.Collections;
    using System.Collections.Generic;
    using System.IO;
    using NUnit.Framework;
    using UnityEngine;
    using UnityEngine.SceneManagement;
    using UnityEngine.TestTools;
    using Game.Core;
    using Game.Gameplay;
    using Game.Gameplay.Water;
    using Game.Gameplay.World;

    /// <summary>
    /// The learned brig in the Game scene, which does not have it: the circling pirate brig's <see cref="CircleHelm"/> is swapped for a <see cref="LearnedHelm"/>
    /// on the simulator's weights, and it fights one sloop, then two, each on a <see cref="CircleHelm"/>
    /// circle to starboard; then one circling to port, and one sailing straight on past it (throttle set
    /// once, rudder amidships, no helm). Out in open water where no island, fort or other ship is near;
    /// the brig starts 150 m from the first sloop, as in training. The player's sloop is the first sloop, a copy of it the second.
    /// With CAPTURE_SEQUENCE_DIR it runs the fight to its end (CAPTURE_SECONDS, default 120) and writes,
    /// in a folder per fight, frames from above the fight (CAPTURE_FPS, default 2, and CAPTURE_SIZE, as
    /// <see cref="SequenceCaptureTests"/>), <c>fight.csv</c> (a line per second) and <c>summary.txt</c>;
    /// without it, a short fight checks that the brig sails at a sloop it sees. The port circle is also run ball by ball
    /// (<see cref="BallLog"/>): <c>balls.csv</c>, <c>volleys.csv</c>, <c>frames.csv</c> (every frame from
    /// 20 to 28 s) and <c>fight_fine.csv</c> (the fight log at the decision rate over the same window).
    /// Run alone with <c>-testFilter Game.Tests.PlayMode.LearnedHelmCaptureTests</c>.
    /// </summary>
    public sealed class LearnedHelmCaptureTests
    {
        private const float GateSeconds = 10f;
        private const float FightSeconds = 120f;
        private const float AfterSinkingSeconds = 3f;
        private const float MinSailedMetres = 5f;
        private const int WorldSeed = 7;
        private const string WeightsFile = "brig_helm_v2.json";
        private const float SearchRadius = 400f;
        private const float SloopThrottle = 0.5f;
        private const float StartDistance = 150f;
        private const float StartBearingDeg = 225f;
        private const float BrigStartYawDeg = 30f;
        // Open water: no ground above this depth within the radius, so no fort ashore reaches the fight.
        private const float ClearRadius = 450f;
        private const float ClearStep = 25f;
        private const float DepthMargin = 1f;
        private const float FarFromOthers = 800f;
        private const int SearchBearings = 16;
        private static readonly float[] SearchRings = { 800f, 1200f, 1600f, 2000f, 2500f, 3000f };
        private const float CameraHeight = 260f;
        private const float CameraBack = 110f;
        // The ball-by-ball run's window of fine logs, around the port circle's second port volley (about 24 s).
        private const float FineFrom = 20f;
        private const float FineTo = 28f;
        private const int FineLineFrames = 3;

        // The straight sloop's heading: 15 degrees to port of the bearing to the brig, so it passes
        // about 150 sin 15 = 39 m off the brig's start, the brig on its starboard side.
        private const float PassingYawDeg = StartBearingDeg - 15f;

        /// <summary>
        /// How a sloop sails, about the fight's centre: round a circle (its offset, radius, where on it the sloop
        /// starts, and which way round), or straight on from the offset on a heading.
        /// </summary>
        private readonly struct Sloop
        {
            public readonly Vector2 Offset;
            public readonly float Radius;
            public readonly float StartAroundDeg;
            public readonly bool ToStarboard;
            public readonly bool Straight;
            public readonly float YawDeg;

            private Sloop(float x, float z, float radius, float startAroundDeg, bool toStarboard, bool straight, float yawDeg)
            {
                Offset = new Vector2(x, z);
                Radius = radius;
                StartAroundDeg = startAroundDeg;
                ToStarboard = toStarboard;
                Straight = straight;
                YawDeg = yawDeg;
            }

            /// <summary>Round a circle, heading along it from where it starts: clockwise from above to starboard, the bow at yaw
            /// 180 less the angle round; otherwise at less the angle round (Tools/sim/sim/env.py reset).</summary>
            public static Sloop Circling(float x, float z, float radius, float startAroundDeg, bool toStarboard) =>
                new Sloop(x, z, radius, startAroundDeg, toStarboard, false, toStarboard ? 180f - startAroundDeg : -startAroundDeg);

            /// <summary>Straight on from (x, z), its bow at <paramref name="yawDeg"/>.</summary>
            public static Sloop SailingStraight(float x, float z, float yawDeg) => new Sloop(x, z, 0f, 0f, false, true, yawDeg);
        }

        [SetUp]
        public void SetUp()
        {
            Time.captureDeltaTime = 1f / SequenceCaptureTests.SimulationFps;
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
        }

        [UnityTearDown]
        public IEnumerator UnityTearDown() => PlayModeTestReset.DestroyPersistentGameManager();

        [UnityTest]
        public IEnumerator LearnedBrig_AgainstOneSloop() => Fight("one_sloop", Sloop.Circling(0f, 0f, 45f, 0f, true));

        [UnityTest]
        public IEnumerator LearnedBrig_AgainstTwoSloops() =>
            Fight("two_sloops", Sloop.Circling(-60f, 0f, 45f, 0f, true), Sloop.Circling(70f, 50f, 80f, 0f, true));

        [UnityTest]
        public IEnumerator LearnedBrig_AgainstASloopCirclingToPort() => Fight("port_circle", Sloop.Circling(0f, 0f, 45f, 0f, false));

        [UnityTest]
        public IEnumerator LearnedBrig_AgainstASloopSailingStraightPast() => Fight("straight_past", Sloop.SailingStraight(0f, 0f, PassingYawDeg));

        [UnityTest]
        public IEnumerator LearnedBrig_AgainstASloopCirclingToPort_BallByBall() =>
            Fight("port_circle_balls", true, Sloop.Circling(0f, 0f, 45f, 0f, false));

        private IEnumerator Fight(string name, params Sloop[] plan) => Fight(name, false, plan);

        private IEnumerator Fight(string name, bool logBalls, params Sloop[] plan)
        {
            Random.InitState(WorldSeed);
            yield return SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
            yield return SequenceCaptureTests.WaitForState(GameState.Menu);
            GameManager.Instance.Settings.SetShip(Game.Systems.PlayerShipKind.Sloop);
            var start = GameManager.Instance.StartNewGameAsync();
            while (!start.IsCompleted)
            {
                yield return null;
            }
            yield return SequenceCaptureTests.WaitForState(GameState.Playing);
            yield return null;

            // The circling pirate brig, its circle taken off; the player's sloop and copies of it.
            CircleHelm circling = Object.FindAnyObjectByType<CircleHelm>();
            Assert.IsNotNull(circling, "the Game scene's circling brig");
            ShipController brig = circling.GetComponent<ShipController>();
            Broadside brigGuns = brig.GetComponent<Broadside>();
            Assert.AreEqual("SO_Ship_Brig", brig.Type.name);
            circling.enabled = false;
            Object.Destroy(circling);
            ShipController player = GameManager.Instance.PlayerShip;
            Assert.AreEqual("SO_Ship_Sloop", player.Type.name);
            player.Inject(null); // its CircleHelm, not the (idle) input system
            var sloops = new ShipController[plan.Length];
            sloops[0] = player;
            for (int i = 1; i < plan.Length; i++)
            {
                sloops[i] = Object.Instantiate(player.gameObject).GetComponent<ShipController>();
                sloops[i].name = $"Sloop{i}";
            }

            Vector3 centre = OpenWater(brig, sloops);
            Debug.Log($"LearnedHelmCapture {name}: the fight's centre {centre}");
            for (int i = 0; i < plan.Length; i++)
            {
                Sloop c = plan[i];
                Vector3 middle = centre + new Vector3(c.Offset.x, 0f, c.Offset.y);
                if (c.Straight)
                {
                    sloops[i].Teleport(middle, c.YawDeg);
                    sloops[i].SetInput(SloopThrottle, 0f);
                    continue;
                }
                float around = c.StartAroundDeg * Mathf.Deg2Rad;
                sloops[i].Teleport(middle + new Vector3(Mathf.Cos(around), 0f, Mathf.Sin(around)) * c.Radius, c.YawDeg);
                sloops[i].gameObject.AddComponent<CircleHelm>().Configure(sloops[i], middle, c.Radius, c.ToStarboard, SloopThrottle);
            }
            float bearing = StartBearingDeg * Mathf.Deg2Rad;
            brig.Teleport(sloops[0].transform.position + new Vector3(Mathf.Sin(bearing), 0f, Mathf.Cos(bearing)) * StartDistance, BrigStartYawDeg);
            var weights = new TextAsset(File.ReadAllText(Path.Combine(Application.dataPath, "Settings", WeightsFile))) { name = WeightsFile };
            LearnedHelm helm = brig.gameObject.AddComponent<LearnedHelm>();
            helm.Configure(brig, brigGuns, weights, SearchRadius);
            Assert.IsTrue(helm.Ready, "the weights read");

            string dir = System.Environment.GetEnvironmentVariable("CAPTURE_SEQUENCE_DIR");
            bool capturing = !string.IsNullOrEmpty(dir);
            float seconds = capturing ? SequenceCaptureTests.EnvFloat("CAPTURE_SECONDS", FightSeconds) : GateSeconds;
            var log = new FightLog(brig, helm, sloops);
            BallLog balls = null;
            FightLog fine = null;
            if (logBalls)
            {
                balls = new BallLog(Object.FindAnyObjectByType<Cannonballs>(), brig, helm, sloops[0], Object.FindAnyObjectByType<WaterSurface>(), FineFrom, FineTo);
                fine = new FightLog(brig, helm, sloops);
            }
            Camera camera = null;
            RenderTexture target = null;
            Texture2D image = null;
            int every = 1;
            if (capturing)
            {
                dir = Path.Combine(dir, name);
                Directory.CreateDirectory(dir);
                CameraController chase = Object.FindAnyObjectByType<CameraController>();
                camera = chase.GetComponent<Camera>();
                chase.enabled = false; // the pose follows the fight below
                Vector2Int size = SequenceCaptureTests.EnvSize("CAPTURE_SIZE", new Vector2Int(960, 540));
                target = new RenderTexture(size.x, size.y, 24);
                image = new Texture2D(size.x, size.y, TextureFormat.RGB24, false);
                every = Mathf.Max(1, Mathf.RoundToInt(SequenceCaptureTests.SimulationFps / SequenceCaptureTests.EnvFloat("CAPTURE_FPS", 2f)));
            }

            Vector3 brigStart = brig.transform.position;
            int frames = Mathf.RoundToInt(seconds * SequenceCaptureTests.SimulationFps);
            int perSecond = Mathf.RoundToInt(SequenceCaptureTests.SimulationFps);
            int written = 0;
            float endAt = float.MaxValue;
            for (int i = 0; i < frames && log.Time < endAt; i++)
            {
                yield return null;
                log.Step(Time.deltaTime);
                if (balls != null)
                {
                    balls.Step(Time.deltaTime);
                    fine.Step(Time.deltaTime);
                    if (fine.Time >= FineFrom && fine.Time <= FineTo && i % FineLineFrames == 0)
                    {
                        fine.Line();
                    }
                }
                if (i % perSecond == 0)
                {
                    log.Line();
                }
                if (endAt == float.MaxValue && log.Over)
                {
                    endAt = log.Time + AfterSinkingSeconds;
                }
                if (target != null && i % every == 0)
                {
                    Vector3 focus = log.Focus();
                    camera.transform.position = focus + new Vector3(0f, CameraHeight, -CameraBack);
                    camera.transform.LookAt(focus);
                    SequenceCaptureTests.WriteFrame(camera, target, image, Path.Combine(dir, $"frame_{written:000}.png"));
                    written++;
                }
            }

            string summary = log.Summary();
            Debug.Log($"LearnedHelmCapture {name}: {summary}");
            if (capturing)
            {
                File.WriteAllText(Path.Combine(dir, "fight.csv"), log.Csv);
                File.WriteAllText(Path.Combine(dir, "summary.txt"), $"centre {centre}\n{summary}\n");
                if (balls != null)
                {
                    balls.Finish();
                    File.WriteAllText(Path.Combine(dir, "balls.csv"), balls.Balls);
                    File.WriteAllText(Path.Combine(dir, "volleys.csv"), balls.Volleys);
                    File.WriteAllText(Path.Combine(dir, "frames.csv"), balls.Frames);
                    File.WriteAllText(Path.Combine(dir, "fight_fine.csv"), fine.Csv);
                }
                Debug.Log($"LearnedHelmCapture {name}: {written} frames -> {dir}");
                target.Release();
            }
            Assert.IsTrue(log.SawEnemy, "the learned helm saw a sloop");
            if (balls != null)
            {
                Debug.Log($"LearnedHelmCapture {name}: the brig fired {balls.BrigBalls} balls, {balls.BrigHullHits} on a hull");
                Assert.IsEmpty(balls.Unmatched, "every ball's end matched to a flying ball");
            }
            Assert.That(Vector3.Distance(brigStart, brig.transform.position), Is.GreaterThan(MinSailedMetres), "the learned brig sailed");
        }

        /// <summary>
        /// A place out at sea with water deeper than the ships' drafts within <see cref="ClearRadius"/>, and no
        /// other ship or fort within <see cref="FarFromOthers"/>; the nearest found on rings about the origin.
        /// </summary>
        private static Vector3 OpenWater(ShipController brig, ShipController[] sloops)
        {
            WorldGenerator world = Object.FindAnyObjectByType<WorldStreamer>().World;
            float depth = Mathf.Max(brig.Type.Draft, sloops[0].Type.Draft) + DepthMargin;
            var others = new List<Vector3>();
            foreach (Broadside ship in Object.FindObjectsByType<Broadside>(FindObjectsInactive.Exclude))
            {
                if (ship.gameObject != brig.gameObject && System.Array.FindIndex(sloops, s => s.gameObject == ship.gameObject) < 0)
                {
                    others.Add(ship.transform.position);
                }
            }
            foreach (Fort fort in Object.FindObjectsByType<Fort>(FindObjectsInactive.Exclude))
            {
                others.Add(fort.transform.position);
            }
            foreach (float ring in SearchRings)
            {
                for (int k = 0; k < SearchBearings; k++)
                {
                    float angle = 2f * Mathf.PI * k / SearchBearings;
                    var candidate = new Vector3(Mathf.Sin(angle) * ring, 0f, Mathf.Cos(angle) * ring);
                    if (others.Exists(o => Vector3.Distance(Broadside.Flat(o), candidate) < FarFromOthers) || !Deep(world, candidate, depth))
                    {
                        continue;
                    }
                    return candidate;
                }
            }
            Assert.Fail($"no open water within {ClearRadius} m of a place in world {world.Seed}");
            return Vector3.zero;
        }

        private static bool Deep(WorldGenerator world, Vector3 centre, float depth)
        {
            for (float x = -ClearRadius; x <= ClearRadius; x += ClearStep)
            {
                for (float z = -ClearRadius; z <= ClearRadius; z += ClearStep)
                {
                    if (x * x + z * z <= ClearRadius * ClearRadius && world.HeightAt(centre.x + x, centre.z + z) > -depth)
                    {
                        return false;
                    }
                }
            }
            return true;
        }
    }
}
