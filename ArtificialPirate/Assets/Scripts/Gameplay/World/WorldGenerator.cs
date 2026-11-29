namespace Game.Gameplay.World
{
    using System.Collections.Generic;
    using UnityEngine;

    /// <summary>
    /// The world from a seed. The plane is cut into square cells, cell (0, 0) centred on the
    /// origin; each cell's draws come from a hash of the seed and its coordinates, so any cell can
    /// be asked for in any order and always comes out the same. A cell holds at most one island,
    /// centred anywhere in it and free to spill into the next cells but no further, so
    /// <see cref="HeightAt"/> asks the 3 x 3 cells around a point and takes the highest ground.
    /// The origin's cell always holds the start island, with open water kept around it.
    /// Cells are grouped into square regions, each open sea, an archipelago or a settled
    /// archipelago by a draw of its own: the region sets its cells' island chance, and a settled
    /// one holds up to <see cref="SO_WorldSettings.SettledPerRegion"/> settled islands, each with
    /// the room a village needs kept clear of other islands, about half of them with a fort beside the village. A cell's island is kept once worked out. See docs/systems/world.md.
    /// </summary>
    public sealed class WorldGenerator
    {
        private const int StartIslandSeed = 1; // the start island has the same shape in every world
        private const int StreamSalt = 0x2C1B3C6D;
        private const int HillSalt = 0x68E31DA4;
        private const int WarpXSalt = 0x1B56C4E9;
        private const int WarpZSalt = 0x7F4A7C15;
        private const int CoastOctaves = 2;
        private const int HillOctaves = 3;
        private const int WarpOctaves = 2;
        private const float CoastFeature = 0.5f; // coastline bays and points about half a radius apart
        private const float HillFeature = 0.35f;
        private const float HalfTurnDeg = 180f;
        private const float RootStep = 1f; // the march from the centre to the waterline, in metres
        private const float FixedStep = 1f; // the march out from the origin to the fixed island's place, in metres
        private const int KeepClearCells = 2; // how many cells away a settled island's keep-clear area can still reach another cell's island
        private const float WarpFeature = 1.6f;

        // Each draw a cell makes has its own stream, so adding one later moves none of the others.
        private const int PresenceStream = 1;
        private const int RadiusStream = 2;
        private const int PeakStream = 3;
        private const int OffsetXStream = 4;
        private const int OffsetZStream = 5;
        private const int SeedStream = 6;
        private const int StretchStream = 7;
        private const int AngleStream = 8;
        private const int LobeCountStream = 9;
        private const int LobeBXStream = 10;
        private const int LobeBZStream = 11;
        private const int LobeBSizeStream = 12;
        private const int LobeCXStream = 13;
        private const int LobeCZStream = 14;
        private const int LobeCSizeStream = 15;
        private const int WindStream = 16;
        private const int RegionKindStream = 17;
        private const int SettledCellStream = 18;
        private const int SettledRadiusStream = 19;
        private const int SettledPeakStream = 20;
        private const int SettledOffsetXStream = 21;
        private const int SettledOffsetZStream = 22;
        private const int ExtraSettledCellStream = 23; // the cell of each settled island after the first, its place mixed into the hash
        private const float FullTurnDeg = 360f;

        // Draws from a settled island's own seed, hashed with the stream; the streamer's layout and mirroring take 1 and 2.
        private const int FortStream = 3;
        private const int FortEndStream = 4;
        private const float FortEndShare = 0.5f; // either end of the strip as likely
        private const float FortStep = 1f; // the march inland to the fort's place, in metres

        private readonly SO_WorldSettings _settings;
        private readonly int _seed;
        private readonly Dictionary<CellCoord, (bool has, IslandSite site)> _sites = new Dictionary<CellCoord, (bool, IslandSite)>();
        private static readonly IslandSite[] NoSites = new IslandSite[0];

        private readonly Dictionary<RegionCoord, (RegionKind kind, IslandSite[] sites)> _regions = new Dictionary<RegionCoord, (RegionKind, IslandSite[])>();
        private IslandSite _fixed;
        private bool _fixedMade;

        /// <summary>The world of <paramref name="seed"/>, shaped by <paramref name="settings"/>.</summary>
        public WorldGenerator(int seed, SO_WorldSettings settings)
        {
            _seed = seed;
            _settings = settings;
        }

        /// <summary>The world's seed.</summary>
        public int Seed => _seed;

        /// <summary>Where the world's wind comes from, in degrees clockwise from north: steady, and the same for the same seed.</summary>
        public float WindFromDeg => Draw(new CellCoord(0, 0), WindStream) * FullTurnDeg;

        /// <summary>The settings it is shaped by.</summary>
        public SO_WorldSettings Settings => _settings;

        /// <summary>The cell holding the point (<paramref name="x"/>, <paramref name="z"/>).</summary>
        public CellCoord CellAt(float x, float z)
        {
            float size = _settings.CellSize;
            return new CellCoord(Mathf.FloorToInt(x / size + 0.5f), Mathf.FloorToInt(z / size + 0.5f));
        }

        /// <summary>The centre of <paramref name="cell"/> on the water plane (x, z).</summary>
        public Vector2 CellCentre(CellCoord cell)
        {
            return new Vector2(cell.X, cell.Z) * _settings.CellSize;
        }

        /// <summary>
        /// The settled island every world has just outside the start clearing, upwind of the
        /// origin so its lee strip and pier face the start.
        /// </summary>
        public IslandSite FixedSettled
        {
            get
            {
                if (!_fixedMade)
                {
                    _fixed = MakeFixed();
                    _fixedMade = true;
                }
                return _fixed;
            }
        }

        /// <summary>The region holding <paramref name="cell"/>.</summary>
        public RegionCoord RegionAt(CellCoord cell)
        {
            return new RegionCoord(FloorDiv(cell.X, _settings.RegionCells), FloorDiv(cell.Z, _settings.RegionCells));
        }

        /// <summary>What <paramref name="region"/> holds.</summary>
        public RegionKind KindOf(RegionCoord region)
        {
            return Region(region).kind;
        }

        /// <summary>How many settled islands <paramref name="region"/> holds: none unless it is a settled one.</summary>
        public int SettledCount(RegionCoord region)
        {
            return Region(region).sites.Length;
        }

        /// <summary>The <paramref name="index"/>th settled island of <paramref name="region"/>, below <see cref="SettledCount"/>.</summary>
        public IslandSite Settled(RegionCoord region, int index)
        {
            return Region(region).sites[index];
        }

        /// <summary>The island of <paramref name="cell"/>, if it has one.</summary>
        public bool TryGetIsland(CellCoord cell, out IslandSite site)
        {
            if (!_sites.TryGetValue(cell, out (bool has, IslandSite site) entry))
            {
                entry.has = Make(cell, out entry.site);
                _sites.Add(cell, entry);
            }
            site = entry.site;
            return entry.has;
        }

        /// <summary>Whether any island reaches into <paramref name="cell"/>.</summary>
        public bool AnyIslandOver(CellCoord cell)
        {
            float half = _settings.CellSize * 0.5f;
            var area = new Rect(CellCentre(cell) - Vector2.one * half, Vector2.one * (2f * half));
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (TryGetIsland(new CellCoord(cell.X + dx, cell.Z + dz), out IslandSite site) && site.Bounds.Overlaps(area))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>
        /// The ground's height at (<paramref name="x"/>, <paramref name="z"/>), in metres; the
        /// waterline is 0. The highest of the islands that reach the point, or the open seabed.
        /// </summary>
        public float HeightAt(float x, float z)
        {
            CellCoord cell = CellAt(x, z);
            var point = new Vector2(x, z);
            float height = _settings.Seabed;
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (TryGetIsland(new CellCoord(cell.X + dx, cell.Z + dz), out IslandSite site) && site.Bounds.Contains(point))
                    {
                        height = Mathf.Max(height, IslandHeight(site, x, z));
                    }
                }
            }
            return height;
        }

        /// <summary>
        /// Whether (<paramref name="x"/>, <paramref name="z"/>) is on the pier of a settled island,
        /// asking the 3 x 3 cells around it as <see cref="HeightAt"/> does.
        /// </summary>
        public bool PierAt(float x, float z)
        {
            CellCoord cell = CellAt(x, z);
            var point = new Vector2(x, z);
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (TryGetIsland(new CellCoord(cell.X + dx, cell.Z + dz), out IslandSite site)
                        && site.Settlement.Settled && site.Settlement.Pier.Contains(point))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>
        /// The ground's height from <paramref name="site"/> alone. The point is first pushed
        /// about by noise (the warp), then measured against each lobe: an ellipse along the
        /// island's length whose edge wanders with noise. Inside the highest lobe the land is a
        /// cone varied by hills and raised to a power; outside, a smooth slope to the seabed.
        /// </summary>
        public float IslandHeight(in IslandSite site, float x, float z)
        {
            float radius = site.Radius;
            float warpScale = 1f / (radius * WarpFeature);
            float warp = site.Warp * radius;
            float px = x + (2f * WorldHash.Fractal(site.Seed ^ WarpXSalt, x * warpScale, z * warpScale, WarpOctaves) - 1f) * warp;
            float pz = z + (2f * WorldHash.Fractal(site.Seed ^ WarpZSalt, x * warpScale, z * warpScale, WarpOctaves) - 1f) * warp;

            float coastScale = 1f / (radius * CoastFeature);
            float coast = 1f + site.CoastWobble * (2f * WorldHash.Fractal(site.Seed, px * coastScale, pz * coastScale, CoastOctaves) - 1f);

            float dx = px - site.Centre.x;
            float dz = pz - site.Centre.y;
            float cos = Mathf.Cos(site.Angle);
            float sin = Mathf.Sin(site.Angle);
            float along = dx * cos + dz * sin;
            float across = -dx * sin + dz * cos;

            float rise = LobeRise(site, along, across, coast, Vector2.zero, 1f);
            if (site.LobeB.Size > 0f)
            {
                rise = Mathf.Max(rise, LobeRise(site, along, across, coast, site.LobeB.Offset, site.LobeB.Size));
            }
            if (site.LobeC.Size > 0f)
            {
                rise = Mathf.Max(rise, LobeRise(site, along, across, coast, site.LobeC.Offset, site.LobeC.Size));
            }

            if (rise > 0f)
            {
                float hillScale = 1f / (radius * HillFeature);
                float hill = WorldHash.Fractal(site.Seed ^ HillSalt, x * hillScale, z * hillScale, HillOctaves);
                float land = rise * Mathf.Lerp(1f, 2f * hill, _settings.Hills);
                float height = site.Peak * Mathf.Pow(Mathf.Clamp01(land), _settings.Redistribution);
                return site.Settlement.Settled ? StripBlend(site.Settlement.Strip, x, z, rise * radius, height) : height;
            }

            float t = Mathf.Clamp01(-rise * radius / _settings.ShelfWidth);
            return _settings.Seabed * t * t * (3f - 2f * t);
        }

        /// <summary>
        /// <paramref name="height"/> blended to the strip's height: fully inside the strip, fading
        /// in over the first metres inland of the waterline (<paramref name="inland"/>, the land's
        /// distance from it) so the beach still rises from the water, and fading out over a margin
        /// outside the strip's edges.
        /// </summary>
        private float StripBlend(in OrientedRect strip, float x, float z, float inland, float height)
        {
            float beach = Smooth(inland / _settings.StripBeach);
            float edge = 1f - Smooth(strip.DistanceOutside(new Vector2(x, z)) / _settings.StripMargin);
            return Mathf.Lerp(height, _settings.StripHeight, beach * edge);
        }

        private static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        /// <summary>A lobe's rise: its size at its centre, 0 at its wandering edge, negative beyond (radii).</summary>
        private static float LobeRise(in IslandSite site, float along, float across, float coast, Vector2 offset, float size)
        {
            float u = (along - offset.x * site.Radius) / site.Stretch;
            float v = across - offset.y * site.Radius;
            float distance = Mathf.Sqrt(u * u + v * v) / (site.Radius * size * coast);
            return (1f - distance) * size;
        }

        private bool Make(CellCoord cell, out IslandSite site)
        {
            if (cell.X == 0 && cell.Z == 0)
            {
                site = Site(cell, Vector2.zero, _settings.StartRadius, _settings.StartPeak, 1f, 0f, default, default, 0f, _settings.CoastWobble, StartIslandSeed);
                return true;
            }

            RegionCoord region = RegionAt(cell);
            IslandSite[] settled = Region(region).sites;
            for (int i = 0; i < settled.Length; i++)
            {
                if (settled[i].Cell.Equals(cell))
                {
                    site = settled[i];
                    return true;
                }
            }
            site = default;
            float chance = KindOf(region) == RegionKind.OpenSea ? _settings.OpenSeaChance : _settings.ArchipelagoChance;
            if (Draw(cell, PresenceStream) >= chance)
            {
                return false;
            }

            Vector2 centre = CellCentre(cell) + new Vector2(Draw(cell, OffsetXStream) - 0.5f, Draw(cell, OffsetZStream) - 0.5f) * _settings.CellSize;
            Vector2 radii = _settings.Radius;
            float radius = Mathf.Lerp(radii.x, radii.y, Draw(cell, RadiusStream));
            Vector2 peaks = _settings.Peak;
            float peak = Mathf.Lerp(peaks.x, peaks.y, Draw(cell, PeakStream));
            float stretch = Mathf.Lerp(1f, _settings.Stretch, Draw(cell, StretchStream));
            float angle = Draw(cell, AngleStream) * Mathf.PI;
            int lobes = Mathf.Min(Mathf.FloorToInt(Draw(cell, LobeCountStream) * (_settings.Lobes + 1)), _settings.Lobes);
            IslandLobe lobeB = lobes >= 1 ? Lobe(cell, LobeBXStream, LobeBZStream, LobeBSizeStream) : default;
            IslandLobe lobeC = lobes >= 2 ? Lobe(cell, LobeCXStream, LobeCZStream, LobeCSizeStream) : default;
            int seed = (int)WorldHash.Hash(StreamSeed(SeedStream), cell.X, cell.Z);

            site = Shaped(cell, centre, radius, peak, stretch, angle, lobeB, lobeC, _settings.Warp, _settings.CoastWobble, seed);
            return ClearsStart(site.Bounds) && !InKeepClear(cell, site.Bounds);
        }

        /// <summary>The kind of a region and its settled islands, worked out once.</summary>
        private (RegionKind kind, IslandSite[] sites) Region(RegionCoord region)
        {
            if (!_regions.TryGetValue(region, out (RegionKind kind, IslandSite[] sites) entry))
            {
                RegionKind drawn = DrawnKind(region);
                entry.sites = MakeSettled(region, drawn);
                entry.kind = entry.sites.Length > 0 ? RegionKind.Settled : drawn == RegionKind.Settled ? RegionKind.Archipelago : drawn;
                _regions.Add(region, entry);
            }
            return entry;
        }

        private RegionKind DrawnKind(RegionCoord region)
        {
            float draw = Draw(region.X, region.Z, RegionKindStream);
            if (draw < _settings.OpenSeaShare)
            {
                return RegionKind.OpenSea;
            }
            return draw < _settings.OpenSeaShare + _settings.SettledShare ? RegionKind.Settled : RegionKind.Archipelago;
        }

        /// <summary>
        /// The settled islands of a region, up to <see cref="SO_WorldSettings.SettledPerRegion"/>:
        /// the fixed one in its region (it counts as one), none in the origin's otherwise (the
        /// start island fills it), else each in its drawn cell, or the next one round the region
        /// if that island would reach into the start clearing, clash with another settled island
        /// or fall in a cell already holding one. A region that fits only some keeps those; if
        /// none fit it has none and is an archipelago.
        /// </summary>
        private IslandSite[] MakeSettled(RegionCoord region, RegionKind drawn)
        {
            IslandSite fixedIsland = FixedSettled;
            var placed = new List<IslandSite>(_settings.SettledPerRegion);
            if (region.Equals(RegionAt(fixedIsland.Cell)))
            {
                placed.Add(fixedIsland);
            }
            else if (drawn != RegionKind.Settled || region.Equals(RegionAt(new CellCoord(0, 0))))
            {
                return NoSites;
            }

            while (placed.Count < _settings.SettledPerRegion && TryPlaceSettled(region, placed, out IslandSite site))
            {
                placed.Add(site);
            }
            return placed.ToArray();
        }

        /// <summary>The next settled island of <paramref name="region"/>, which already holds <paramref name="placed"/>.</summary>
        private bool TryPlaceSettled(RegionCoord region, List<IslandSite> placed, out IslandSite site)
        {
            site = default;
            int side = _settings.RegionCells;
            int cells = side * side;
            float draw = placed.Count == 0
                ? Draw(region.X, region.Z, SettledCellStream)
                : WorldHash.Unit(WorldHash.Hash((int)WorldHash.Hash(StreamSeed(ExtraSettledCellStream), region.X, region.Z), placed.Count, 0));
            int first = Mathf.Min(Mathf.FloorToInt(draw * cells), cells - 1);
            for (int i = 0; i < cells; i++)
            {
                int index = (first + i) % cells;
                var cell = new CellCoord(region.X * side + index % side, region.Z * side + index / side);
                if (HoldsSettled(placed, cell))
                {
                    continue;
                }
                Vector2 centre = CellCentre(cell) + new Vector2(Draw(cell, SettledOffsetXStream) - 0.5f, Draw(cell, SettledOffsetZStream) - 0.5f) * _settings.CellSize;
                Vector2 radii = _settings.SettledRadius;
                float radius = Mathf.Lerp(radii.x, radii.y, Draw(cell, SettledRadiusStream));
                Vector2 peaks = _settings.SettledPeak;
                float peak = Mathf.Lerp(peaks.x, peaks.y, Draw(cell, SettledPeakStream));
                int seed = (int)WorldHash.Hash(StreamSeed(SeedStream), cell.X, cell.Z);
                IslandSite round = SettledShape(cell, centre, radius, peak, seed);
                if (!ClearsStart(round.Bounds))
                {
                    continue;
                }
                IslandSite settled = Settle(round, false);
                if (!ClashesWithSettled(region, settled, placed))
                {
                    site = settled;
                    return true;
                }
            }
            return false;
        }

        private static bool HoldsSettled(List<IslandSite> placed, CellCoord cell)
        {
            for (int i = 0; i < placed.Count; i++)
            {
                if (placed[i].Cell.Equals(cell))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// The fixed settled island: round, upwind of the origin on the wind's bearing, at the
        /// least distance where its bounds clear the start clearing. Its draws come from the
        /// origin's cell, since its own cell depends on where it ends up.
        /// </summary>
        private IslandSite MakeFixed()
        {
            var origin = new CellCoord(0, 0);
            Vector2 peaks = _settings.SettledPeak;
            float peak = Mathf.Lerp(peaks.x, peaks.y, Draw(origin, SettledPeakStream));
            int seed = (int)WorldHash.Hash(StreamSeed(SeedStream), origin.X, origin.Z);
            float windRad = WindFromDeg * Mathf.Deg2Rad;
            var upwind = new Vector2(Mathf.Sin(windRad), Mathf.Cos(windRad));

            float distance = 0f;
            IslandSite round;
            do
            {
                distance += FixedStep;
                Vector2 centre = upwind * distance;
                round = SettledShape(CellAt(centre.x, centre.y), centre, _settings.FixedSettledRadius, peak, seed);
            }
            while (!ClearsStart(round.Bounds));
            return Settle(round, true);
        }

        /// <summary>A round settled island with its own low warp and coast wobble.</summary>
        private IslandSite SettledShape(CellCoord cell, Vector2 centre, float radius, float peak, int seed)
        {
            return Shaped(cell, centre, radius, peak, 1f, 0f, default, default, _settings.SettledWarp, _settings.SettledCoastWobble, seed);
        }

        /// <summary>
        /// <paramref name="site"/> with its settlement: the root is where the ground crosses the
        /// waterline marching out from the centre along the lee bearing (the wind's way), the
        /// strip lies inland of it and the pier runs out from just inland of it. A share of the
        /// islands, drawn from the island's seed, and every one with <paramref name="alwaysFort"/>,
        /// also get a fort.
        /// </summary>
        private IslandSite Settle(in IslandSite site, bool alwaysFort)
        {
            float bearing = Mathf.Repeat(WindFromDeg + HalfTurnDeg, FullTurnDeg);
            var seaward = new Vector2(Mathf.Sin(bearing * Mathf.Deg2Rad), Mathf.Cos(bearing * Mathf.Deg2Rad));

            Vector2 root = site.Centre;
            int steps = Mathf.CeilToInt(Reach(site) / RootStep);
            for (int i = 1; i <= steps; i++)
            {
                Vector2 at = site.Centre + seaward * (i * RootStep);
                if (IslandHeight(site, at.x, at.y) <= 0f)
                {
                    break;
                }
                root = at;
            }

            Vector2 strip = _settings.StripSize;
            float pierWidth = _settings.PierWidth;
            float sideHalf = Mathf.Max(strip.x * 0.5f, pierWidth * 0.5f + _settings.PierSide);
            OrientedRect keepClear = OrientedRect.Span(root, seaward, -strip.y, _settings.PierLength + _settings.PierApproach, sideHalf * 2f);
            var settlement = new IslandSettlement(
                root,
                bearing,
                seaward,
                OrientedRect.Span(root, seaward, -strip.y, 0f, strip.x),
                OrientedRect.Span(root, seaward, -_settings.PierInland, _settings.PierLength, pierWidth),
                keepClear);
            IslandSite settled = site.WithSettlement(settlement);
            bool fort = alwaysFort || WorldHash.Unit(WorldHash.Hash(site.Seed, FortStream, 0)) < _settings.FortShare;
            return fort ? WithFort(settled) : settled;
        }

        /// <summary>
        /// <paramref name="site"/> with a fort beyond one end of its strip, the end drawn from its
        /// seed: from a point <see cref="SO_WorldSettings.FortAlong"/> along the shore from the root and
        /// out at sea, marching inland against the lee bearing to where the island's own ground first
        /// reaches <see cref="SO_WorldSettings.FortGround"/>, facing out from the island's centre.
        /// Unchanged if the ground never reaches it.
        /// </summary>
        private IslandSite WithFort(in IslandSite site)
        {
            IslandSettlement settlement = site.Settlement;
            float end = WorldHash.Unit(WorldHash.Hash(site.Seed, FortEndStream, 0)) < FortEndShare ? 1f : -1f;
            Vector2 alongShore = new Vector2(settlement.Seaward.y, -settlement.Seaward.x) * end;
            Vector2 start = settlement.Root + alongShore * _settings.FortAlong + settlement.Seaward * _settings.FortOffshore;
            int steps = Mathf.CeilToInt((_settings.FortOffshore + Reach(site)) / FortStep);
            for (int i = 0; i <= steps; i++)
            {
                Vector2 at = start - settlement.Seaward * (i * FortStep);
                if (IslandHeight(site, at.x, at.y) < _settings.FortGround)
                {
                    continue;
                }
                Vector2 facing = (at - site.Centre).normalized;
                float facingDeg = Mathf.Repeat(Mathf.Atan2(facing.x, facing.y) * Mathf.Rad2Deg, FullTurnDeg);
                Vector2 size = _settings.FortSize;
                OrientedRect footprint = OrientedRect.Span(at, facing, -size.y, 0f, size.x);
                return site.WithSettlement(settlement.WithFort(at, facingDeg, footprint));
            }
            return site;
        }

        private bool ClearsStart(Rect bounds)
        {
            float nearestX = Mathf.Clamp(0f, bounds.xMin, bounds.xMax);
            float nearestZ = Mathf.Clamp(0f, bounds.yMin, bounds.yMax);
            return nearestX * nearestX + nearestZ * nearestZ >= _settings.StartClearing * _settings.StartClearing;
        }

        /// <summary>Whether <paramref name="bounds"/> overlap the keep-clear area or the fort of a settled island near <paramref name="cell"/>.</summary>
        private bool InKeepClear(CellCoord cell, Rect bounds)
        {
            RegionCoord low = RegionAt(new CellCoord(cell.X - KeepClearCells, cell.Z - KeepClearCells));
            RegionCoord high = RegionAt(new CellCoord(cell.X + KeepClearCells, cell.Z + KeepClearCells));
            for (int x = low.X; x <= high.X; x++)
            {
                for (int z = low.Z; z <= high.Z; z++)
                {
                    var other = new RegionCoord(x, z);
                    int count = SettledCount(other);
                    for (int i = 0; i < count; i++)
                    {
                        if (InTheWayOf(Settled(other, i), bounds))
                        {
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        /// <summary>
        /// Whether <paramref name="site"/> and a settled island are in each other's way: one of
        /// <paramref name="placed"/>, the islands its own region holds so far, or one of a region
        /// that outranks <paramref name="region"/> (the fixed one's, then the lower coordinates).
        /// Only outranking regions are asked, so the question never loops; the fixed region's
        /// islands answer to none but their own.
        /// </summary>
        private bool ClashesWithSettled(RegionCoord region, in IslandSite site, List<IslandSite> placed)
        {
            for (int i = 0; i < placed.Count; i++)
            {
                if (InEachOthersWay(site, placed[i]))
                {
                    return true;
                }
            }

            RegionCoord fixedRegion = RegionAt(FixedSettled.Cell);
            if (region.Equals(fixedRegion))
            {
                return false;
            }
            RegionCoord low = RegionAt(new CellCoord(site.Cell.X - KeepClearCells, site.Cell.Z - KeepClearCells));
            RegionCoord high = RegionAt(new CellCoord(site.Cell.X + KeepClearCells, site.Cell.Z + KeepClearCells));
            for (int x = low.X; x <= high.X; x++)
            {
                for (int z = low.Z; z <= high.Z; z++)
                {
                    var other = new RegionCoord(x, z);
                    bool outranks = other.Equals(fixedRegion) || x < region.X || (x == region.X && z < region.Z);
                    if (!outranks)
                    {
                        continue;
                    }
                    int count = SettledCount(other);
                    for (int i = 0; i < count; i++)
                    {
                        if (InEachOthersWay(site, Settled(other, i)))
                        {
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        private static bool InEachOthersWay(in IslandSite a, in IslandSite b)
        {
            return InTheWayOf(b, a.Bounds) || InTheWayOf(a, b.Bounds);
        }

        /// <summary>Whether <paramref name="bounds"/> reach into <paramref name="settled"/>'s keep-clear area or onto its fort.</summary>
        private static bool InTheWayOf(in IslandSite settled, Rect bounds)
        {
            IslandSettlement settlement = settled.Settlement;
            return settlement.KeepClear.Overlaps(bounds) || (settlement.HasFort && settlement.FortFootprint.Overlaps(bounds));
        }

        private static int FloorDiv(int value, int divisor)
        {
            int quotient = value / divisor;
            return value % divisor < 0 ? quotient - 1 : quotient;
        }

        private IslandLobe Lobe(CellCoord cell, int xStream, int zStream, int sizeStream)
        {
            var offset = new Vector2(Draw(cell, xStream) * 2f - 1f, Draw(cell, zStream) * 2f - 1f) * _settings.LobeSpread;
            Vector2 sizes = _settings.LobeSize;
            return new IslandLobe(offset, Mathf.Lerp(sizes.x, sizes.y, Draw(cell, sizeStream)));
        }

        /// <summary>The farthest the site's bounds reach from its centre along x or z.</summary>
        private static float Reach(in IslandSite site)
        {
            Rect b = site.Bounds;
            return Mathf.Max(
                Mathf.Max(site.Centre.x - b.xMin, b.xMax - site.Centre.x),
                Mathf.Max(site.Centre.y - b.yMin, b.yMax - site.Centre.y));
        }

        /// <summary>The part of the bounds that does not grow with the radius: the seabed slope along the island's length.</summary>
        private float ShelfPad(in IslandSite site)
        {
            return _settings.ShelfWidth * site.Stretch * (1f + site.CoastWobble);
        }

        /// <summary>A site, its radius shrunk if its bounds would reach past the next cell.</summary>
        private IslandSite Shaped(
            CellCoord cell, Vector2 centre, float radius, float peak, float stretch, float angle,
            IslandLobe lobeB, IslandLobe lobeC, float warp, float coastWobble, int seed)
        {
            IslandSite site = Site(cell, centre, radius, peak, stretch, angle, lobeB, lobeC, warp, coastWobble, seed);
            float reach = Reach(site);
            float shelf = ShelfPad(site);
            if (reach > _settings.CellSize)
            {
                radius *= (_settings.CellSize - shelf) / (reach - shelf);
                site = Site(cell, centre, radius, peak, stretch, angle, lobeB, lobeC, warp, coastWobble, seed);
            }
            return site;
        }

        /// <summary>A site with its bounds: every lobe's ellipse at its widest coastline, turned, plus the warp and the shelf.</summary>
        private IslandSite Site(
            CellCoord cell, Vector2 centre, float radius, float peak, float stretch, float angle,
            IslandLobe lobeB, IslandLobe lobeC, float warp, float coastWobble, int seed)
        {
            float widest = 1f + coastWobble;
            float cos = Mathf.Cos(angle);
            float sin = Mathf.Sin(angle);
            Vector2 min = centre;
            Vector2 max = centre;
            Grow(new IslandLobe(Vector2.zero, 1f));
            if (lobeB.Size > 0f)
            {
                Grow(lobeB);
            }
            if (lobeC.Size > 0f)
            {
                Grow(lobeC);
            }

            float pad = warp * radius + _settings.ShelfWidth * stretch * widest;
            var bounds = Rect.MinMaxRect(min.x - pad, min.y - pad, max.x + pad, max.y + pad);
            return new IslandSite(cell, centre, radius, peak, stretch, angle, lobeB, lobeC, warp, coastWobble, bounds, seed);

            void Grow(IslandLobe lobe)
            {
                float along = lobe.Offset.x * radius;
                float across = lobe.Offset.y * radius;
                var at = new Vector2(centre.x + along * cos - across * sin, centre.y + along * sin + across * cos);
                float a = radius * lobe.Size * widest * stretch;
                float b = radius * lobe.Size * widest;
                float halfX = Mathf.Sqrt(a * a * cos * cos + b * b * sin * sin);
                float halfZ = Mathf.Sqrt(a * a * sin * sin + b * b * cos * cos);
                min = Vector2.Min(min, at - new Vector2(halfX, halfZ));
                max = Vector2.Max(max, at + new Vector2(halfX, halfZ));
            }
        }

        private float Draw(CellCoord cell, int stream)
        {
            return Draw(cell.X, cell.Z, stream);
        }

        private float Draw(int x, int z, int stream)
        {
            return WorldHash.Unit(WorldHash.Hash(StreamSeed(stream), x, z));
        }

        private int StreamSeed(int stream)
        {
            return unchecked(_seed ^ (stream * StreamSalt));
        }
    }
}
