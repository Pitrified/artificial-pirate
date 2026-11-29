namespace Game.Tests.EditMode
{
    using System.Collections.Generic;
    using NUnit.Framework;
    using UnityEngine;
    using Game.Gameplay;

    /// <summary>
    /// <see cref="Fort"/> with forts and ships built in code on the Fort and Ship layers, far from
    /// anything a scene left loaded: a fort bears on a ship of another side within its range and its
    /// arc out to sea, not beyond the range or behind it, never on its own side, on the nearest; its
    /// guns fire one at a time a gap apart, each reloading, only those whose own arc holds the target,
    /// and its balls take its damage over a ship's strength. A ship's broadside bears on a fort and its balls take their damage over the fort's
    /// strength. At no health the fort is silenced: no more shots, its barrels back at rest, smoke;
    /// restored, it is whole and firing. A fort's ball passes through its own body.
    /// </summary>
    public sealed class FortTests
    {
        private const float Range = 120f;
        private const float Arc = 90f;
        private const float GunArc = 45f;
        private const float GunGap = 1f;
        private const float Reload = 5f;
        private const float Strength = 2f;
        private const float FortBallDamage = 0.06f;
        private const float AimHeight = 5f;
        private const float BarHeight = 16f;
        private const float BodyWidth = 30f;
        private const float BodyDepth = 28f;
        private const float BodyHeight = 10f;
        private const float GunHeight = 9.85f;
        private const float Trunnions = 1f;
        private const float ShipRange = 90f;
        private const float ShipArc = 20f;
        private const float Speed = 60f;
        private const float VolleyGap = 0.1f;
        private const float ShipReload = 5f;
        private const float Look = 0.25f;
        private const float ShipBallDamage = 0.05f;
        private const float HalfLength = 10f;
        private const float HalfBeam = 3f;
        private const float Draft = 2f;
        private const float Freeboard = 2f;
        private const float Step = 1f / 60f;
        private static readonly Vector3 Far = new Vector3(-3000f, 0f, -3000f);
        private static readonly Vector3[] Guns =
        {
            new Vector3(-4f, GunHeight, -2f), new Vector3(0f, GunHeight, -1f), new Vector3(4f, GunHeight, -2f),
        };
        private static readonly float[] GunBearings = { -30f, 0f, 30f };

        private readonly List<Object> _made = new List<Object>();
        private LayerMask _targets;
        private SO_Gunnery _gunnery;
        private SO_Fort _settings;
        private Cannonballs _balls;
        private CombatEffects _effects;
        private ParticleSystem _smoke;

        [SetUp]
        public void SetUp()
        {
            _targets = (1 << LayerMask.NameToLayer("Ship")) | (1 << LayerMask.NameToLayer("Fort"));
            _gunnery = ScriptableObject.CreateInstance<SO_Gunnery>();
            _gunnery.Set(ShipRange, ShipArc, Speed, 0f, VolleyGap, ShipReload, Look);
            _made.Add(_gunnery);
            _settings = ScriptableObject.CreateInstance<SO_Fort>();
            _settings.Set(Range, Arc, GunArc, GunGap, Reload, Strength, FortBallDamage, Guns, AimHeight, BarHeight);
            _made.Add(_settings);
            _balls = Make("Cannonballs").AddComponent<Cannonballs>();
            _balls.Configure(null, _targets, 16);
            _smoke = Smoke();
            _effects = Make("Effects").AddComponent<CombatEffects>();
            _effects.Configure(_balls, null, _smoke, null, null, null);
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

        private GameObject Make(string name)
        {
            var go = new GameObject(name);
            _made.Add(go);
            return go;
        }

        private ParticleSystem Smoke()
        {
            ParticleSystem system = Make("Smoke").AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 1000;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            system.Simulate(0f, true, true, false); // a system that has never stepped drops what is emitted into it
            return system;
        }

        private int SmokeCount()
        {
            _smoke.Simulate(1e-4f, true, false, false);
            return _smoke.particleCount;
        }

        /// <summary>A fort at <paramref name="offset"/> from <see cref="Far"/>, facing <paramref name="yawDeg"/>, its body behind its front.</summary>
        private Fort Fort(ShipSide side, Vector3 offset, float yawDeg = 0f, bool barrels = false)
        {
            GameObject root = Make("Fort");
            root.layer = LayerMask.NameToLayer("Fort");
            root.transform.SetPositionAndRotation(Far + offset, Quaternion.Euler(0f, yawDeg, 0f));
            BoxCollider body = root.AddComponent<BoxCollider>();
            body.center = new Vector3(0f, BodyHeight * 0.5f, -BodyDepth * 0.5f);
            body.size = new Vector3(BodyWidth, BodyHeight, BodyDepth);
            Fort fort = root.AddComponent<Fort>();
            fort.Configure(side, _settings, _gunnery, body, _balls, _effects, 3, barrels ? Barrels(root.transform) : null);
            Physics.SyncTransforms();
            return fort;
        }

        /// <summary>A barrel for each gun, bearing at rest as <see cref="GunBearings"/>, turning about a point <see cref="Trunnions"/> behind its mouth.</summary>
        private static Transform[] Barrels(Transform fort)
        {
            var barrels = new Transform[Guns.Length];
            for (int i = 0; i < Guns.Length; i++)
            {
                barrels[i] = new GameObject($"FortGun{i}").transform;
                barrels[i].SetParent(fort, false);
                barrels[i].localPosition = Guns[i] - Quaternion.Euler(0f, GunBearings[i], 0f) * Vector3.forward * Trunnions;
            }
            return barrels;
        }

        private Broadside Ship(ShipSide side, Vector3 offset, float yawDeg = 0f)
        {
            var type = ScriptableObject.CreateInstance<SO_ShipType>();
            type.SetHull(HalfLength, HalfBeam, Draft, Freeboard);
            type.SetGuns(new[] { new Vector3(HalfBeam - 0.2f, 1f, -4f), new Vector3(HalfBeam - 0.2f, 1f, 0f), new Vector3(HalfBeam - 0.2f, 1f, 4f) },
                ShipBallDamage, 1f);
            _made.Add(type);
            GameObject root = Make($"Ship{side}");
            root.transform.SetPositionAndRotation(Far + offset, Quaternion.Euler(0f, yawDeg, 0f));
            var hull = new GameObject("Hull") { layer = LayerMask.NameToLayer("Ship") };
            hull.transform.SetParent(root.transform, false);
            BoxCollider box = hull.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, (Freeboard - Draft) / 2f, 0f);
            box.size = new Vector3(2f * HalfBeam, Draft + Freeboard, 2f * HalfLength);
            HullContact contact = root.AddComponent<HullContact>();
            contact.Configure(type, box, 1 << LayerMask.NameToLayer("Ship"), 0.5f);
            ShipDamage damage = root.AddComponent<ShipDamage>();
            damage.Configure(contact);
            Broadside broadside = root.AddComponent<Broadside>();
            broadside.Configure(side, _gunnery, contact, damage, _balls, 7);
            Physics.SyncTransforms();
            return broadside;
        }

        private static float Health(Broadside ship) => ship.GetComponent<ShipDamage>().Health;

        private void Run(float seconds, Fort fort, Broadside ship = null)
        {
            for (float t = 0f; t < seconds; t += Step)
            {
                if (fort != null)
                {
                    fort.Tick(Step);
                }
                if (ship != null)
                {
                    ship.Tick(Step);
                }
                _balls.Tick(Step);
            }
        }

        [Test]
        public void InArc_OutToSeaWithinRange_NotBeyondItOrBehind()
        {
            Fort fort = Fort(ShipSide.Pirates, Vector3.zero);
            Broadside ahead = Ship(ShipSide.Player, Vector3.forward * 100f);
            Broadside wide = Ship(ShipSide.Player, Quaternion.Euler(0f, Arc - 5f, 0f) * Vector3.forward * 60f);
            Broadside beyond = Ship(ShipSide.Player, Vector3.forward * (Range + 10f));
            Broadside behind = Ship(ShipSide.Player, Quaternion.Euler(0f, Arc + 30f, 0f) * Vector3.forward * 60f);

            Assert.IsTrue(fort.InArc(ahead));
            Assert.IsTrue(fort.InArc(wide));
            Assert.IsFalse(fort.InArc(beyond));
            Assert.IsFalse(fort.InArc(behind));
        }

        [Test]
        public void Look_TargetsTheNearestOfAnotherSide_NeverItsOwn()
        {
            Fort fort = Fort(ShipSide.Pirates, Vector3.zero);
            Ship(ShipSide.Pirates, Vector3.forward * 40f);
            Broadside near = Ship(ShipSide.Player, new Vector3(30f, 0f, 70f));
            Ship(ShipSide.Player, new Vector3(-20f, 0f, 110f));

            fort.Tick(Step);

            Assert.AreSame(near, fort.Target);
        }

        [Test]
        public void Look_NothingBeyondRangeOrBehind()
        {
            Fort fort = Fort(ShipSide.Pirates, Vector3.zero);
            Ship(ShipSide.Player, Vector3.forward * (Range + 10f));
            Ship(ShipSide.Player, Vector3.back * 60f);
            var launches = 0;
            _balls.Launched += (muzzle, direction) => launches++;

            Run(1f, fort);

            Assert.IsNull(fort.Target);
            Assert.AreEqual(0, launches);
        }

        [Test]
        public void Guns_FireOneAtATimeAGapApart_EachReloading()
        {
            Fort fort = Fort(ShipSide.Pirates, Vector3.zero);
            Ship(ShipSide.Player, Vector3.forward * 80f, 90f);
            var times = new List<float>();
            var muzzles = new List<Vector3>();
            float now = 0f;
            _balls.Launched += (muzzle, direction) =>
            {
                times.Add(now);
                muzzles.Add(fort.transform.InverseTransformPoint(muzzle));
            };

            for (; now < Reload - Step; now += Step)
            {
                fort.Tick(Step);
            }
            Assert.AreEqual(Guns.Length, times.Count, "each gun once, then none loaded");
            for (int i = 1; i < Guns.Length; i++)
            {
                Assert.AreEqual(GunGap, times[i] - times[i - 1], Step + 1e-4f);
            }
            for (int i = 0; i < Guns.Length; i++)
            {
                Assert.That(Vector3.Distance(Guns[i], muzzles[i]), Is.LessThan(1e-3f), $"gun {i} from its mouth");
            }

            for (; now < Reload + 2f * Step; now += Step)
            {
                fort.Tick(Step);
            }
            Assert.AreEqual(Guns.Length + 1, times.Count, "the first gun again once reloaded");
            Assert.AreEqual(Reload, times[Guns.Length] - times[0], Step + 1e-4f);
        }

        [Test]
        public void Guns_FarToOneSide_OnlyThoseThatBearThereFire_TheOthersAtRest()
        {
            Fort fort = Fort(ShipSide.Pirates, Vector3.zero, barrels: true);
            Ship(ShipSide.Player, Quaternion.Euler(0f, 70f, 0f) * Vector3.forward * 80f);
            Transform right = fort.transform.Find("FortGun2");
            Transform left = fort.transform.Find("FortGun0");
            Transform middle = fort.transform.Find("FortGun1");
            var muzzles = new List<Vector3>();
            _balls.Launched += (muzzle, direction) => muzzles.Add(muzzle);

            Run(Reload + 2f * GunGap, fort);

            Assert.AreEqual(2, muzzles.Count, "the right-hand gun, then again once reloaded");
            foreach (Vector3 muzzle in muzzles)
            {
                Vector3 local = fort.transform.InverseTransformPoint(muzzle);
                int nearest = 0;
                for (int i = 1; i < Guns.Length; i++)
                {
                    if (Vector3.Distance(Guns[i], local) < Vector3.Distance(Guns[nearest], local))
                    {
                        nearest = i;
                    }
                }
                Assert.AreEqual(2, nearest, "from the right-hand gun");
            }
            Assert.That(Quaternion.Angle(Quaternion.identity, right.localRotation), Is.GreaterThan(1f), "the right-hand gun turned toward it");
            Assert.AreEqual(Quaternion.identity, left.localRotation, "the left-hand gun at rest");
            Assert.AreEqual(Quaternion.identity, middle.localRotation, "the middle gun at rest");
        }

        [Test]
        public void Ball_FromAFort_StrikesTheShip_ForTheFortsDamageOverItsStrength()
        {
            Fort fort = Fort(ShipSide.Pirates, Vector3.zero, barrels: true);
            Broadside ship = Ship(ShipSide.Player, Vector3.forward * 70f, 90f);
            var struck = 0;
            _balls.HitHull += (point, normal) => struck++;

            Run(2f * GunGap + 2f, fort);

            Assert.AreEqual(Guns.Length, struck, "every gun's ball struck");
            Assert.AreEqual(1f - Guns.Length * FortBallDamage, Health(ship), 1e-4f);
            Assert.AreEqual(1f, fort.Health, "its own body, which the balls start inside, untouched");
        }

        [Test]
        public void Broadside_BearsOnAFortOfAnotherSide_ItsBallsTakeTheirDamageOverTheFortsStrength()
        {
            Broadside ship = Ship(ShipSide.Player, Vector3.zero);
            Fort fort = Fort(ShipSide.Pirates, Vector3.right * 50f, -90f);
            var struck = 0;
            _balls.HitHull += (point, normal) => struck++;

            ship.Tick(Step);
            Assert.AreSame(fort, ship.TargetOf(Battery.Starboard));

            Run(3f * VolleyGap + 2f, null, ship);

            Assert.AreEqual(3, struck, "the volley's three balls struck the fort");
            Assert.AreEqual(1f - 3f * ShipBallDamage / Strength, fort.Health, 1e-4f);
        }

        [Test]
        public void Silenced_AtNoHealth_StopsFiringAndSmokes_RestoredItFiresAgain()
        {
            Fort fort = Fort(ShipSide.Pirates, Vector3.zero, barrels: true);
            Broadside ship = Ship(ShipSide.Player, Vector3.forward * 80f, 90f);
            Transform barrel = fort.transform.Find("FortGun0");
            var launches = 0;
            _balls.Launched += (muzzle, direction) => launches++;

            Run(1f, fort);
            Assert.That(launches, Is.GreaterThan(0));
            Assert.AreNotEqual(Quaternion.identity, barrel.localRotation, "turned toward the ship");

            fort.TakeBall(fort.Centre, FortBallDamage * Strength * 100f);
            Assert.AreEqual(0f, fort.Health);
            Assert.IsTrue(fort.Silenced);
            Assert.IsFalse(((IGunTarget)fort).CanFight);
            int before = launches;
            Run(Reload + 5f, fort);
            Assert.AreEqual(before, launches, "no more shots");
            Assert.That(SmokeCount(), Is.GreaterThan(0), "smoke sent up");
            Assert.That(Quaternion.Angle(Quaternion.identity, barrel.localRotation), Is.LessThan(0.1f), "the barrels eased back");

            ship.Tick(Step);
            Assert.IsNull(ship.TargetOf(Battery.Starboard), "a silenced fort on its beam is not fought");

            fort.Restore();
            Assert.AreEqual(1f, fort.Health);
            Run(Step, fort);
            Assert.AreEqual(before + 1, launches, "whole and firing");
        }

        [Test]
        public void Ball_FromAFort_PassesThroughItsOwnBody()
        {
            Fort fort = Fort(ShipSide.Pirates, Vector3.zero);
            var struck = 0;
            _balls.HitHull += (point, normal) => struck++;
            Vector3 behind = fort.transform.TransformPoint(new Vector3(0f, AimHeight, -BodyDepth - 5f));

            _balls.Launch(behind, fort.transform.forward * Speed, fort);
            for (float t = 0f; t < 1f; t += Step)
            {
                _balls.Tick(Step);
            }

            Assert.AreEqual(0, struck);
            Assert.AreEqual(1f, fort.Health);
        }
    }
}
