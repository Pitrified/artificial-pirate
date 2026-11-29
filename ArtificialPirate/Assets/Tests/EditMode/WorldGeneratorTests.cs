namespace Game.Tests.EditMode
{
    using System.Reflection;
    using NUnit.Framework;
    using UnityEngine;
    using Game.Gameplay.World;

    /// <summary>
    /// <see cref="WorldGenerator"/> with the default settings: a seed always gives the same world
    /// and another seed another one, islands reach no further than the next cell and are seabed
    /// outside their bounds, each region kind has about its share of cells with an island, and the
    /// start island is at the origin in every world, in open water, with the scene's props on land
    /// and in water where they belong. A settled region holds one settled island with a low strip
    /// and deep water at its pier on the lee side and no other island in its way, and every world
    /// has a settled island just outside the start clearing facing the start. About half the
    /// settled islands and always the fixed one have a fort beyond one end of the strip, off the
    /// village and the pier, facing out with its front at the water's edge, and no other island on it.
    /// </summary>
    public sealed class WorldGeneratorTests
    {
        private const int Seed = 12345;
        private const int WindSeeds = 32;
        private const float WindSectorDeg = 45f;
        private const int WindSectorsSeen = 6;
        private const int Span = 20; // cells each way from the origin
        private const float Tolerance = 1e-4f;
        private const int RegionSpan = 12; // regions each way from the origin
        private const float BrigDraft = 3.4f;
        private const float LeeTurnDeg = 180f;
        private const float StripStep = 5f;
        private const float StripLowest = 1f;
        private const float StripHighest = 3f;
        private const float StripFromRoot = 25f; // metres inland of the root where the strip is fully blended
        private const float StripFromCentreline = 20f; // the shore bends away from the root further out, so the beach is wider there
        private const float WaterBeyondRoot = 2f;
        private const float PierEdgeMargin = 0.9f; // a share of the pier's half extent: well inside the rectangle
        private const float PierOutsideMetres = 1f;
        private const int SearchCells = 4; // cells round a settled island searched for islands in its way
        private const float GiantHalfLength = 41.5f;
        private const float AnchoredGiantX = -150f;
        private const float AnchoredGiantZ = 200f;
        private const float BrigCircleX = 70f;
        private const float BrigCircleZ = -70f;
        private const float BrigCircleRadius = 45f;
        private const float MostRegionsShare = 0.9f; // of settled regions, those holding SettledPerRegion islands
        private const float ShareTolerance = 0.03f;
        private const float KeepClearShareLoss = 0.15f; // the most an archipelago's share falls to the settled islands' keep-clear areas
        private const float FortShareTolerance = 0.05f;
        private const float VillageHalfWidth = 45f; // the village model's buildings, each side of the pier's line
        private const float VillageInland = 62f; // and inland of the root
        private const float FrontToWater = 2f; // the most from the fort's front out to the waterline along its facing
        private const float WaterStep = 0.5f;
        private const float FortMargin = 3f; // the least gap between the fort and the strip or the village
        private const float FootprintStep = 2f; // the grid the ground under a fort is sampled on
        private const float FarTolerance = 0.01f; // metres, for points kilometres from the origin
        private static readonly int[] FortSeeds = { 1, 777, -42, 2024, 5, 99 };

        private SO_WorldSettings _settings;

        [SetUp]
        public void SetUp()
        {
            _settings = ScriptableObject.CreateInstance<SO_WorldSettings>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_settings);
        }

        [Test]
        public void SameSeed_GivesTheSameWorld_InAnyOrder()
        {
            var first = new WorldGenerator(Seed, _settings);
            var second = new WorldGenerator(Seed, _settings);

            for (int x = Span; x >= -Span; x--)
            {
                for (int z = -Span; z <= Span; z++)
                {
                    var cell = new CellCoord(x, z);
                    bool a = first.TryGetIsland(cell, out IslandSite siteA);
                    bool b = second.TryGetIsland(new CellCoord(x, z), out IslandSite siteB);
                    Assert.AreEqual(a, b, $"cell {cell}");
                    Assert.AreEqual(siteA.Centre, siteB.Centre, $"cell {cell}");
                    Assert.AreEqual(siteA.Radius, siteB.Radius, $"cell {cell}");
                    Assert.AreEqual(siteA.Seed, siteB.Seed, $"cell {cell}");
                }
            }

            for (float x = -1000f; x < 1000f; x += 37f)
            {
                Assert.AreEqual(first.HeightAt(x, x * 0.7f), second.HeightAt(x, x * 0.7f));
            }
        }

        [Test]
        public void AnotherSeed_GivesAnotherWorld()
        {
            var first = new WorldGenerator(Seed, _settings);
            var other = new WorldGenerator(Seed + 1, _settings);

            int differing = 0;
            for (int x = -Span; x <= Span; x++)
            {
                var cell = new CellCoord(x, 3);
                bool a = first.TryGetIsland(cell, out IslandSite siteA);
                bool b = other.TryGetIsland(cell, out IslandSite siteB);
                if (a != b || siteA.Centre != siteB.Centre)
                {
                    differing++;
                }
            }

            Assert.That(differing, Is.GreaterThan(Span));
        }

        [Test]
        public void Wind_IsTheSameForASeed_AndVariesWithIt()
        {
            Assert.AreEqual(new WorldGenerator(Seed, _settings).WindFromDeg, new WorldGenerator(Seed, _settings).WindFromDeg);
            var sectors = new System.Collections.Generic.HashSet<int>();
            for (int s = 0; s < WindSeeds; s++)
            {
                float wind = new WorldGenerator(Seed + s, _settings).WindFromDeg;
                Assert.That(wind, Is.InRange(0f, 360f));
                sectors.Add((int)(wind / WindSectorDeg));
            }
            Assert.That(sectors.Count, Is.GreaterThanOrEqualTo(WindSectorsSeen), "the wind comes from all round over many worlds");
        }

        [Test]
        public void Islands_ReachNoFurtherThanTheNextCell()
        {
            var world = new WorldGenerator(Seed, _settings);
            float cell = _settings.CellSize;

            for (int x = -Span; x <= Span; x++)
            {
                for (int z = -Span; z <= Span; z++)
                {
                    var coord = new CellCoord(x, z);
                    if (!world.TryGetIsland(coord, out IslandSite site))
                    {
                        continue;
                    }
                    Assert.AreEqual(coord, world.CellAt(site.Centre.x, site.Centre.y), "centred in its own cell");
                    Vector2 centre = world.CellCentre(coord);
                    Rect bounds = site.Bounds;
                    Assert.That(bounds.xMin, Is.GreaterThanOrEqualTo(centre.x - 1.5f * cell - Tolerance), $"cell {coord}");
                    Assert.That(bounds.xMax, Is.LessThanOrEqualTo(centre.x + 1.5f * cell + Tolerance), $"cell {coord}");
                    Assert.That(bounds.yMin, Is.GreaterThanOrEqualTo(centre.y - 1.5f * cell - Tolerance), $"cell {coord}");
                    Assert.That(bounds.yMax, Is.LessThanOrEqualTo(centre.y + 1.5f * cell + Tolerance), $"cell {coord}");
                    if (x == 0 && z == 0) // the start island has its own size
                    {
                        continue;
                    }
                    if (site.Settlement.Settled)
                    {
                        Assert.That(site.Radius, Is.InRange(_settings.SettledRadius.x, _settings.SettledRadius.y), $"cell {coord}");
                        Assert.That(site.Peak, Is.InRange(_settings.SettledPeak.x, _settings.SettledPeak.y), $"cell {coord}");
                        Assert.AreEqual(1f, site.Stretch, $"cell {coord}");
                    }
                    else
                    {
                        Assert.That(site.Radius, Is.LessThanOrEqualTo(_settings.Radius.y), $"cell {coord}");
                        Assert.That(site.Peak, Is.InRange(_settings.Peak.x, _settings.Peak.y), $"cell {coord}");
                        Assert.That(site.Stretch, Is.InRange(1f, _settings.Stretch), $"cell {coord}");
                    }
                }
            }
        }

        [Test]
        public void OutsideItsBounds_AnIslandIsTheSeabed()
        {
            var world = new WorldGenerator(Seed, _settings);
            const int Around = 64;

            for (int x = -6; x <= 6; x++)
            {
                for (int z = -6; z <= 6; z++)
                {
                    if (!world.TryGetIsland(new CellCoord(x, z), out IslandSite site))
                    {
                        continue;
                    }
                    Rect b = site.Bounds;
                    for (int i = 0; i < Around; i++)
                    {
                        float t = (float)i / Around;
                        Assert.AreEqual(_settings.Seabed, world.IslandHeight(site, Mathf.Lerp(b.xMin, b.xMax, t), b.yMin), Tolerance);
                        Assert.AreEqual(_settings.Seabed, world.IslandHeight(site, Mathf.Lerp(b.xMin, b.xMax, t), b.yMax), Tolerance);
                        Assert.AreEqual(_settings.Seabed, world.IslandHeight(site, b.xMin, Mathf.Lerp(b.yMin, b.yMax, t)), Tolerance);
                        Assert.AreEqual(_settings.Seabed, world.IslandHeight(site, b.xMax, Mathf.Lerp(b.yMin, b.yMax, t)), Tolerance);
                    }
                }
            }
        }

        [Test]
        public void StartClearing_IsOpenWater([Values(1, 777, -42, 2024)] int seed)
        {
            var world = new WorldGenerator(seed, _settings);
            const int Around = 72;

            for (float r = 80f; r < _settings.StartClearing; r += 10f)
            {
                for (int i = 0; i < Around; i++)
                {
                    float angle = i * Mathf.PI * 2f / Around;
                    Assert.AreEqual(_settings.Seabed, world.HeightAt(r * Mathf.Cos(angle), r * Mathf.Sin(angle)), Tolerance, $"at {r} m");
                }
            }
        }

        [Test]
        public void IslandChance_IsTheRegionKindsShareOfItsCellsWithAnIsland()
        {
            typeof(SO_WorldSettings).GetField("_settledShare", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(_settings, 0f);
            (float open, float archipelago) = IslandShares(new WorldGenerator(Seed, _settings));

            Assert.That(open, Is.EqualTo(_settings.OpenSeaChance).Within(ShareTolerance), "open sea");
            Assert.That(archipelago, Is.EqualTo(_settings.ArchipelagoChance).Within(ShareTolerance), "archipelagos");
        }

        [Test]
        public void SettledIslands_TakeOnlyTheirKeepClearAreasFromTheCellsAround()
        {
            (float open, float archipelago) = IslandShares(new WorldGenerator(Seed, _settings));

            Assert.That(open, Is.LessThanOrEqualTo(_settings.OpenSeaChance + ShareTolerance), "open sea");
            Assert.That(archipelago, Is.LessThanOrEqualTo(_settings.ArchipelagoChance + ShareTolerance), "archipelagos");
            Assert.That(archipelago, Is.GreaterThan(_settings.ArchipelagoChance - KeepClearShareLoss), "archipelagos");
        }

        [Test]
        public void RegionKinds_AreTheSameInAnyOrder_AndHaveTheirShares()
        {
            var first = new WorldGenerator(Seed, _settings);
            var second = new WorldGenerator(Seed, _settings);
            int[] counts = new int[3];
            int regions = 0;

            for (int x = -RegionSpan; x <= RegionSpan; x++)
            {
                for (int z = -RegionSpan; z <= RegionSpan; z++)
                {
                    counts[(int)first.KindOf(new RegionCoord(x, z))]++;
                    regions++;
                }
            }
            for (int x = RegionSpan; x >= -RegionSpan; x--)
            {
                for (int z = RegionSpan; z >= -RegionSpan; z--)
                {
                    var region = new RegionCoord(x, z);
                    Assert.AreEqual(first.KindOf(region), second.KindOf(region), $"{region}");
                }
            }

            Assert.That((float)counts[(int)RegionKind.OpenSea] / regions, Is.EqualTo(_settings.OpenSeaShare).Within(0.08f), "open sea");
            Assert.That((float)counts[(int)RegionKind.Settled] / regions, Is.EqualTo(_settings.SettledShare).Within(0.08f), "settled");
        }

        [Test]
        public void EachSettledRegion_HoldsOneToSettledPerRegionIslands_AndMostHoldTheMost([Values(1, 777, -42, 2024, 5, 99)] int seed)
        {
            var world = new WorldGenerator(seed, _settings);
            int side = _settings.RegionCells;
            int settledRegions = 0;
            int fullRegions = 0;

            for (int rx = -RegionSpan; rx <= RegionSpan; rx++)
            {
                for (int rz = -RegionSpan; rz <= RegionSpan; rz++)
                {
                    var region = new RegionCoord(rx, rz);
                    int settled = 0;
                    for (int i = 0; i < side; i++)
                    {
                        for (int j = 0; j < side; j++)
                        {
                            var cell = new CellCoord(rx * side + i, rz * side + j);
                            Assert.AreEqual(region, world.RegionAt(cell));
                            if (world.TryGetIsland(cell, out IslandSite site) && site.Settlement.Settled)
                            {
                                settled++;
                                Assert.IsTrue(RecordedIn(world, region, cell), $"{region}");
                            }
                        }
                    }
                    Assert.AreEqual(settled, world.SettledCount(region), $"{region}");
                    if (world.KindOf(region) == RegionKind.Settled)
                    {
                        Assert.That(settled, Is.InRange(1, _settings.SettledPerRegion), $"{region}");
                        settledRegions++;
                        fullRegions += settled == _settings.SettledPerRegion ? 1 : 0;
                    }
                    else
                    {
                        Assert.AreEqual(0, settled, $"{region}");
                    }
                }
            }

            Assert.That(settledRegions, Is.GreaterThan(0));
            float full = (float)fullRegions / settledRegions;
            Debug.Log($"seed {seed}: {fullRegions} of {settledRegions} settled regions hold {_settings.SettledPerRegion} ({full:P1})");
            Assert.That(full, Is.GreaterThan(MostRegionsShare), "settled regions holding the most");
        }

        [Test]
        public void SettledIslandsOfOneRegion_AreClearOfEachOthersKeepClearAreas([Values(1, 777, -42, 2024, 5, 99)] int seed)
        {
            var world = new WorldGenerator(seed, _settings);
            int pairs = 0;

            for (int rx = -RegionSpan; rx <= RegionSpan; rx++)
            {
                for (int rz = -RegionSpan; rz <= RegionSpan; rz++)
                {
                    var region = new RegionCoord(rx, rz);
                    for (int i = 0; i < world.SettledCount(region); i++)
                    {
                        for (int j = i + 1; j < world.SettledCount(region); j++)
                        {
                            IslandSite a = world.Settled(region, i);
                            IslandSite b = world.Settled(region, j);
                            string id = $"seed {seed}, region {region}";
                            Assert.AreNotEqual(a.Cell, b.Cell, id);
                            Assert.IsFalse(a.Settlement.KeepClear.Overlaps(b.Bounds), id);
                            Assert.IsFalse(b.Settlement.KeepClear.Overlaps(a.Bounds), id);
                            pairs++;
                        }
                    }
                }
            }

            Assert.That(pairs, Is.GreaterThan(0));
        }

        [Test]
        public void SettledIsland_HasALowStripAndDeepWaterAtItsPier_OnTheLeeSide([Values(1, 777, -42, 2024, 5, 99)] int seed)
        {
            var world = new WorldGenerator(seed, _settings);
            float lee = Mathf.Repeat(world.WindFromDeg + LeeTurnDeg, 360f);
            int checkedIslands = 0;

            foreach (IslandSite site in SettledIslands(world))
            {
                IslandSettlement settlement = site.Settlement;
                string id = $"seed {seed}, cell {site.Cell}";
                Assert.AreEqual(0f, Mathf.DeltaAngle(lee, settlement.BearingDeg), Tolerance, id);
                Assert.That(Vector2.Dot(settlement.Strip.Centre - site.Centre, settlement.Seaward), Is.GreaterThan(0f), $"{id}: the strip lies on the lee side");

                Assert.That(world.HeightAt(settlement.Root.x, settlement.Root.y), Is.GreaterThan(0f), $"{id}: the root is land");
                Vector2 beyond = settlement.Root + settlement.Seaward * WaterBeyondRoot;
                Assert.That(world.HeightAt(beyond.x, beyond.y), Is.LessThanOrEqualTo(0f), $"{id}: the root is at the waterline");

                Vector2 across = new Vector2(-settlement.Seaward.y, settlement.Seaward.x);
                for (float inland = 0f; inland <= _settings.StripSize.y; inland += StripStep)
                {
                    for (float side = -_settings.StripSize.x * 0.5f; side <= _settings.StripSize.x * 0.5f; side += StripStep)
                    {
                        Vector2 at = settlement.Root - settlement.Seaward * inland + across * side;
                        float height = world.HeightAt(at.x, at.y);
                        Assert.That(height, Is.LessThanOrEqualTo(StripHighest), $"{id}: strip at {inland} m inland, {side} m aside");
                        if (inland >= StripFromRoot && Mathf.Abs(side) <= StripFromCentreline)
                        {
                            Assert.That(height, Is.GreaterThanOrEqualTo(StripLowest), $"{id}: strip at {inland} m inland, {side} m aside");
                        }
                    }
                }

                float halfWidth = _settings.PierWidth * 0.5f;
                for (float reach = _settings.PierLength * 0.5f; reach <= _settings.PierLength; reach += StripStep)
                {
                    foreach (float side in new[] { -halfWidth, 0f, halfWidth })
                    {
                        Vector2 at = settlement.Root + settlement.Seaward * reach + across * side;
                        Assert.That(world.HeightAt(at.x, at.y), Is.LessThanOrEqualTo(-BrigDraft), $"{id}: pier water at {reach} m out, {side} m aside");
                    }
                }
                checkedIslands++;
            }

            Assert.That(checkedIslands, Is.GreaterThan(0));
        }

        [Test]
        public void NoOtherIsland_ReachesIntoASettledIslandsKeepClearArea([Values(1, 777, -42, 2024, 5, 99)] int seed)
        {
            var world = new WorldGenerator(seed, _settings);

            foreach (IslandSite settled in SettledIslands(world))
            {
                for (int dx = -SearchCells; dx <= SearchCells; dx++)
                {
                    for (int dz = -SearchCells; dz <= SearchCells; dz++)
                    {
                        var cell = new CellCoord(settled.Cell.X + dx, settled.Cell.Z + dz);
                        if (cell.Equals(settled.Cell) || !world.TryGetIsland(cell, out IslandSite other))
                        {
                            continue;
                        }
                        Assert.IsFalse(settled.Settlement.KeepClear.Overlaps(other.Bounds), $"seed {seed}: island {cell} in the way of {settled.Cell}");
                        Assert.IsFalse(
                            settled.Settlement.HasFort && settled.Settlement.FortFootprint.Overlaps(other.Bounds),
                            $"seed {seed}: island {cell} on the fort of {settled.Cell}");
                    }
                }
            }
        }

        [Test]
        public void FixedSettledIsland_IsJustOutsideTheClearing_FacingTheStart([Values(1, 777, -42, 2024)] int seed)
        {
            var world = new WorldGenerator(seed, _settings);
            IslandSite island = world.FixedSettled;

            Assert.IsTrue(world.TryGetIsland(island.Cell, out IslandSite found));
            Assert.AreEqual(island.Centre, found.Centre);
            Assert.IsTrue(found.Settlement.Settled);
            Assert.AreEqual(_settings.FixedSettledRadius, island.Radius, Tolerance);
            Assert.AreEqual(island.Cell, world.CellAt(island.Centre.x, island.Centre.y));

            Rect b = island.Bounds;
            var nearest = new Vector2(Mathf.Clamp(0f, b.xMin, b.xMax), Mathf.Clamp(0f, b.yMin, b.yMax));
            Assert.That(nearest.magnitude, Is.GreaterThanOrEqualTo(_settings.StartClearing), "outside the clearing");
            Assert.That(nearest.magnitude, Is.LessThan(_settings.StartClearing + 2f), "just outside");

            Vector2 upwind = island.Centre.normalized;
            float windRad = world.WindFromDeg * Mathf.Deg2Rad;
            Assert.AreEqual(Mathf.Sin(windRad), upwind.x, Tolerance, "upwind of the origin");
            Assert.AreEqual(Mathf.Cos(windRad), upwind.y, Tolerance, "upwind of the origin");
            Assert.That(Vector2.Dot(island.Settlement.Seaward, -upwind), Is.GreaterThan(1f - Tolerance), "the pier faces the start");
            Assert.That(island.Settlement.Strip.Centre.magnitude, Is.LessThan(island.Centre.magnitude), "the strip is on the start's side");

            Assert.IsTrue(RecordedIn(world, world.RegionAt(island.Cell), island.Cell));
        }

        [Test]
        public void FixedSettledIsland_IsClearOfTheAnchoredShips([Values(1, 777, -42, 2024)] int seed)
        {
            var world = new WorldGenerator(seed, _settings);
            IslandSettlement settlement = world.FixedSettled.Settlement;
            var giant = new Vector2(AnchoredGiantX, AnchoredGiantZ);
            var brig = new Vector2(BrigCircleX, BrigCircleZ);

            foreach (OrientedRect rect in new[] { settlement.Strip, settlement.Pier })
            {
                Assert.That(rect.DistanceOutside(giant), Is.GreaterThan(GiantHalfLength));
                Assert.That(rect.DistanceOutside(brig), Is.GreaterThan(BrigCircleRadius));
            }
        }

        [Test]
        public void Forts_StandByAboutHalfTheSettledIslands_AndAlwaysByTheFixedOne()
        {
            for (int s = 0; s < WindSeeds; s++)
            {
                Assert.IsTrue(new WorldGenerator(Seed + s, _settings).FixedSettled.Settlement.HasFort, $"seed {Seed + s}: the fixed island has a fort");
            }

            int settled = 0;
            int forts = 0;
            foreach (int seed in FortSeeds)
            {
                foreach (IslandSite site in SettledIslands(new WorldGenerator(seed, _settings)))
                {
                    settled++;
                    forts += site.Settlement.HasFort ? 1 : 0;
                }
            }

            float share = (float)forts / settled;
            Debug.Log($"{forts} of {settled} settled islands have a fort ({share:P1})");
            Assert.That(share, Is.EqualTo(_settings.FortShare).Within(FortShareTolerance));
        }

        [Test]
        public void Fort_StandsOffTheVillageAndThePier_FacingOut_WithItsFrontAtTheWatersEdge()
        {
            int forts = 0;
            float farthestWater = 0f;
            float totalWater = 0f;
            float nearestVillage = float.MaxValue;
            float highestGround = float.MinValue;
            foreach (int seed in FortSeeds)
            {
                var world = new WorldGenerator(seed, _settings);
                foreach (IslandSite site in SettledIslands(world))
                {
                    IslandSettlement settlement = site.Settlement;
                    if (!settlement.HasFort)
                    {
                        continue;
                    }
                    string id = $"seed {seed}, cell {site.Cell}";
                    OrientedRect fort = settlement.FortFootprint;
                    OrientedRect village = OrientedRect.Span(settlement.Root, settlement.Seaward, -VillageInland, 0f, 2f * VillageHalfWidth);
                    Assert.IsFalse(Overlap(fort, settlement.Strip), $"{id}: off the strip");
                    Assert.IsFalse(Overlap(fort, village), $"{id}: off the village");
                    Assert.IsFalse(Overlap(fort, settlement.Pier), $"{id}: off the pier");
                    Assert.IsFalse(Overlap(fort, settlement.KeepClear), $"{id}: outside the keep-clear area");
                    float gap = Mathf.Min(Gap(fort, village), Gap(fort, settlement.Strip));
                    Assert.That(gap, Is.GreaterThanOrEqualTo(FortMargin), $"{id}: clear of the strip and the village");
                    nearestVillage = Mathf.Min(nearestVillage, gap);

                    Vector2 point = settlement.FortPoint;
                    Vector2 outward = (point - site.Centre).normalized;
                    Assert.That(Vector2.Dot(outward, fort.Out), Is.GreaterThan(1f - Tolerance), $"{id}: facing out from the centre");
                    float facingRad = settlement.FortFacingDeg * Mathf.Deg2Rad;
                    Assert.AreEqual(Mathf.Sin(facingRad), fort.Out.x, Tolerance, $"{id}: the facing's bearing");
                    Assert.AreEqual(Mathf.Cos(facingRad), fort.Out.y, Tolerance, $"{id}: the facing's bearing");
                    Assert.That(Vector2.Distance(fort.Centre - fort.Out * fort.HalfLength, point), Is.EqualTo(_settings.FortSize.y).Within(FarTolerance), $"{id}: the footprint inland of the front");

                    Assert.That(world.HeightAt(point.x, point.y), Is.GreaterThanOrEqualTo(0f), $"{id}: the front on land");
                    float water = 0f;
                    while (water <= FrontToWater)
                    {
                        Vector2 at = point + fort.Out * water;
                        if (world.HeightAt(at.x, at.y) < 0f)
                        {
                            break;
                        }
                        water += WaterStep;
                    }
                    Assert.That(water, Is.LessThanOrEqualTo(FrontToWater), $"{id}: the front at the water's edge");
                    farthestWater = Mathf.Max(farthestWater, water);
                    totalWater += water;
                    highestGround = Mathf.Max(highestGround, HighestUnder(world, fort));
                    forts++;
                }
            }

            Assert.That(forts, Is.GreaterThan(0));
            Debug.Log($"{forts} forts: the waterline {totalWater / forts:0.0} m out from the front on average, {farthestWater:0.0} m at most; the nearest {nearestVillage:0.0} m from the strip or the village; the ground under a footprint {highestGround:0.0} m at most");
        }

        [Test]
        public void PierAt_IsTrueOnASettledIslandsPier_AndFalseBesideItAndAwayFromSettledIslands([Values(1, 777, -42, 2024)] int seed)
        {
            var world = new WorldGenerator(seed, _settings);
            int checkedIslands = 0;

            foreach (IslandSite site in SettledIslands(world))
            {
                OrientedRect pier = site.Settlement.Pier;
                var across = new Vector2(-pier.Out.y, pier.Out.x);
                string id = $"seed {seed}, cell {site.Cell}";

                foreach (float along in new[] { -PierEdgeMargin, 0f, PierEdgeMargin })
                {
                    foreach (float side in new[] { -PierEdgeMargin, 0f, PierEdgeMargin })
                    {
                        Vector2 inside = pier.Centre + pier.Out * (along * pier.HalfLength) + across * (side * pier.HalfWidth);
                        Assert.IsTrue(world.PierAt(inside.x, inside.y), $"{id}: on the pier at {along}, {side}");
                    }
                }

                Vector2 beside = pier.Centre + across * (pier.HalfWidth + PierOutsideMetres);
                Vector2 beyond = pier.Centre + pier.Out * (pier.HalfLength + PierOutsideMetres);
                Vector2 inland = pier.Centre - pier.Out * (pier.HalfLength + PierOutsideMetres);
                Assert.IsFalse(world.PierAt(beside.x, beside.y), $"{id}: beside the pier");
                Assert.IsFalse(world.PierAt(beyond.x, beyond.y), $"{id}: past its end");
                Assert.IsFalse(world.PierAt(inland.x, inland.y), $"{id}: inland of it");
                Assert.IsFalse(world.PierAt(site.Centre.x, site.Centre.y), $"{id}: the island's middle");
                checkedIslands++;
            }

            Assert.That(checkedIslands, Is.GreaterThan(0));
            Assert.IsFalse(world.PierAt(0f, 0f), "the start island has no pier");
        }

        [Test]
        public void Heights_StayBetweenTheSeabedAndThePeak()
        {
            var world = new WorldGenerator(Seed, _settings);
            for (float x = -2000f; x < 2000f; x += 13f)
            {
                for (float z = -600f; z < 600f; z += 29f)
                {
                    float height = world.HeightAt(x, z);
                    Assert.That(height, Is.InRange(_settings.Seabed - Tolerance, _settings.Peak.y + Tolerance));
                }
            }
        }

        [Test]
        public void StartIsland_IsAtTheOrigin_WithThePropsWhereTheyBelong([Values(1, 777, -42)] int seed)
        {
            var world = new WorldGenerator(seed, _settings);

            Assert.IsTrue(world.TryGetIsland(new CellCoord(0, 0), out IslandSite site));
            Assert.AreEqual(Vector2.zero, site.Centre);
            Assert.That(world.HeightAt(0f, 0f), Is.GreaterThan(0f), "land at the origin");
            Assert.That(world.HeightAt(2f, 6.5f), Is.GreaterThan(0f), "the deck props stand on land");
            Assert.That(world.HeightAt(0f, 40f), Is.LessThan(-2f), "the floating props are in water");
            Assert.That(world.HeightAt(0f, 55f), Is.LessThan(-10f), "the sloop starts in deep water");
            Assert.That(world.HeightAt(-35f, 70f), Is.LessThan(-10f), "the brig lies in deep water");
        }

        /// <summary>The share of cells with an island in the open sea regions, and in the archipelagos.</summary>
        private (float open, float archipelago) IslandShares(WorldGenerator world)
        {
            int openCells = 0;
            int openIslands = 0;
            int archipelagoCells = 0;
            int archipelagoIslands = 0;
            for (int x = -Span; x <= Span; x++)
            {
                for (int z = -Span; z <= Span; z++)
                {
                    var cell = new CellCoord(x, z);
                    bool has = world.TryGetIsland(cell, out _);
                    RegionKind kind = world.KindOf(world.RegionAt(cell));
                    if (kind == RegionKind.OpenSea)
                    {
                        openCells++;
                        openIslands += has ? 1 : 0;
                    }
                    else if (kind == RegionKind.Archipelago)
                    {
                        archipelagoCells++;
                        archipelagoIslands += has ? 1 : 0;
                    }
                }
            }
            return ((float)openIslands / openCells, (float)archipelagoIslands / archipelagoCells);
        }

        /// <summary>The highest ground under <paramref name="rect"/>, sampled on a grid.</summary>
        private static float HighestUnder(WorldGenerator world, in OrientedRect rect)
        {
            float highest = float.MinValue;
            Vector2 across = Across(rect.Out);
            for (float along = -rect.HalfLength; along <= rect.HalfLength; along += FootprintStep)
            {
                for (float side = -rect.HalfWidth; side <= rect.HalfWidth; side += FootprintStep)
                {
                    Vector2 at = rect.Centre + rect.Out * along + across * side;
                    highest = Mathf.Max(highest, world.HeightAt(at.x, at.y));
                }
            }
            return highest;
        }

        /// <summary>Whether two turned rectangles share any area: no axis of either separates them.</summary>
        private static bool Overlap(in OrientedRect a, in OrientedRect b)
        {
            Vector2 aAcross = Across(a.Out);
            Vector2 bAcross = Across(b.Out);
            return !Separated(a, b, a.Out) && !Separated(a, b, aAcross) && !Separated(a, b, b.Out) && !Separated(a, b, bAcross);
        }

        private static bool Separated(in OrientedRect a, in OrientedRect b, Vector2 axis)
        {
            return Mathf.Abs(Vector2.Dot(b.Centre - a.Centre, axis)) > Extent(a, axis) + Extent(b, axis);
        }

        private static float Extent(in OrientedRect rect, Vector2 axis)
        {
            return rect.HalfLength * Mathf.Abs(Vector2.Dot(rect.Out, axis)) + rect.HalfWidth * Mathf.Abs(Vector2.Dot(Across(rect.Out), axis));
        }

        private static Vector2 Across(Vector2 direction) => new Vector2(-direction.y, direction.x);

        /// <summary>The gap between two rectangles that do not overlap: the least distance from a corner of one to the other.</summary>
        private static float Gap(in OrientedRect a, in OrientedRect b)
        {
            return Mathf.Min(CornerGap(a, b), CornerGap(b, a));
        }

        private static float CornerGap(in OrientedRect from, in OrientedRect to)
        {
            float gap = float.MaxValue;
            Vector2 along = from.Out * from.HalfLength;
            Vector2 across = Across(from.Out) * from.HalfWidth;
            foreach (Vector2 corner in new[] { from.Centre + along + across, from.Centre + along - across, from.Centre - along + across, from.Centre - along - across })
            {
                gap = Mathf.Min(gap, to.DistanceOutside(corner));
            }
            return gap;
        }

        private static bool RecordedIn(WorldGenerator world, RegionCoord region, CellCoord cell)
        {
            for (int i = 0; i < world.SettledCount(region); i++)
            {
                if (world.Settled(region, i).Cell.Equals(cell))
                {
                    return true;
                }
            }
            return false;
        }

        private System.Collections.Generic.IEnumerable<IslandSite> SettledIslands(WorldGenerator world)
        {
            for (int rx = -RegionSpan; rx <= RegionSpan; rx++)
            {
                for (int rz = -RegionSpan; rz <= RegionSpan; rz++)
                {
                    var region = new RegionCoord(rx, rz);
                    for (int i = 0; i < world.SettledCount(region); i++)
                    {
                        yield return world.Settled(region, i);
                    }
                }
            }
        }
    }
}
