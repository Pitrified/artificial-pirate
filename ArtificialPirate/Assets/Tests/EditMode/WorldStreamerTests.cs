namespace Game.Tests.EditMode
{
    using NUnit.Framework;
    using UnityEditor;
    using UnityEngine;
    using Game.Gameplay;
    using Game.Gameplay.World;

    /// <summary>
    /// <see cref="IslandMeshBuilder"/> and <see cref="WorldStreamer"/>: a mesh follows the height
    /// function, the streamer builds the islands around its target one a frame and drops the ones
    /// left behind when the target sails on, and it marks the cells around its target explored.
    /// A settled island is built with its village and pier, which are pooled and released with it,
    /// and with its fort if it has one, pooled the same way and whole each time it is built.
    /// </summary>
    public sealed class WorldStreamerTests
    {
        private const int Seed = 4321;
        private const int LoadRadius = 1;
        private const int Frames = 20;
        private const string VillageModel = "Assets/Art/Models/Village.fbx";
        private const string LayoutPrefix = "Village";
        private const string PierName = "Pier";
        private const string FortPrefab = "Assets/Prefabs/PF_Fort.prefab";
        private const float Ruin = 10f; // a ball's damage that silences a fort at once
        private const float PierCentreTolerance = 3f; // metres: the pier's mesh against its rectangle
        private const float FarCells = 5f;
        private const float Tolerance = 1e-3f;

        private SO_WorldSettings _settings;
        private GameObject _target;
        private GameObject _streamerObject;
        private WorldStreamer _streamer;

        [SetUp]
        public void SetUp()
        {
            _settings = ScriptableObject.CreateInstance<SO_WorldSettings>();
            _target = new GameObject("Target");
            _streamerObject = new GameObject("World");
            _streamer = _streamerObject.AddComponent<WorldStreamer>();
            _streamer.Configure(_settings, _target.transform, null, LoadRadius);
            _streamer.Begin(Seed);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_streamerObject);
            Object.DestroyImmediate(_target);
            Object.DestroyImmediate(_settings);
        }

        private int IslandsAround(CellCoord centre)
        {
            int count = 0;
            for (int dx = -LoadRadius; dx <= LoadRadius; dx++)
            {
                for (int dz = -LoadRadius; dz <= LoadRadius; dz++)
                {
                    if (_streamer.World.TryGetIsland(new CellCoord(centre.X + dx, centre.Z + dz), out _))
                    {
                        count++;
                    }
                }
            }
            return count;
        }

        private void RunFrames()
        {
            for (int i = 0; i < Frames; i++)
            {
                _streamer.Tick();
            }
        }

        [Test]
        public void IslandMesh_FollowsTheHeightFunction()
        {
            var world = new WorldGenerator(Seed, _settings);
            Assert.IsTrue(world.TryGetIsland(new CellCoord(0, 0), out IslandSite site));
            var mesh = new Mesh();

            new IslandMeshBuilder().Build(world, site, mesh);

            Assert.AreEqual(1, mesh.subMeshCount);
            Assert.That(mesh.GetIndexCount(0), Is.GreaterThan(0), "it has land");
            Assert.That(mesh.triangles.Length / 3, Is.LessThanOrEqualTo(2 * IslandMeshBuilder.Quads * IslandMeshBuilder.Quads));
            Vector3[] vertices = mesh.vertices;
            for (int i = 0; i < vertices.Length; i += 97)
            {
                Vector3 v = vertices[i];
                Assert.AreEqual(world.IslandHeight(site, site.Centre.x + v.x, site.Centre.y + v.z), v.y, 1e-4f);
            }
            Object.DestroyImmediate(mesh);
        }

        [Test]
        public void Streamer_BuildsTheIslandsAroundItsTarget_OneAFrame()
        {
            int expected = IslandsAround(new CellCoord(0, 0));

            _streamer.Tick();
            Assert.AreEqual(1, _streamer.LoadedCount, "one island the first frame");
            Assert.IsTrue(_streamer.IsLoaded(new CellCoord(0, 0)), "the nearest first: the start island");

            RunFrames();
            Assert.AreEqual(expected, _streamer.LoadedCount);
            Assert.AreEqual(0, _streamer.QueuedCount);
        }

        [Test]
        public void Streamer_DropsTheIslandsLeftBehind()
        {
            RunFrames();
            float far = _settings.CellSize * 5f;
            _target.transform.position = new Vector3(far, 0f, 0f);
            RunFrames();

            CellCoord centre = _streamer.World.CellAt(far, 0f);
            Assert.IsFalse(_streamer.IsLoaded(new CellCoord(0, 0)));
            Assert.AreEqual(IslandsAround(centre), _streamer.LoadedCount);
        }

        private IslandSite SettledIslandNearTheStart()
        {
            var village = AssetDatabase.LoadAssetAtPath<GameObject>(VillageModel);
            Assert.IsNotNull(village, "the village model is in the project");
            _streamer.Configure(_settings, _target.transform, null, LoadRadius, village);
            _streamer.Begin(Seed);
            IslandSite site = _streamer.World.FixedSettled;
            _target.transform.position = new Vector3(site.Centre.x, 0f, site.Centre.y);
            return site;
        }

        private IslandSite SettledIslandWithAFortNearTheStart()
        {
            var village = AssetDatabase.LoadAssetAtPath<GameObject>(VillageModel);
            var fort = AssetDatabase.LoadAssetAtPath<GameObject>(FortPrefab);
            Assert.IsNotNull(fort, "the fort prefab is in the project");
            _streamer.Configure(_settings, _target.transform, null, LoadRadius, village, fort.GetComponent<Fort>());
            _streamer.Begin(Seed);
            IslandSite site = _streamer.World.FixedSettled;
            Assert.IsTrue(site.Settlement.HasFort, "the fixed island has a fort");
            _target.transform.position = new Vector3(site.Centre.x, 0f, site.Centre.y);
            return site;
        }

        /// <summary>A point at least <see cref="FarCells"/> away along X whose loaded cells hold no fort.</summary>
        private Vector3 FortlessFarAway()
        {
            for (int x = (int)FarCells; ; x++)
            {
                bool fortless = true;
                for (int dx = -LoadRadius; dx <= LoadRadius && fortless; dx++)
                {
                    for (int dz = -LoadRadius; dz <= LoadRadius && fortless; dz++)
                    {
                        fortless = !(_streamer.World.TryGetIsland(new CellCoord(x + dx, dz), out IslandSite site) && site.Settlement.HasFort);
                    }
                }
                if (fortless)
                {
                    return new Vector3(x * _settings.CellSize, 0f, 0f);
                }
            }
        }

        private int FortsMade()
        {
            int count = 0;
            for (int i = 0; i < _streamerObject.transform.childCount; i++)
            {
                count += _streamerObject.transform.GetChild(i).GetComponent<Fort>() != null ? 1 : 0;
            }
            return count;
        }

        private static Transform ShownLayout(Transform village)
        {
            Transform shown = null;
            for (int i = 0; i < village.childCount; i++)
            {
                Transform child = village.GetChild(i);
                if (child.name.StartsWith(LayoutPrefix) && child.gameObject.activeSelf)
                {
                    Assert.IsNull(shown, "one layout shown");
                    shown = child;
                }
            }
            return shown;
        }

        private int VillagesMade()
        {
            int count = 0;
            for (int i = 0; i < _streamerObject.transform.childCount; i++)
            {
                count += _streamerObject.transform.GetChild(i).name.StartsWith(LayoutPrefix) ? 1 : 0;
            }
            return count;
        }

        [Test]
        public void Streamer_BuildsAVillageWithASettledIsland_AtItsRootTurnedToTheSea()
        {
            IslandSite site = SettledIslandNearTheStart();

            RunFrames();

            Transform village = _streamer.SettlementOf(site.Cell);
            Assert.IsNotNull(village, "the settled island has a village");
            Assert.IsTrue(village.gameObject.activeInHierarchy);
            Assert.That(village.position.x, Is.EqualTo(site.Settlement.Root.x).Within(Tolerance));
            Assert.That(village.position.y, Is.EqualTo(0f).Within(Tolerance));
            Assert.That(village.position.z, Is.EqualTo(site.Settlement.Root.y).Within(Tolerance));
            Vector2 forward = new Vector2(village.forward.x, village.forward.z);
            Assert.That(Vector2.Dot(forward, site.Settlement.Seaward), Is.GreaterThan(1f - Tolerance), "the model's +Z is toward the sea");

            Transform layout = ShownLayout(village);
            Assert.IsNotNull(layout, "a layout shown");
            Assert.That(Mathf.Abs(layout.localScale.x), Is.EqualTo(1f).Within(Tolerance), "mirrored or not, not stretched");
            Transform pier = village.Find(PierName);
            Assert.IsTrue(pier.gameObject.activeSelf, "the pier shown");
            Vector3 middle = pier.GetComponent<Renderer>().bounds.center;
            Vector2 middleOnWater = new Vector2(middle.x, middle.z);
            Assert.That(Vector2.Distance(middleOnWater, site.Settlement.Pier.Centre), Is.LessThan(PierCentreTolerance), "the pier's mesh is on its rectangle");
        }

        [Test]
        public void Streamer_GivesAnIslandItsLayoutAndMirroringFromItsSeed_AndOnlyAtSettledIslands()
        {
            IslandSite site = SettledIslandNearTheStart();
            RunFrames();
            Transform village = _streamer.SettlementOf(site.Cell);
            string layout = ShownLayout(village).name;
            float mirror = ShownLayout(village).localScale.x;

            _streamer.Begin(Seed);
            RunFrames();

            village = _streamer.SettlementOf(site.Cell);
            Assert.AreEqual(layout, ShownLayout(village).name, "the same island, the same layout");
            Assert.AreEqual(mirror, ShownLayout(village).localScale.x, "and the same mirroring");
            Assert.IsNull(_streamer.SettlementOf(new CellCoord(0, 0)), "the start island has no village");
        }

        [Test]
        public void Streamer_ReleasesTheVillageWithItsIsland_AndReusesIt()
        {
            IslandSite site = SettledIslandNearTheStart();
            RunFrames();
            Transform village = _streamer.SettlementOf(site.Cell);
            int made = VillagesMade();
            Assert.That(made, Is.GreaterThan(0));

            _target.transform.position = new Vector3(_settings.CellSize * FarCells, 0f, 0f);
            RunFrames();

            Assert.IsNull(_streamer.SettlementOf(site.Cell), "the island is gone");
            Assert.IsFalse(village.gameObject.activeSelf, "and its village is hidden");
            Assert.That(_streamer.PooledSettlements, Is.GreaterThan(0));

            _target.transform.position = new Vector3(site.Centre.x, 0f, site.Centre.y);
            RunFrames();

            Assert.IsNotNull(_streamer.SettlementOf(site.Cell), "built again");
            Assert.AreEqual(made, VillagesMade(), "from the pool, nothing new made");
        }

        [Test]
        public void Streamer_BuildsAFortWithItsIsland_AtItsPointTurnedOut_Whole()
        {
            IslandSite site = SettledIslandWithAFortNearTheStart();
            RunFrames();

            Fort fort = _streamer.FortOf(site.Cell);
            Assert.IsNotNull(fort, "the fixed island has its fort built");
            Assert.IsTrue(fort.gameObject.activeInHierarchy);
            Vector3 at = fort.transform.position;
            Assert.That(at.x, Is.EqualTo(site.Settlement.FortPoint.x).Within(Tolerance));
            Assert.That(at.y, Is.EqualTo(0f).Within(Tolerance));
            Assert.That(at.z, Is.EqualTo(site.Settlement.FortPoint.y).Within(Tolerance));
            Vector2 forward = new Vector2(fort.transform.forward.x, fort.transform.forward.z);
            Assert.That(Vector2.Dot(forward, site.Settlement.FortFootprint.Out), Is.GreaterThan(1f - Tolerance), "the model's +Z is its facing");
            Assert.AreEqual(1f, fort.Health, "whole");
            Assert.IsFalse(fort.Silenced);
            Assert.IsNull(_streamer.FortOf(new CellCoord(0, 0)), "the start island has no fort");
        }

        [Test]
        public void Streamer_ReleasesTheFortWithItsIsland_AndReusesIt_Whole()
        {
            IslandSite site = SettledIslandWithAFortNearTheStart();
            RunFrames();
            Fort fort = _streamer.FortOf(site.Cell);
            fort.TakeBall(fort.transform.position, Ruin);
            Assert.IsTrue(fort.Silenced);

            int made = FortsMade();
            _target.transform.position = FortlessFarAway();
            RunFrames();
            Assert.IsNull(_streamer.FortOf(site.Cell), "the island is gone");
            Assert.IsFalse(fort.gameObject.activeSelf, "and its fort is hidden");
            Assert.AreEqual(made, _streamer.PooledForts, "every fort kept for reuse");

            _target.transform.position = new Vector3(site.Centre.x, 0f, site.Centre.y);
            RunFrames();
            Fort again = _streamer.FortOf(site.Cell);
            Assert.IsNotNull(again, "built again");
            Assert.AreEqual(made, FortsMade(), "from the pool, nothing new made");
            Assert.AreEqual(1f, again.Health, "whole again");
            Assert.IsFalse(again.Silenced);
        }

        [Test]
        public void ExploredCells_RevealASquare_AndCountOnlyNewCells()
        {
            var explored = new ExploredCells();

            explored.Reveal(new CellCoord(0, 0), 1);
            Assert.AreEqual(9, explored.Count);
            Assert.AreEqual(1, explored.Version);

            explored.Reveal(new CellCoord(0, 0), 1);
            Assert.AreEqual(1, explored.Version, "nothing new, no new version");

            explored.Reveal(new CellCoord(1, 0), 1);
            Assert.AreEqual(12, explored.Count);
            Assert.IsTrue(explored.Contains(new CellCoord(2, -1)));
            Assert.IsFalse(explored.Contains(new CellCoord(3, 0)));
        }

        [Test]
        public void Streamer_MarksTheCellsAroundItsTargetExplored()
        {
            _streamer.Tick();
            Assert.AreEqual(9, _streamer.Explored.Count);

            _target.transform.position = new Vector3(_settings.CellSize * 2f, 0f, 0f);
            _streamer.Tick();
            Assert.AreEqual(15, _streamer.Explored.Count, "a column shared with the first square");
            Assert.IsTrue(_streamer.Explored.Contains(new CellCoord(3, 1)));
        }

        [Test]
        public void Begin_AnotherSeed_StartsAgain()
        {
            RunFrames();

            _streamer.Begin(Seed + 1);

            Assert.AreEqual(0, _streamer.LoadedCount);
            Assert.AreEqual(0, _streamer.Explored.Count);
            Assert.AreEqual(Seed + 1, _streamer.World.Seed);
        }
    }
}
