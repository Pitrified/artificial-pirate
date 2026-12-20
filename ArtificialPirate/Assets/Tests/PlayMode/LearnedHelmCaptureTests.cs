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
    /// The learned brig of the Game scene, always engaged: the circling pirate brig's <see cref="CircleHelm"/> and its <see cref="LearnedHelm"/> are swapped for a <see cref="LearnedHelm"/>
    /// with no circle beside it, on the simulator's weights, with the world's ground for its land rays, and it fights one sloop, then two, each on a <see cref="CircleHelm"/>
    /// circle to starboard; then one circling to port, and one sailing straight on past it (throttle set
    /// once, rudder amidships, no helm). Out in open water where no island, fort or other ship is near;
    /// the brig starts 150 m from the first sloop, as in training. The player's sloop is the first sloop, a copy of it the second.
    /// Then three fights among the islands of world <see cref="TerrainSeed"/>, one of the terrain export's seeds, so the
    /// simulator has the same ground (its origin patch): a sloop circling the start island, a sloop circling within the reach
    /// of the fixed settled island's fort (which fights on the brig's side), and a sloop sailing straight for an island with
    /// the brig behind it. The world is begun from a save of that seed (Continue), the save deleted once the game plays, and the
    /// other ships of the scene are taken out of these fights; the starts are fixed places on water.
    /// With CAPTURE_SEQUENCE_DIR it runs the fight to its end (CAPTURE_SECONDS, default 120) and writes,
    /// in a folder per fight, frames from above the fight (CAPTURE_FPS, default 2, and CAPTURE_SIZE, as
    /// <see cref="SequenceCaptureTests"/>), <c>fight.csv</c> (a line per second), <c>summary.txt</c> and <c>start.json</c>
    /// (the world's seed, the simulator's patch, each ship's place, type, side and helm; Tools/sim/replay.py reads it);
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
        // Random's state at boot: the open-water fights' world seed is drawn from it.
        private const int RandomSeed = 7;
        // One of the terrain export's seeds (Game.Editor.TerrainExport, Tools/sim/terrain): the world of the fights among
        // the islands, whose origin patch, 2000 m a side about the origin, the simulator reads.
        private const int TerrainSeed = 7;
        private const float PatchHalfSide = 1000f;
        private const string OpenSeaPatch = "none";
        // The fixed settled island's fort in world TerrainSeed, as the export lists it.
        private static readonly Vector2 FixedFort = new Vector2(463.29f, -193.95f);
        private const float FortTolerance = 0.1f;
        private const int StreamFrames = 900;
        private const string StartFile = "start.json";
        private const string TypePrefix = "SO_Ship_";
        private const string LearnedHelmName = "learned";
        private const string CircleHelmName = "circle";
        private const string StraightHelmName = "straight";
        private const string WeightsFile = "brig_helm_v3.json";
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

        /// <summary>Where the fights take place: open water found at run time, or world <see cref="TerrainSeed"/>'s islands.</summary>
        private enum Waters
        {
            Open,
            Islands,
            ByTheFort,
        }

        /// <summary>The brig's start when it is not placed from the first sloop: a place and a yaw.</summary>
        private readonly struct BrigAt
        {
            public readonly Vector2 Position;
            public readonly float YawDeg;

            public BrigAt(float x, float z, float yawDeg)
            {
                Position = new Vector2(x, z);
                YawDeg = yawDeg;
            }
        }

        /// <summary>The start of a fight for the simulator (<c>start.json</c>), as <see cref="JsonUtility"/> writes it.</summary>
        [System.Serializable]
        private sealed class FightStart
        {
            /// <summary>The world's seed.</summary>
            public int worldSeed;

            /// <summary>The terrain export's patch the simulator sails on (<c>seed_kind</c>), or <c>none</c> for the open sea.</summary>
            public string patch;

            /// <summary>How long the fight runs at most, in seconds.</summary>
            public float seconds;

            /// <summary>The brig, then the sloops.</summary>
            public ShipStart[] ships;
        }

        /// <summary>One ship's start and helm.</summary>
        [System.Serializable]
        private sealed class ShipStart
        {
            /// <summary><c>Brig</c> or <c>Sloop</c>.</summary>
            public string type;

            /// <summary>The <see cref="ShipSide"/> it fights on.</summary>
            public string side;

            /// <summary>World X at the start, in metres.</summary>
            public float x;

            /// <summary>World Z at the start, in metres.</summary>
            public float z;

            /// <summary>Yaw at the start, in degrees clockwise from +Z.</summary>
            public float yawDeg;

            /// <summary><c>learned</c>, <c>circle</c> or <c>straight</c>.</summary>
            public string helm;

            /// <summary>The circle's centre X, for <c>circle</c>.</summary>
            public float circleX;

            /// <summary>The circle's centre Z, for <c>circle</c>.</summary>
            public float circleZ;

            /// <summary>The circle's radius, for <c>circle</c>.</summary>
            public float radius;

            /// <summary>Round the circle clockwise from above, for <c>circle</c>.</summary>
            public bool toStarboard;

            /// <summary>The throttle held, for <c>circle</c> and <c>straight</c>.</summary>
            public float throttle;
        }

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

            /// <summary>Where it starts, about the fight's centre.</summary>
            public Vector2 Start
            {
                get
                {
                    if (Straight)
                    {
                        return Offset;
                    }
                    float around = StartAroundDeg * Mathf.Deg2Rad;
                    return Offset + new Vector2(Mathf.Cos(around), Mathf.Sin(around)) * Radius;
                }
            }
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

        // The start island is shoal to about 35 m from the origin: the sloop circles 35 m outside that, the brig
        // starts 150 m off it with the island ahead.
        [UnityTest]
        public IEnumerator LearnedBrig_AgainstASloopCirclingTheStartIsland() =>
            Fight("start_island", false, Waters.Islands, null, Sloop.Circling(0f, 0f, 70f, 0f, true));

        // The circle's centre 70 m out along the fort's facing, so the sloop is always 30 to 110 m from the fort and within
        // 35 degrees of its facing (the fort reaches 120 m, 90 degrees either side); the brig 220 m out, facing the fort.
        [UnityTest]
        public IEnumerator LearnedBrig_AgainstASloopCirclingUnderTheFixedFort() =>
            Fight("fort", false, Waters.ByTheFort, new BrigAt(372f, 6f, 155f), Sloop.Circling(434f, -130f, 40f, 180f, true));

        // The sloop 130 m off the shoal of the island about (-483, 273), heading for its middle; the brig 150 m astern of it.
        [UnityTest]
        public IEnumerator LearnedBrig_ChasingASloopTowardAnIsland() =>
            Fight("chase_to_island", false, Waters.Islands, new BrigAt(-210f, 115f, 300f), Sloop.SailingStraight(-340f, 190f, 300f));

        private IEnumerator Fight(string name, params Sloop[] plan) => Fight(name, false, Waters.Open, null, plan);

        private IEnumerator Fight(string name, bool logBalls, params Sloop[] plan) => Fight(name, logBalls, Waters.Open, null, plan);

        private IEnumerator Fight(string name, bool logBalls, Waters waters, BrigAt? brigAt, params Sloop[] plan)
        {
            bool islands = waters != Waters.Open;
            Random.InitState(RandomSeed);
            yield return SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
            yield return SequenceCaptureTests.WaitForState(GameState.Menu);
            GameManager.Instance.Settings.SetShip(Game.Systems.PlayerShipKind.Sloop);
            System.Threading.Tasks.Task start;
            if (islands)
            {
                // A save of world TerrainSeed with the player's sloop at its start, so the game begins that world.
                Vector2 first = plan[0].Start;
                var save = new GameSaveData
                {
                    ship = new ShipSaveData { x = first.x, z = first.y, yawDeg = plan[0].YawDeg },
                    world = new WorldSaveData { seed = TerrainSeed },
                };
                GameManager.Instance.SaveSystem.Save(save, GameSaveData.CurrentVersion);
                start = GameManager.Instance.ContinueAsync();
            }
            else
            {
                start = GameManager.Instance.StartNewGameAsync();
            }
            while (!start.IsCompleted)
            {
                yield return null;
            }
            yield return SequenceCaptureTests.WaitForState(GameState.Playing);
            yield return null;
            WorldStreamer streamer = Object.FindAnyObjectByType<WorldStreamer>();
            WorldGenerator world = streamer.World;
            if (islands)
            {
                GameManager.Instance.SaveSystem.DeleteSave();
                Assert.AreEqual(TerrainSeed, world.Seed, "the save's world");
            }

            // The circling pirate brig, its circle taken off; the player's sloop and copies of it.
            CircleHelm circling = Object.FindAnyObjectByType<CircleHelm>();
            Assert.IsNotNull(circling, "the Game scene's circling brig");
            ShipController brig = circling.GetComponent<ShipController>();
            Broadside brigGuns = brig.GetComponent<Broadside>();
            Assert.AreEqual("SO_Ship_Brig", brig.Type.name);
            circling.enabled = false;
            Object.Destroy(circling);
            // The scene's own learned helm, which waits for the player to come near, gives way to one that is always engaged.
            LearnedHelm scene = brig.GetComponent<LearnedHelm>();
            Assert.IsNotNull(scene, "the Game scene's brig has a learned helm");
            scene.enabled = false;
            Object.Destroy(scene);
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

            Vector3 centre = Vector3.zero;
            Fort fort = null;
            if (islands)
            {
                OutOfTheFight(brig, sloops, name);
                // The player's sloop, which the world streams round, waits at its start for the islands about it;
                // the brig, its circle's last input taken off, drifts to a stop meanwhile.
                brig.SetInput(0f, 0f);
                for (int i = 0; i < StreamFrames && (i < 2 || streamer.QueuedCount > 0); i++)
                {
                    yield return null;
                }
                if (waters == Waters.ByTheFort)
                {
                    fort = streamer.FortOf(world.FixedSettled.Cell);
                    Assert.IsNotNull(fort, "the fixed settled island's fort is built");
                    Assert.That(Vector2.Distance(new Vector2(fort.transform.position.x, fort.transform.position.z), FixedFort),
                        Is.LessThan(FortTolerance), "the fort where the export has it");
                    Debug.Log($"LearnedHelmCapture {name}: {fort.name} fights on {fort.Side}, the brig on {brigGuns.Side}");
                    Assert.AreEqual(brigGuns.Side, fort.Side, "the fort on the brig's side, as the simulator's forts are");
                }
            }
            else
            {
                centre = OpenWater(brig, sloops);
            }
            Debug.Log($"LearnedHelmCapture {name}: the fight's centre {centre}");
            for (int i = 0; i < plan.Length; i++)
            {
                Sloop c = plan[i];
                Vector3 middle = centre + new Vector3(c.Offset.x, 0f, c.Offset.y);
                sloops[i].Teleport(centre + new Vector3(c.Start.x, 0f, c.Start.y), c.YawDeg);
                if (c.Straight)
                {
                    sloops[i].SetInput(SloopThrottle, 0f);
                    continue;
                }
                sloops[i].gameObject.AddComponent<CircleHelm>().Configure(sloops[i], middle, c.Radius, c.ToStarboard, SloopThrottle);
            }
            float brigYaw = BrigStartYawDeg;
            if (brigAt.HasValue)
            {
                brigYaw = brigAt.Value.YawDeg;
                brig.Teleport(new Vector3(brigAt.Value.Position.x, 0f, brigAt.Value.Position.y), brigYaw);
            }
            else
            {
                float bearing = StartBearingDeg * Mathf.Deg2Rad;
                brig.Teleport(sloops[0].transform.position + new Vector3(Mathf.Sin(bearing), 0f, Mathf.Cos(bearing)) * StartDistance, brigYaw);
            }
            if (fort != null)
            {
                Assert.IsTrue(fort.InArc(sloops[0].GetComponent<Broadside>()), "the sloop starts within the fort's range and arc");
            }
            var weights = new TextAsset(File.ReadAllText(Path.Combine(Application.dataPath, "Settings", WeightsFile))) { name = WeightsFile };
            LearnedHelm helm = brig.gameObject.AddComponent<LearnedHelm>();
            helm.Configure(brig, brigGuns, weights, SearchRadius);
            Assert.IsTrue(helm.Ready, "the weights read");
            // The ground as GameSceneWiring and ShipRespawn give it; a copied sloop does not carry it over.
            helm.UseGround(world);
            brig.GetComponent<HullContact>().UseGround(world);
            foreach (ShipController sloop in sloops)
            {
                sloop.GetComponent<HullContact>().UseGround(world);
            }

            string dir = System.Environment.GetEnvironmentVariable("CAPTURE_SEQUENCE_DIR");
            bool capturing = !string.IsNullOrEmpty(dir);
            float seconds = capturing ? SequenceCaptureTests.EnvFloat("CAPTURE_SECONDS", FightSeconds) : GateSeconds;
            var log = new FightLog(brig, helm, sloops, world);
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
                string patch = islands ? $"{TerrainSeed}_origin" : OpenSeaPatch;
                File.WriteAllText(Path.Combine(dir, StartFile), JsonUtility.ToJson(FightStartOf(world.Seed, patch, seconds, brig, brigGuns, sloops, centre, plan), true));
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
                string fortLine = fort != null ? $"{fort.name}: health {fort.Health:F3}, silenced {fort.Silenced}\n" : string.Empty;
                File.WriteAllText(Path.Combine(dir, "summary.txt"), $"centre {centre}\n{summary}\n{fortLine}");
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
        /// The fight's start for the simulator: the brig and the sloops as placed, each sloop's helm; in the patch when it is
        /// one of the export's.
        /// </summary>
        private static FightStart FightStartOf(int worldSeed, string patch, float seconds, ShipController brig, Broadside brigGuns,
            ShipController[] sloops, Vector3 centre, Sloop[] plan)
        {
            var ships = new ShipStart[sloops.Length + 1];
            ships[0] = Placed(brig, brigGuns.Side);
            ships[0].helm = LearnedHelmName;
            for (int i = 0; i < sloops.Length; i++)
            {
                Sloop c = plan[i];
                ShipStart s = Placed(sloops[i], sloops[i].GetComponent<Broadside>().Side);
                s.helm = c.Straight ? StraightHelmName : CircleHelmName;
                s.throttle = SloopThrottle;
                if (!c.Straight)
                {
                    s.circleX = centre.x + c.Offset.x;
                    s.circleZ = centre.z + c.Offset.y;
                    s.radius = c.Radius;
                    s.toStarboard = c.ToStarboard;
                }
                ships[i + 1] = s;
            }
            if (patch != OpenSeaPatch)
            {
                foreach (ShipStart s in ships)
                {
                    Assert.That(Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z)), Is.LessThan(PatchHalfSide), $"a {s.type} starts in patch {patch}");
                }
            }
            return new FightStart { worldSeed = worldSeed, patch = patch, seconds = seconds, ships = ships };
        }

        private static ShipStart Placed(ShipController ship, ShipSide side)
        {
            Transform t = ship.transform;
            return new ShipStart
            {
                type = ship.Type.name.Replace(TypePrefix, string.Empty),
                side = side.ToString(),
                x = t.position.x,
                z = t.position.z,
                yawDeg = t.eulerAngles.y,
            };
        }

        /// <summary>
        /// Every other armed ship of the scene (the anchored brig, the giant) taken out of a fight among the islands
        /// near the start, so only the brig and the sloops fight, as in the simulator.
        /// </summary>
        private static void OutOfTheFight(ShipController brig, ShipController[] sloops, string name)
        {
            foreach (Broadside ship in Object.FindObjectsByType<Broadside>(FindObjectsInactive.Exclude))
            {
                if (ship.gameObject != brig.gameObject && System.Array.FindIndex(sloops, s => s.gameObject == ship.gameObject) < 0)
                {
                    Debug.Log($"LearnedHelmCapture {name}: {ship.name} taken out of the fight");
                    ship.gameObject.SetActive(false);
                }
            }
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
