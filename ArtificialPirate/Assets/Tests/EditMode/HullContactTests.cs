namespace Game.Tests.EditMode
{
    using System.Collections.Generic;
    using System.Reflection;
    using NUnit.Framework;
    using UnityEngine;
    using Game.Gameplay;
    using Game.Gameplay.World;

    /// <summary>
    /// <see cref="HullContact"/> with hulls built in code on the Ship layer: a ram is shared by mass
    /// and both hulls end apart, a hull that cannot move stops it, a glancing touch and backing away
    /// keep their speed, a crate on another layer is ignored, and a drift fades to rest. Against the
    /// world's start island, a ship is aground where its leading end is over ground shallower than
    /// its draft, and one sailed at the island stops short of it.
    /// </summary>
    public sealed class HullContactTests
    {
        private const float HalfLength = 10f;
        private const float HalfBeam = 3f;
        private const float Draft = 2.4f;
        private const float Freeboard = 1.5f;
        private const float DriftDamping = 0.5f;
        private const float Overlap = 0.5f;
        private const float Speed = 6f;
        private const float Tolerance = 1e-3f;
        private const float PierMiss = 3f; // metres past the pier's end

        private readonly List<Object> _made = new List<Object>();
        private LayerMask _ships;

        [SetUp]
        public void SetUp()
        {
            int layer = LayerMask.NameToLayer("Ship");
            Assert.That(layer, Is.GreaterThanOrEqualTo(0), "the project has a Ship layer");
            _ships = 1 << layer;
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

        private SO_ShipType Type(float scale)
        {
            var type = ScriptableObject.CreateInstance<SO_ShipType>();
            type.SetHull(HalfLength * scale, HalfBeam * scale, Draft * scale, Freeboard * scale);
            _made.Add(type);
            return type;
        }

        private BoxCollider Hull(string name, SO_ShipType type, Vector3 position, int layer)
        {
            var root = new GameObject(name);
            _made.Add(root);
            root.transform.position = position;
            var hull = new GameObject("Hull");
            hull.layer = layer;
            hull.transform.SetParent(root.transform, false);
            hull.transform.localScale = new Vector3(2f * type.HalfBeam, type.Draft + type.Freeboard, 2f * type.HalfLength);
            return hull.AddComponent<BoxCollider>();
        }

        private HullContact Ship(string name, SO_ShipType type, Vector3 position)
        {
            BoxCollider hull = Hull(name, type, position, LayerMask.NameToLayer("Ship"));
            HullContact contact = hull.transform.parent.gameObject.AddComponent<HullContact>();
            contact.Configure(type, hull, _ships, DriftDamping);
            return contact;
        }

        /// <summary>The rammer's bow overlaps the other's stern by <see cref="Overlap"/>, both heading +z.</summary>
        private (HullContact rammer, HullContact rammed) Astern(float rammedScale)
        {
            SO_ShipType rammerType = Type(1f);
            SO_ShipType rammedType = Type(rammedScale);
            HullContact rammer = Ship("Rammer", rammerType, Vector3.zero);
            float gap = rammerType.HalfLength + rammedType.HalfLength - Overlap;
            HullContact rammed = Ship("Rammed", rammedType, new Vector3(0f, 0f, gap));
            Physics.SyncTransforms();
            return (rammer, rammed);
        }

        private static float Gap(HullContact a, HullContact b)
        {
            return Mathf.Abs(b.transform.position.z - a.transform.position.z);
        }

        [Test]
        public void Ram_EqualShips_ShareTheSpeedAndEndApart()
        {
            (HullContact rammer, HullContact rammed) = Astern(1f);
            float touching = Gap(rammer, rammed) + Overlap;

            Vector3 velocity = rammer.Collide(Vector3.forward * Speed);

            Assert.That(velocity.z, Is.EqualTo(Speed / 2f).Within(Tolerance));
            Assert.That(rammed.Drift.z, Is.EqualTo(Speed / 2f).Within(Tolerance));
            Assert.That(Gap(rammer, rammed), Is.EqualTo(touching).Within(Tolerance));
        }

        [Test]
        public void Ram_HeavierShip_IsPushedLessAndSlowsTheRammerMore()
        {
            (HullContact rammer, HullContact rammed) = Astern(2f);
            Assert.That(rammed.Mass, Is.GreaterThan(rammer.Mass));

            Vector3 velocity = rammer.Collide(Vector3.forward * Speed);

            float shared = Speed * rammer.Mass / (rammer.Mass + rammed.Mass);
            Assert.That(velocity.z, Is.EqualTo(shared).Within(Tolerance));
            Assert.That(rammed.Drift.z, Is.EqualTo(shared).Within(Tolerance));
            Assert.That(shared, Is.LessThan(Speed / 2f));
        }

        [Test]
        public void Ram_HullThatCannotMove_StopsTheRammer()
        {
            SO_ShipType type = Type(1f);
            HullContact rammer = Ship("Rammer", type, Vector3.zero);
            Hull("Rock", type, new Vector3(0f, 0f, 2f * HalfLength - Overlap), LayerMask.NameToLayer("Ship"));
            Physics.SyncTransforms();

            Vector3 velocity = rammer.Collide(Vector3.forward * Speed);

            Assert.That(velocity.z, Is.EqualTo(0f).Within(Tolerance));
        }

        [Test]
        public void Collide_BackingAway_KeepsItsSpeedAndPushesNothing()
        {
            (HullContact rammer, HullContact rammed) = Astern(1f);

            Vector3 velocity = rammer.Collide(Vector3.back * Speed);

            Assert.That(velocity.z, Is.EqualTo(-Speed).Within(Tolerance));
            Assert.That(rammed.Drift, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void Collide_AlongTheOtherSide_SlidesAtFullSpeed()
        {
            SO_ShipType type = Type(1f);
            HullContact ship = Ship("Ship", type, Vector3.zero);
            HullContact beside = Ship("Beside", type, new Vector3(2f * HalfBeam - Overlap, 0f, 0f));
            Physics.SyncTransforms();

            Vector3 velocity = ship.Collide(Vector3.forward * Speed);

            Assert.That(velocity.z, Is.EqualTo(Speed).Within(Tolerance));
            Assert.That(beside.Drift, Is.EqualTo(Vector3.zero));
            Assert.That(ship.transform.position.x, Is.EqualTo(-Overlap).Within(Tolerance));
        }

        [Test]
        public void Collide_CrateOnAnotherLayer_ChangesNothing()
        {
            SO_ShipType type = Type(1f);
            HullContact ship = Ship("Ship", type, Vector3.zero);
            Hull("Crate", Type(0.1f), new Vector3(0f, 0f, HalfLength), 0);
            Physics.SyncTransforms();

            Vector3 velocity = ship.Collide(Vector3.forward * Speed);

            Assert.That(velocity.z, Is.EqualTo(Speed).Within(Tolerance));
            Assert.That(ship.transform.position, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void Drift_Fades_AfterGlidingAboutSpeedOverDamping()
        {
            HullContact ship = Ship("Ship", Type(1f), Vector3.zero);
            ship.Push(Vector3.right * 2f);

            const float Step = 0.02f;
            for (int i = 0; i < 2000 && ship.Drift != Vector3.zero; i++)
            {
                ship.Tick(Step);
            }

            Assert.That(ship.Drift, Is.EqualTo(Vector3.zero));
            Assert.That(ship.transform.position.x, Is.EqualTo(2f / DriftDamping).Within(0.1f));
        }

        [Test]
        public void ShipController_UnderThrottle_ShovesTheOtherShipWithoutPassingThrough()
        {
            (HullContact rammer, HullContact rammed) = Astern(2f);
            float touching = Gap(rammer, rammed) + Overlap;
            float start = rammed.transform.position.z;
            ShipController controller = rammer.gameObject.AddComponent<ShipController>();
            SetField(controller, "_type", Type(1f));
            SetField(controller, "_contact", rammer);
            controller.SetInput(1f, 0f);

            const float Step = 0.02f;
            for (int i = 0; i < 500; i++)
            {
                controller.Tick(Step);
                rammed.Tick(Step);
                Physics.SyncTransforms();
                Assert.That(Gap(rammer, rammed), Is.GreaterThan(touching - 0.2f), "at step " + i);
            }

            Assert.That(rammed.transform.position.z - start, Is.GreaterThan(1f), "the rammed ship was shoved");
        }

        private WorldGenerator StartWorld()
        {
            var settings = ScriptableObject.CreateInstance<SO_WorldSettings>();
            _made.Add(settings);
            return new WorldGenerator(1, settings);
        }

        [Test]
        public void Aground_OnlyWhereTheLeadingEndIsOverShallowGround()
        {
            HullContact ship = Ship("Ship", Type(1f), new Vector3(0f, 0f, 30f));
            ship.UseGround(StartWorld());

            Assert.IsTrue(ship.Aground(Vector3.back * Speed), "the bow over the island");
            ship.transform.position = new Vector3(0f, 0f, 90f);
            Assert.IsFalse(ship.Aground(Vector3.back * Speed), "the bow over deep water");
            Assert.IsFalse(ship.Aground(Vector3.zero), "a ship at rest");
        }

        [Test]
        public void Aground_OnAPier_WhenTheLeadingEndIsOnIt_AndNotWhenLyingAlongside()
        {
            WorldGenerator world = StartWorld();
            OrientedRect pier = world.FixedSettled.Settlement.Pier;
            var across = new Vector2(-pier.Out.y, pier.Out.x);
            Vector2 tip = pier.Centre + pier.Out * (pier.HalfLength - 1f);
            SO_ShipType type = Type(1f);
            Vector3 seaward = new Vector3(pier.Out.x, 0f, pier.Out.y);
            Assert.That(world.HeightAt(tip.x, tip.y), Is.LessThanOrEqualTo(-type.Draft), "the pier's end is over deep water");

            // Sailing in from the sea, the bow reaches the pier's end.
            HullContact ship = Ship("Ship", type, new Vector3(tip.x, 0f, tip.y) + seaward * type.HalfLength);
            ship.UseGround(world);
            Assert.IsTrue(ship.Aground(-seaward * Speed), "the bow on the pier");
            ship.transform.position += seaward * PierMiss;
            Assert.IsFalse(ship.Aground(-seaward * Speed), "the bow short of the pier");

            // Lying alongside, a bow a beam to the side of the pier's line is clear of it.
            Vector2 side = tip + across * (pier.HalfWidth + type.HalfBeam + 1f);
            ship.transform.position = new Vector3(side.x, 0f, side.y) - seaward * type.HalfLength;
            Assert.IsFalse(ship.Aground(seaward * Speed), "alongside");
        }

        [Test]
        public void ShipController_SailedAtTheIsland_StopsShortOfIt()
        {
            SO_ShipType type = Type(1f);
            HullContact contact = Ship("Ship", type, new Vector3(0f, 0f, 120f));
            WorldGenerator world = StartWorld();
            contact.UseGround(world);
            ShipController controller = contact.gameObject.AddComponent<ShipController>();
            SetField(controller, "_type", type);
            SetField(controller, "_contact", contact);
            controller.Teleport(new Vector3(0f, 0f, 120f), 180f);
            controller.SetInput(1f, 0f);

            const float Step = 0.02f;
            for (int i = 0; i < 1000; i++)
            {
                controller.Tick(Step);
            }

            Vector3 at = contact.transform.position;
            Assert.That(at.z, Is.LessThan(100f), "it sailed");
            Assert.That(world.HeightAt(at.x, at.z - type.HalfLength), Is.LessThanOrEqualTo(-type.Draft), "its bow is afloat");
            Assert.That(world.HeightAt(at.x, at.z - type.HalfLength - 1f), Is.GreaterThan(-type.Draft), "a metre on is aground");
        }

        private static void SetField(object target, string name, object value)
        {
            target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);
        }
    }
}
