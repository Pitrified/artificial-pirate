namespace Game.Tests.EditMode
{
    using System.Collections.Generic;
    using System.Globalization;
    using System.Text;
    using NUnit.Framework;
    using UnityEditor;
    using UnityEngine;
    using Game.Gameplay;
    using Game.Gameplay.Water;

    /// <summary>
    /// The guns' aim at a ship that heaves and settles with the sea, with the game's own brig, sloop,
    /// gunnery and water settings, ships built in code on the Ship layer far from anything a scene left
    /// loaded and each on a <see cref="WaveRider"/>, the water's clock pinned and moved with the steps.
    /// The brig fires one volley from the beam of a sloop whole (health 1) or damaged (health 0.3),
    /// from a fresh battery, over 16 sea states across the long wave's period, at two distances;
    /// the table of launched balls, hull hits and balls lost (launched less hits; a ball that meets the water short of the hull can still strike it), with the aim point's height
    /// and the water at the sloop's near side as the first gun fires, is written to the test output.
    /// A damaged ship must take at least 90% of a whole one's hits over the sea states, and no volley
    /// at it may lose more than half its balls: it does not while the aim point goes down with the hull.
    /// </summary>
    public sealed class AimAboveWaterTests
    {
        private const string BrigPath = "Assets/Settings/SO_Ship_Brig.asset";
        private const string SloopPath = "Assets/Settings/SO_Ship_Sloop.asset";
        private const string GunneryPath = "Assets/Settings/SO_Gunnery.asset";
        private const string WaterPath = "Assets/Settings/SO_WaterSettings.asset";

        private const int SeaStates = 16;
        private const float SeaStateStep = 0.32f;
        private const float WholeHealth = 1f;
        private const float DamagedHealth = 0.3f;
        private const float Step = 1f / 60f;
        private const float RiderSettleSeconds = 2f;
        private const float VolleySeconds = 4f;
        private const float RiderResponse = 4f;
        private const float DamageSlack = 0.9f;
        private const float MostLostShare = 0.5f;
        private const float StrongHull = 1000f;
        private const int PoolSize = 32;
        private const int Seed = 7;
        private const float Tolerance = 1e-4f;
        private static readonly Vector3 Far = new Vector3(3000f, 0f, 3000f);

        private readonly List<Object> _made = new List<Object>();
        private LayerMask _ships;
        private SO_ShipType _brig;
        private SO_ShipType _strongSloop;
        private SO_Gunnery _gunnery;
        private SO_WaterSettings _settings;
        private WaterSurface _water;

        /// <summary>One ship built in code.</summary>
        private sealed class Vessel
        {
            public GameObject Root;
            public Transform Hull;
            public SO_ShipType Type;
            public ShipDamage Damage;
            public WaveRider Rider;
            public Broadside Broadside;
        }

        /// <summary>What one volley did.</summary>
        private sealed class Volley
        {
            public int Launched;
            public int Hits;
            public int Lost;
            public float AimY;
            public float NearWater;
            public bool Fired;
            public readonly List<float> SplashShort = new List<float>();
        }

        [SetUp]
        public void SetUp()
        {
            _ships = 1 << LayerMask.NameToLayer("Ship");
            _gunnery = Load<SO_Gunnery>(GunneryPath);
            _settings = Load<SO_WaterSettings>(WaterPath);
            SO_ShipType sloop = Load<SO_ShipType>(SloopPath);
            _strongSloop = Object.Instantiate(sloop);
            _made.Add(_strongSloop);
            var guns = new Vector3[sloop.GunCount(Battery.Starboard)];
            for (int i = 0; i < guns.Length; i++)
            {
                guns[i] = sloop.Gun(Battery.Starboard, i);
            }
            // A sloop that takes the volley's balls without sinking, so the aim is measured on the health set.
            _strongSloop.SetGuns(guns, sloop.BallDamage, StrongHull);
            _brig = Load<SO_ShipType>(BrigPath);

            var waterObject = new GameObject("TestWater");
            _made.Add(waterObject);
            _water = waterObject.AddComponent<WaterSurface>();
            _water.UseSettings(_settings);
            _water.PinClock(0f);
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

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.IsNotNull(asset, $"{path} must exist");
            return asset;
        }

        private Vessel Ship(string name, SO_ShipType type, ShipSide side, Vector3 offset, Cannonballs balls, List<Object> own)
        {
            var root = new GameObject(name);
            own.Add(root);
            root.transform.SetPositionAndRotation(Far + offset, Quaternion.identity);
            var hull = new GameObject("Hull");
            hull.layer = LayerMask.NameToLayer("Ship");
            hull.transform.SetParent(root.transform, false);
            BoxCollider box = hull.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, (type.Freeboard - type.Draft) / 2f, 0f);
            box.size = new Vector3(2f * type.HalfBeam, type.Draft + type.Freeboard, 2f * type.HalfLength);
            HullContact contact = root.AddComponent<HullContact>();
            contact.Configure(type, box, _ships, 0.5f);
            ShipDamage damage = root.AddComponent<ShipDamage>();
            damage.Configure(contact);
            Broadside broadside = root.AddComponent<Broadside>();
            broadside.Configure(side, _gunnery, contact, damage, balls, Seed);
            WaveRider rider = root.AddComponent<WaveRider>();
            rider.Configure(_water, hull.transform, type, RiderResponse, damage);
            return new Vessel { Root = root, Hull = hull.transform, Type = type, Damage = damage, Rider = rider, Broadside = broadside };
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>One volley of the brig at the sloop <paramref name="distance"/> off its starboard beam, on a sea whose clock starts at <paramref name="start"/>.</summary>
        private Volley Fire(float health, float distance, float start)
        {
            var own = new List<Object>();
            try
            {
                _water.PinClock(start);
                var ballsObject = new GameObject("Cannonballs");
                own.Add(ballsObject);
                Cannonballs balls = ballsObject.AddComponent<Cannonballs>();
                balls.Configure(_water, _ships, PoolSize);
                Vessel brig = Ship("Brig", _brig, ShipSide.Player, Vector3.zero, balls, own);
                Vessel sloop = Ship("Sloop", _strongSloop, ShipSide.Pirates, Vector3.right * distance, balls, own);
                // The blow lands on the sloop's side toward the brig, so it lists that side down.
                sloop.Damage.Hit(sloop.Hull.TransformPoint(new Vector3(-sloop.Type.HalfBeam, 0f, 0f)), WholeHealth - health);
                Assert.AreEqual(health, sloop.Damage.Health, Tolerance, "the sloop's health as set");

                Vector3 toBrig = Flat(brig.Root.transform.position - sloop.Root.transform.position).normalized;
                Vector3 near = Flat(sloop.Root.transform.position) + toBrig * sloop.Type.HalfBeam;
                var volley = new Volley();
                balls.Launched += (muzzle, direction) =>
                {
                    volley.Launched++;
                    if (volley.Launched == 1)
                    {
                        volley.AimY = sloop.Broadside.AimPoint(0f, brig.Root.transform.position, 0f).y;
                        volley.NearWater = _water.HeightAt(near);
                    }
                };
                balls.HitHull += (point, normal) => volley.Hits++;
                // A splash is not a lost ball: a ball that meets the water short of the hull can still strike it.
                balls.HitWater += point => volley.SplashShort.Add(Vector3.Dot(Flat(point) - near, toBrig));
                brig.Broadside.VolleyFired += battery => volley.Fired = true;

                float elapsed = 0f;
                for (; elapsed < RiderSettleSeconds; elapsed += Step)
                {
                    Ride(start + elapsed, brig, sloop);
                }
                for (float fired = 0f; fired < VolleySeconds; fired += Step, elapsed += Step)
                {
                    Ride(start + elapsed, brig, sloop);
                    brig.Broadside.Tick(Step);
                    balls.Tick(Step);
                    if (volley.Fired && !brig.Broadside.IsFiring(Battery.Starboard) && balls.Flying == 0)
                    {
                        break;
                    }
                }
                volley.Lost = volley.Launched - volley.Hits;
                return volley;
            }
            finally
            {
                foreach (Object made in own)
                {
                    Object.DestroyImmediate(made);
                }
            }
        }

        /// <summary>Pins the water's clock at <paramref name="time"/> and settles both hulls on it.</summary>
        private void Ride(float time, Vessel brig, Vessel sloop)
        {
            _water.PinClock(time);
            brig.Rider.Tick(Step);
            sloop.Rider.Tick(Step);
            Physics.SyncTransforms();
        }

        private List<Volley> Sweep(float health, float distance)
        {
            var volleys = new List<Volley>();
            for (int i = 0; i < SeaStates; i++)
            {
                volleys.Add(Fire(health, distance, i * SeaStateStep));
            }
            return volleys;
        }

        private static string Table(string name, List<Volley> volleys)
        {
            var text = new StringBuilder();
            CultureInfo c = CultureInfo.InvariantCulture;
            text.AppendLine(name);
            text.AppendLine("  state  launched  hits  lost  aimY   nearWater  aim-water  splashes(m, toward the brig)");
            int launched = 0;
            int hits = 0;
            int lost = 0;
            for (int i = 0; i < volleys.Count; i++)
            {
                Volley v = volleys[i];
                launched += v.Launched;
                hits += v.Hits;
                lost += v.Lost;
                string shorts = string.Join(" ", v.SplashShort.ConvertAll(s => s.ToString("0.0", c)));
                text.AppendLine(string.Format(c, "  {0,5}  {1,8}  {2,4}  {3,4}  {4,5:0.00}  {5,9:0.00}  {6,9:0.00}  {7}",
                    i, v.Launched, v.Hits, v.Lost, v.AimY, v.NearWater, v.AimY - v.NearWater, shorts));
            }
            text.AppendLine(string.Format(c, "  total  {0,8}  {1,4}  {2,4}", launched, hits, lost));
            return text.ToString();
        }

        private static int Hits(List<Volley> volleys)
        {
            int hits = 0;
            foreach (Volley v in volleys)
            {
                hits += v.Hits;
            }
            return hits;
        }

        [TestCase(40f)]
        [TestCase(80f)]
        public void WholeSloop_TakesVolleys_OverEverySeaState(float distance)
        {
            List<Volley> whole = Sweep(WholeHealth, distance);
            List<Volley> damaged = Sweep(DamagedHealth, distance);
            TestContext.WriteLine(Table($"sloop at {distance} m, health {WholeHealth}", whole));
            TestContext.WriteLine(Table($"sloop at {distance} m, health {DamagedHealth}", damaged));

            for (int i = 0; i < whole.Count; i++)
            {
                Assert.That(whole[i].Launched, Is.GreaterThan(0), $"sea state {i}: the brig fired");
            }
            Assert.That(Hits(whole), Is.GreaterThan(0), "a whole sloop is hit");
        }

        [TestCase(40f)]
        [TestCase(80f)]
        public void DamagedSloop_TakesAsManyBalls_AsAWholeOne(float distance)
        {
            List<Volley> whole = Sweep(WholeHealth, distance);
            List<Volley> damaged = Sweep(DamagedHealth, distance);
            TestContext.WriteLine(Table($"sloop at {distance} m, health {WholeHealth}", whole));
            TestContext.WriteLine(Table($"sloop at {distance} m, health {DamagedHealth}", damaged));

            Assert.That(Hits(whole), Is.GreaterThan(0), "a whole sloop is hit");
            var failures = new List<string>();
            if (Hits(damaged) < DamageSlack * Hits(whole))
            {
                failures.Add($"the damaged sloop took {Hits(damaged)} hits over the sea states, a whole one {Hits(whole)}");
            }
            for (int i = 0; i < damaged.Count; i++)
            {
                if (damaged[i].Lost > MostLostShare * damaged[i].Launched)
                {
                    failures.Add($"sea state {i}: {damaged[i].Lost} of {damaged[i].Launched} balls lost");
                }
            }
            Assert.IsEmpty(failures, string.Join("; ", failures));
        }
    }
}
