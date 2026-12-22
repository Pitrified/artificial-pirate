namespace Game.Tests.EditMode
{
    using System.Collections.Generic;
    using System.IO;
    using System.Reflection;
    using NUnit.Framework;
    using UnityEngine.TestTools;
    using UnityEditor;
    using UnityEngine;
    using Game.Gameplay;
    using Game.Gameplay.World;

    /// <summary>
    /// <see cref="MlpPolicy"/> and <see cref="LearnedHelm"/>: the C# forward pass gives the actions the
    /// simulator exported with the weights (its <c>checks</c>); a file that needs more than dense layers
    /// and tanh is refused; the game's copy of the weights is the simulator's; and the helm observes a
    /// hand-placed pair of ships as Tools/sim/sim/env.py's <c>observe_ship</c> does, ships built in code
    /// far from anything a scene left loaded; and, on the world's real ground with forts built in code, all 26
    /// numbers of the observation equal the simulator's (the cases of Tools/sim/sim/parity.py's fixture); and the switch
    /// between a <see cref="CircleHelm"/> beside it and the helm: idle, engaged near an enemy or on a hit, given back
    /// after a while with no enemy near, and always engaged with no circle.
    /// </summary>
    public sealed class LearnedHelmTests
    {
        private const string WeightsAsset = "Assets/Settings/brig_helm_v3.json";
        private const string SimulatorWeights = "../Tools/sim/weights/brig_helm_v3.json";
        private const float ActionTolerance = 1e-4f;
        private const float ObservationTolerance = 1e-4f;
        private const string WorldSettingsAsset = "Assets/Settings/SO_WorldSettings.asset";
        private const string V2Weights = "../Tools/sim/weights/brig_helm_v2.json";
        private const string ParityFixture = "../Tools/sim/fixtures/helm_parity.json";
        private const string ParityCommand = "PYTHONPATH=. uv run python -m sim.parity, in Tools/sim, after the terrain export";
        private const int ParitySeed = 1;
        private const int ParityGunSeed = 3;
        private const int ObservationInputs = 26;
        private const float ForeignStrength = 2f;
        private const float FortBodyWidth = 30f;
        private const float FortBodyDepth = 28f;
        private const float FortBodyHeight = 10f;
        private const float FortRange = 120f;
        private const float FortArc = 90f;
        private const float FortGunArc = 45f;
        private const float FortGunGap = 1f;
        private const float FortBallDamage = 0.06f;
        private const float FortAimHeight = 5f;
        private const float FortBarHeight = 16f;
        private const float SilencingBlow = 1000f;
        private const float HalfLength = 10f;
        private const float HalfBeam = 3f;
        private const float Draft = 2f;
        private const float Freeboard = 2f;
        private const float Range = 90f;
        private const float Arc = 20f;
        private const float MuzzleSpeed = 60f;
        private const float Gap = 0.1f;
        private const float Reload = 5f;
        private const float Look = 0.25f;
        private const float SearchRadius = 400f;
        private static readonly Vector3 Far = new Vector3(5000f, 0f, -5000f);
        private const float EngageRange = 150f;
        private const float LeaveRange = 300f;
        private const float LeaveSeconds = 10f;
        private const float StepSeconds = 0.25f;
        private const float CircleRadius = 45f;
        private const float CircleThrottle = 0.5f;
        private const float LightBlow = 0.05f;
        private const float JustInside = 5f;
        private const float OutsideSearch = 450f;
        private static readonly Vector3 CircleCentre = new Vector3(0f, 0f, 100f);

        // The enemy 30 m to the right (+x) and 40 m ahead (+z) of the own ship: 50 m off, on a heading
        // of atan2(30, 40) = 36.87 degrees from +z.
        private static readonly Vector3 EnemyOffset = new Vector3(30f, 0f, 40f);
        private const float EnemyDirectionDeg = 36.869898f;

        private readonly List<Object> _made = new List<Object>();
        private SO_Gunnery _gunnery;

        [SetUp]
        public void SetUp()
        {
            _gunnery = ScriptableObject.CreateInstance<SO_Gunnery>();
            _gunnery.Set(Range, Arc, MuzzleSpeed, 0f, Gap, Reload, Look);
            _made.Add(_gunnery);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object made in _made)
            {
                Object.DestroyImmediate(made);
            }
            _made.Clear();
        }

        [System.Serializable]
        private sealed class CheckFile
        {
            public Check[] checks;
        }

        [System.Serializable]
        private sealed class Check
        {
            public float[] observation;
            public float[] action;
        }

        private static TextAsset Weights() => AssetDatabase.LoadAssetAtPath<TextAsset>(WeightsAsset);

        [Test]
        public void Policy_GivesTheSimulatorsActions_OnItsHundredChecks()
        {
            TextAsset weights = Weights();
            Assert.IsNotNull(weights, $"the weights at {WeightsAsset}");
            Assert.IsTrue(MlpPolicy.TryParse(weights.text, out MlpPolicy policy, out string error), error);
            Assert.AreEqual(LearnedHelm.ObservationSize, policy.Inputs);
            Assert.AreEqual(2, policy.Outputs);
            Assert.AreEqual(0.1f, policy.DecisionSeconds, 1e-6f);

            CheckFile file = JsonUtility.FromJson<CheckFile>(weights.text);
            Assert.AreEqual(100, file.checks.Length, "the export's 100 checks");
            var observation = new float[policy.Inputs];
            var action = new float[policy.Outputs];
            float worst = 0f;
            for (int c = 0; c < file.checks.Length; c++)
            {
                System.Array.Copy(file.checks[c].observation, observation, observation.Length);
                policy.Act(observation, action);
                for (int o = 0; o < action.Length; o++)
                {
                    float want = file.checks[c].action[o];
                    Assert.AreEqual(want, action[o], ActionTolerance, $"check {c}, action {o}");
                    worst = Mathf.Max(worst, Mathf.Abs(want - action[o]));
                }
            }
            Debug.Log($"LearnedHelmTests: the 100 checks match to {worst:E2}");
        }

        [Test]
        public void Policy_ReadsTheObservationNamesTheHelmBuilds()
        {
            Assert.IsTrue(MlpPolicy.TryParse(Weights().text, out MlpPolicy policy, out string error), error);
            for (int i = 0; i < LearnedHelm.ObservationSize; i++)
            {
                Assert.AreEqual(LearnedHelm.ObservationNames[i], policy.ObservationName(i), $"observation {i}");
            }
        }

        [Test]
        public void Policy_RefusesAnotherActivation()
        {
            string relu = Weights().text.Replace("\"activation\":\"tanh\"", "\"activation\":\"relu\"");
            Assert.IsFalse(MlpPolicy.TryParse(relu, out MlpPolicy policy, out string error));
            Assert.IsNull(policy);
            StringAssert.Contains("activation", error);
            Assert.IsFalse(MlpPolicy.TryParse("{\"format\":", out _, out _), "malformed JSON");
        }

        [Test]
        public void Weights_AreTheSimulatorsExport()
        {
            string simulator = Path.GetFullPath(Path.Combine(Application.dataPath, "..", SimulatorWeights));
            Assert.IsTrue(File.Exists(simulator), simulator);
            Assert.AreEqual(File.ReadAllText(simulator), Weights().text, "Assets/Settings holds a copy of Tools/sim/weights");
        }

        private (ShipController ship, Broadside guns) Ship(string name, ShipSide side, float draft = Draft)
        {
            var type = ScriptableObject.CreateInstance<SO_ShipType>();
            type.SetHull(HalfLength, HalfBeam, draft, Freeboard);
            type.SetGuns(new[] { new Vector3(HalfBeam - 0.2f, 1f, -4f), new Vector3(HalfBeam - 0.2f, 1f, 0f), new Vector3(HalfBeam - 0.2f, 1f, 4f) },
                0.05f, 1f);
            _made.Add(type);
            var root = new GameObject(name);
            _made.Add(root);
            root.transform.position = Far;
            var hull = new GameObject("Hull");
            hull.layer = LayerMask.NameToLayer("Ship");
            hull.transform.SetParent(root.transform, false);
            BoxCollider box = hull.AddComponent<BoxCollider>();
            box.size = new Vector3(2f * HalfBeam, draft + Freeboard, 2f * HalfLength);
            HullContact contact = root.AddComponent<HullContact>();
            contact.Configure(type, box, 1 << LayerMask.NameToLayer("Ship"), 0.5f);
            ShipDamage damage = root.AddComponent<ShipDamage>();
            damage.Configure(contact);
            Broadside guns = root.AddComponent<Broadside>();
            guns.Configure(side, _gunnery, contact, damage, null, 3);
            ShipController ship = root.AddComponent<ShipController>();
            typeof(ShipController).GetField("_type", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(ship, type);
            return (ship, guns);
        }

        private static void Place(Component ship, Vector3 offset, float yawDeg) =>
            ship.transform.SetPositionAndRotation(Far + offset, Quaternion.Euler(0f, yawDeg, 0f));

        private LearnedHelm Helm(ShipController ship, Broadside guns)
        {
            LearnedHelm helm = ship.gameObject.AddComponent<LearnedHelm>();
            helm.Configure(ship, guns, Weights(), SearchRadius);
            Assert.IsTrue(helm.Ready, "the weights read");
            return helm;
        }

        private static void AssertObservation(float[] expected, float[] actual)
        {
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.AreEqual(expected[i], actual[i], ObservationTolerance, LearnedHelm.ObservationNames[i]);
            }
        }

        [Test]
        public void Observe_AtRest_TheEnemyAheadToStarboard()
        {
            // Both at rest, whole and loaded. The own ship heads +z (yaw 0), the enemy +x (yaw 90).
            // Default type: max speed 8 m/s; gunnery: range 90 m, reload 5 s.
            // range 50 / 90 = 0.555556; bearing 36.87 - 0 degrees: sin 0.6, cos 0.8 (to starboard);
            // heading 90 - 0 degrees: sin 1, cos 0.
            (ShipController own, Broadside ownGuns) = Ship("Own", ShipSide.Pirates);
            (ShipController enemy, _) = Ship("Enemy", ShipSide.Player);
            Place(own, Vector3.zero, 0f);
            Place(enemy, EnemyOffset, 90f);
            Physics.SyncTransforms();
            LearnedHelm helm = Helm(own, ownGuns);

            Assert.IsTrue(helm.FindEnemy(), "the enemy is within the search radius");
            helm.Observe();

            AssertObservation(new[] { 0f, 0f, 1f, 0f, 0f, 0f, 0f, 50f / 90f, 0.6f, 0.8f, 1f, 0f, 0f, 1f }, helm.Observation);
        }

        [Test]
        public void Observe_UnderWay_TheEnemyOnThePortBeam_ThePortSideFiring()
        {
            // The own ship ahead at throttle 1 and steering 0.5 for 0.1 s: speed MoveTowards(0, 8, 4 * 0.1) = 0.4 m/s,
            // 0.4 / 8 = 0.05; steering Lerp(0, 0.5, 6 * 0.1) = 0.3. The enemy astern at throttle -1 for 0.1 s:
            // MoveTowards(0, -8 * 0.3, 0.4) = -0.4 m/s, -0.05. Placed after: the own ship at yaw 36.87 + 90,
            // so the enemy (at 36.87 from +z) bears -90, dead on the port beam: sin -1, cos 0; the enemy at
            // yaw 90, heading 90 - 126.87 = -36.87: sin -0.6, cos 0.8. Range 50 / 90.
            // Own hull hit for 0.1: health 0.9; the enemy's for 0.25: 0.75.
            // One gun step of 0.01 s: the port side sees the enemy in its arc and starts a volley, its first
            // gun fires and its timer is the gap, 0.1 s: reload 0.1 / 5 = 0.02, firing 1. Starboard has no
            // target; its timer, -0.01, reads 0.
            // The same pair in the simulator (two sloops, max speed 8) gives the same 14 numbers to 1e-6:
            // [0.05, 0.3, 0.9, 0, 0, 0.02, 1, 0.555556, -1, 0, -0.6, 0.8, -0.05, 0.75].
            (ShipController own, Broadside ownGuns) = Ship("Own", ShipSide.Pirates);
            (ShipController enemy, Broadside enemyGuns) = Ship("Enemy", ShipSide.Player);
            Place(own, Vector3.zero, 0f);
            Place(enemy, EnemyOffset, 90f);
            own.SetInput(1f, 0.5f);
            own.Tick(0.1f);
            enemy.SetInput(-1f, 0f);
            enemy.Tick(0.1f);
            Place(own, Vector3.zero, EnemyDirectionDeg + 90f);
            Place(enemy, EnemyOffset, 90f);
            own.GetComponent<ShipDamage>().Hit(own.transform.position, 0.1f);
            enemyGuns.GetComponent<ShipDamage>().Hit(enemy.transform.position, 0.25f);
            Physics.SyncTransforms();
            ownGuns.Tick(0.01f);
            Assert.IsTrue(ownGuns.IsFiring(Battery.Port), "the port side fires");

            LearnedHelm helm = Helm(own, ownGuns);
            Assert.IsTrue(helm.FindEnemy());
            helm.Observe();

            AssertObservation(new[] { 0.05f, 0.3f, 0.9f, 0f, 0f, 0.02f, 1f, 50f / 90f, -1f, 0f, -0.6f, 0.8f, -0.05f, 0.75f }, helm.Observation);
        }

        [Test]
        public void Decide_SteersByTheNetwork_AndHoldsStillWithNoEnemy()
        {
            (ShipController own, Broadside ownGuns) = Ship("Own", ShipSide.Pirates);
            (ShipController enemy, Broadside enemyGuns) = Ship("Enemy", ShipSide.Player);
            Place(own, Vector3.zero, 0f);
            Place(enemy, EnemyOffset, 90f);
            Physics.SyncTransforms();
            LearnedHelm helm = Helm(own, ownGuns);
            Assert.IsTrue(MlpPolicy.TryParse(Weights().text, out MlpPolicy policy, out _));

            helm.Tick(1f / 30f);
            var action = new float[2];
            policy.Act(helm.Observation, action);
            Assert.AreSame(enemyGuns, helm.Enemy);
            Assert.AreEqual(action[0], helm.Throttle, 1e-6f);
            Assert.AreEqual(action[1], helm.Steering, 1e-6f);

            // The enemy on the same side: none to fight, so throttle 0 and the rudder amidships.
            enemyGuns.Configure(ShipSide.Pirates, _gunnery, enemy.GetComponent<HullContact>(), enemy.GetComponent<ShipDamage>(), null, 3);
            for (int i = 0; i < 3; i++)
            {
                helm.Tick(1f / 30f);
            }
            Assert.IsNull(helm.Enemy);
            Assert.AreEqual(0f, helm.Throttle);
            Assert.AreEqual(0f, helm.Steering);
        }

        private static void Sail(LearnedHelm helm, float seconds)
        {
            for (float t = 0f; t < seconds - 1e-4f; t += StepSeconds)
            {
                helm.Tick(StepSeconds);
            }
        }

        private static void Enemy(ShipController enemy, float metresAhead) => Place(enemy, new Vector3(0f, 0f, metresAhead), 90f);

        /// <summary>An own ship with a <see cref="CircleHelm"/> beside its helm, and an enemy sloop <paramref name="metres"/> ahead.</summary>
        private (LearnedHelm helm, CircleHelm circle, ShipController enemy, ShipDamage ownDamage) Switching(float metres)
        {
            (ShipController own, Broadside ownGuns) = Ship("Own", ShipSide.Pirates);
            (ShipController enemy, _) = Ship("Enemy", ShipSide.Player);
            Place(own, Vector3.zero, 0f);
            Enemy(enemy, metres);
            Physics.SyncTransforms();
            CircleHelm circle = own.gameObject.AddComponent<CircleHelm>();
            circle.Configure(own, Far + CircleCentre, CircleRadius, true, CircleThrottle);
            LearnedHelm helm = Helm(own, ownGuns);
            return (helm, circle, enemy, own.GetComponent<ShipDamage>());
        }

        [Test]
        public void Switch_NoEnemy_StaysIdle_TheCircleKeepsTheShip()
        {
            (LearnedHelm helm, CircleHelm circle, _, _) = Switching(2f * OutsideSearch);

            Sail(helm, 2f);

            Assert.IsFalse(helm.Engaged);
            Assert.IsTrue(circle.enabled, "the circle sails the ship");
            Assert.IsNull(helm.Enemy);
        }

        [Test]
        public void Switch_EnemyWithinEngageRange_TakesTheHelmFromTheCircle()
        {
            (LearnedHelm helm, CircleHelm circle, _, _) = Switching(EngageRange - JustInside);

            helm.Tick(StepSeconds);

            Assert.IsTrue(helm.Engaged);
            Assert.IsFalse(circle.enabled, "the circle is off while the helm fights");
            Assert.IsNotNull(helm.Enemy);
        }

        [Test]
        public void Switch_EnemyJustBeyondEngageRange_StaysIdle()
        {
            (LearnedHelm helm, CircleHelm circle, _, _) = Switching(EngageRange + JustInside);

            Sail(helm, 2f);

            Assert.IsFalse(helm.Engaged);
            Assert.IsTrue(circle.enabled);
            Assert.IsNotNull(helm.Enemy, "seen, but not near enough");
        }

        [Test]
        public void Switch_HitFromFartherWithAnEnemyInTheSearchRadius_TakesTheHelm()
        {
            (LearnedHelm helm, CircleHelm circle, _, ShipDamage damage) = Switching(LeaveRange);
            Sail(helm, 1f);
            Assert.IsFalse(helm.Engaged, "no hit yet");

            damage.Hit(damage.transform.position, LightBlow);
            Sail(helm, 1f);

            Assert.IsTrue(helm.Engaged);
            Assert.IsFalse(circle.enabled);
        }

        [Test]
        public void Switch_HitWithNoEnemyWithinTheSearchRadius_StaysIdle_AndTheHitIsNotKept()
        {
            (LearnedHelm helm, CircleHelm circle, ShipController enemy, ShipDamage damage) = Switching(OutsideSearch);
            Sail(helm, 1f);

            damage.Hit(damage.transform.position, LightBlow);
            Sail(helm, 1f);
            Assert.IsFalse(helm.Engaged, "a blow with no enemy near changes nothing");
            Assert.IsTrue(circle.enabled);

            Enemy(enemy, LeaveRange);
            Physics.SyncTransforms();
            Sail(helm, 1f);
            Assert.IsFalse(helm.Engaged, "the old blow does not engage it when an enemy comes");
        }

        [TestCase(LeaveRange + JustInside)]
        [TestCase(OutsideSearch)]
        public void Switch_EnemyBeyondTheLeaveRange_ReturnsTheShipToTheCircleAfterTheLeaveSeconds(float metres)
        {
            (LearnedHelm helm, CircleHelm circle, ShipController enemy, _) = Switching(EngageRange - JustInside);
            helm.Tick(StepSeconds);
            Assert.IsTrue(helm.Engaged);

            Enemy(enemy, metres);
            Physics.SyncTransforms();
            Sail(helm, LeaveSeconds - 2f * StepSeconds);
            Assert.IsTrue(helm.Engaged, "not yet");
            Assert.IsFalse(circle.enabled);

            Sail(helm, 4f * StepSeconds);
            Assert.IsFalse(helm.Engaged, "given back");
            Assert.IsTrue(circle.enabled, "the circle sails the ship again");
            Assert.AreEqual(0f, helm.Throttle);
            Assert.AreEqual(0f, helm.Steering);
        }

        [Test]
        public void Switch_EnemyWithinTheLeaveRange_KeepsTheHelm_AndEachReturnRestartsTheCount()
        {
            (LearnedHelm helm, CircleHelm circle, ShipController enemy, _) = Switching(EngageRange - JustInside);
            helm.Tick(StepSeconds);

            Enemy(enemy, LeaveRange - JustInside);
            Physics.SyncTransforms();
            Sail(helm, 3f * LeaveSeconds);
            Assert.IsTrue(helm.Engaged, "an enemy within the leave range, however long");

            Enemy(enemy, OutsideSearch);
            Physics.SyncTransforms();
            Sail(helm, 0.6f * LeaveSeconds);
            Enemy(enemy, LeaveRange - JustInside);
            Physics.SyncTransforms();
            Sail(helm, StepSeconds);
            Enemy(enemy, OutsideSearch);
            Physics.SyncTransforms();
            Sail(helm, 0.6f * LeaveSeconds);

            Assert.IsTrue(helm.Engaged, "two shorter spells away do not add up");
            Assert.IsFalse(circle.enabled);
        }

        [Test]
        public void Switch_NoCircleHelmBeside_IsAlwaysEngaged()
        {
            (ShipController own, Broadside ownGuns) = Ship("Own", ShipSide.Pirates);
            (ShipController enemy, _) = Ship("Enemy", ShipSide.Player);
            Place(own, Vector3.zero, 0f);
            Enemy(enemy, LeaveRange + JustInside);
            Physics.SyncTransforms();
            LearnedHelm helm = Helm(own, ownGuns);

            helm.Tick(StepSeconds);
            Assert.IsTrue(helm.Engaged, "it steers by the network at any range in its search radius");
            Assert.IsNotNull(helm.Enemy);

            Enemy(enemy, 2f * OutsideSearch);
            Physics.SyncTransforms();
            Sail(helm, 3f * LeaveSeconds);
            Assert.IsTrue(helm.Engaged, "and never gives the ship back");
            Assert.IsNull(helm.Enemy);
        }

        [System.Serializable]
        private sealed class ParityFile
        {
            public float gunneryRange;
            public ParityCase[] cases;
        }

        [System.Serializable]
        private sealed class ParityCase
        {
            public string name;
            public int observer;
            public ParityShip[] ships;
            public ParityFort[] forts;
            public float[] expected;
        }

        [System.Serializable]
        private sealed class ParityShip
        {
            public int side;
            public float x;
            public float z;
            public float yawDeg;
            public float draft;
        }

        [System.Serializable]
        private sealed class ParityFort
        {
            public float x;
            public float z;
            public float yawDeg;
            public float health;
        }

        private static ParityFile ReadParity()
        {
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ParityFixture));
            Assert.IsTrue(File.Exists(path), $"the simulator's observations are not at {path}: write them with {ParityCommand}");
            return JsonUtility.FromJson<ParityFile>(File.ReadAllText(path));
        }

        private static ShipSide SideOf(int side) => side == 0 ? ShipSide.Pirates : ShipSide.Player;

        /// <summary>A fort on the Fort layer at (<paramref name="x"/>, <paramref name="z"/>), its body behind its front, silenced when it has no health.</summary>
        private void MakeFort(SO_Fort settings, ParityFort spec)
        {
            var root = new GameObject("Fort");
            _made.Add(root);
            root.layer = LayerMask.NameToLayer("Fort");
            root.transform.SetPositionAndRotation(new Vector3(spec.x, 0f, spec.z), Quaternion.Euler(0f, spec.yawDeg, 0f));
            BoxCollider body = root.AddComponent<BoxCollider>();
            body.center = new Vector3(0f, FortBodyHeight * 0.5f, -FortBodyDepth * 0.5f);
            body.size = new Vector3(FortBodyWidth, FortBodyHeight, FortBodyDepth);
            Fort fort = root.AddComponent<Fort>();
            fort.Configure(ShipSide.Pirates, settings, _gunnery, body, null, null, ParityGunSeed);
            if (spec.health <= 0f)
            {
                fort.TakeBall(fort.Centre, SilencingBlow);
                Assert.IsTrue(fort.Silenced);
            }
        }

        [Test]
        public void Observe_OnTheWorldsGround_WithForts_IsTheSimulators_OnAllTheInputs()
        {
            ParityFile file = ReadParity();
            Assert.IsNotEmpty(file.cases);
            _gunnery.Set(file.gunneryRange, Arc, MuzzleSpeed, 0f, Gap, Reload, Look);
            // The project's settings, which the terrain export read.
            var worldSettings = AssetDatabase.LoadAssetAtPath<SO_WorldSettings>(WorldSettingsAsset);
            Assert.IsNotNull(worldSettings, WorldSettingsAsset);
            var world = new WorldGenerator(ParitySeed, worldSettings);
            var fortSettings = ScriptableObject.CreateInstance<SO_Fort>();
            fortSettings.Set(FortRange, FortArc, FortGunArc, FortGunGap, Reload, ForeignStrength, FortBallDamage,
                new[] { Vector3.zero }, FortAimHeight, FortBarHeight);
            _made.Add(fortSettings);

            var failures = new List<string>();
            foreach (ParityCase c in file.cases)
            {
                Assert.AreEqual(ObservationInputs, c.expected.Length, c.name);
                int before = _made.Count;
                var ships = new (ShipController ship, Broadside guns)[c.ships.Length];
                for (int i = 0; i < c.ships.Length; i++)
                {
                    ParityShip spec = c.ships[i];
                    ships[i] = Ship($"{c.name} {i}", SideOf(spec.side), spec.draft);
                    ships[i].ship.transform.SetPositionAndRotation(new Vector3(spec.x, 0f, spec.z), Quaternion.Euler(0f, spec.yawDeg, 0f));
                }
                foreach (ParityFort spec in c.forts)
                {
                    MakeFort(fortSettings, spec);
                }
                Physics.SyncTransforms();

                LearnedHelm helm = Helm(ships[c.observer].ship, ships[c.observer].guns);
                helm.UseGround(world);
                Assert.IsTrue(helm.FindEnemy(), c.name);
                helm.Observe();

                float worst = 0f;
                for (int i = 0; i < ObservationInputs; i++)
                {
                    float diff = Mathf.Abs(c.expected[i] - helm.Observation[i]);
                    worst = Mathf.Max(worst, diff);
                    if (diff > ObservationTolerance)
                    {
                        failures.Add($"{c.name}: {LearnedHelm.ObservationNames[i]} is {helm.Observation[i]}, the simulator's {c.expected[i]}");
                    }
                }
                Debug.Log($"LearnedHelmTests: parity '{c.name}' worst difference {worst:E2}");

                // The next case starts from an empty world: its forts and ships go.
                for (int i = _made.Count - 1; i >= before; i--)
                {
                    Object.DestroyImmediate(_made[i]);
                    _made.RemoveAt(i);
                }
            }
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        [Test]
        public void Observe_WithNoGround_ReadsEveryRayClear_AndWithNoFort_ReadsNoneSeen()
        {
            (ShipController own, Broadside ownGuns) = Ship("Own", ShipSide.Pirates);
            (ShipController enemy, _) = Ship("Enemy", ShipSide.Player);
            Place(own, Vector3.zero, 0f);
            Place(enemy, EnemyOffset, 90f);
            Physics.SyncTransforms();
            LearnedHelm helm = Helm(own, ownGuns);

            Assert.IsTrue(helm.FindEnemy());
            helm.Observe();

            AssertObservation(new[] { 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 0f, 0f, 0f }, helm.Observation[14..]);
        }

        [Test]
        public void Helm_RefusesTheFourteenInputWeightsOfV2()
        {
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", V2Weights));
            Assert.IsTrue(File.Exists(path), path);
            (ShipController own, Broadside ownGuns) = Ship("Own", ShipSide.Pirates);
            LearnedHelm helm = own.gameObject.AddComponent<LearnedHelm>();
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("LearnedHelm: .* takes 14 inputs"));
            helm.Configure(own, ownGuns, new TextAsset(File.ReadAllText(path)), SearchRadius);
            Assert.IsFalse(helm.Ready);
        }
    }
}
