namespace Game.Gameplay.World
{
    using UnityEngine;

    /// <summary>A cell's address: integer coordinates, cell (0, 0) centred on the origin.</summary>
    public readonly struct CellCoord : System.IEquatable<CellCoord>
    {
        /// <summary>Column, along world X.</summary>
        public readonly int X;

        /// <summary>Row, along world Z.</summary>
        public readonly int Z;

        /// <summary>The cell at column <paramref name="x"/> and row <paramref name="z"/>.</summary>
        public CellCoord(int x, int z)
        {
            X = x;
            Z = z;
        }

        /// <inheritdoc/>
        public bool Equals(CellCoord other) => X == other.X && Z == other.Z;

        /// <inheritdoc/>
        public override bool Equals(object obj) => obj is CellCoord other && Equals(other);

        /// <inheritdoc/>
        public override int GetHashCode() => (int)WorldHash.Hash(0, X, Z);

        /// <inheritdoc/>
        public override string ToString() => $"({X}, {Z})";
    }

    /// <summary>A region's address: integer coordinates, region (0, 0) holding cell (0, 0).</summary>
    public readonly struct RegionCoord : System.IEquatable<RegionCoord>
    {
        /// <summary>Column, along world X.</summary>
        public readonly int X;

        /// <summary>Row, along world Z.</summary>
        public readonly int Z;

        /// <summary>The region at column <paramref name="x"/> and row <paramref name="z"/>.</summary>
        public RegionCoord(int x, int z)
        {
            X = x;
            Z = z;
        }

        /// <inheritdoc/>
        public bool Equals(RegionCoord other) => X == other.X && Z == other.Z;

        /// <inheritdoc/>
        public override bool Equals(object obj) => obj is RegionCoord other && Equals(other);

        /// <inheritdoc/>
        public override int GetHashCode() => (int)WorldHash.Hash(0, X, Z);

        /// <inheritdoc/>
        public override string ToString() => $"region ({X}, {Z})";
    }

    /// <summary>What a region of cells holds.</summary>
    public enum RegionKind
    {
        /// <summary>Few or no islands.</summary>
        OpenSea,

        /// <summary>Many islands, none settled.</summary>
        Archipelago,

        /// <summary>Many islands, one of them settled.</summary>
        Settled,
    }

    /// <summary>
    /// A rectangle on the water plane turned to face a direction: <see cref="Out"/> is its
    /// long axis (seaward, for a settlement's rectangles) and the width runs across it.
    /// </summary>
    public readonly struct OrientedRect
    {
        /// <summary>The centre (x, z), in metres.</summary>
        public readonly Vector2 Centre;

        /// <summary>The unit direction of the length axis (x, z).</summary>
        public readonly Vector2 Out;

        /// <summary>Half the extent along <see cref="Out"/>, in metres.</summary>
        public readonly float HalfLength;

        /// <summary>Half the extent across <see cref="Out"/>, in metres.</summary>
        public readonly float HalfWidth;

        /// <summary>A rectangle of the given centre, length direction and half extents.</summary>
        public OrientedRect(Vector2 centre, Vector2 direction, float halfLength, float halfWidth)
        {
            Centre = centre;
            Out = direction;
            HalfLength = halfLength;
            HalfWidth = halfWidth;
        }

        /// <summary>The rectangle from <paramref name="from"/> to <paramref name="to"/> metres along <paramref name="direction"/> from <paramref name="origin"/>, <paramref name="width"/> wide.</summary>
        public static OrientedRect Span(Vector2 origin, Vector2 direction, float from, float to, float width)
        {
            return new OrientedRect(origin + direction * ((from + to) * 0.5f), direction, (to - from) * 0.5f, width * 0.5f);
        }

        /// <summary>Whether <paramref name="point"/> is inside.</summary>
        public bool Contains(Vector2 point)
        {
            return DistanceOutside(point) <= 0f;
        }

        /// <summary>How far <paramref name="point"/> is from the rectangle, in metres; 0 inside.</summary>
        public float DistanceOutside(Vector2 point)
        {
            Vector2 d = point - Centre;
            float along = Mathf.Max(Mathf.Abs(Vector2.Dot(d, Out)) - HalfLength, 0f);
            float across = Mathf.Max(Mathf.Abs(d.x * -Out.y + d.y * Out.x) - HalfWidth, 0f);
            return Mathf.Sqrt(along * along + across * across);
        }

        /// <summary>Whether the rectangle and the axis-aligned <paramref name="rect"/> share any area.</summary>
        public bool Overlaps(Rect rect)
        {
            Vector2 d = rect.center - Centre;
            Vector2 half = rect.size * 0.5f;
            float ox = Mathf.Abs(Out.x);
            float oz = Mathf.Abs(Out.y);
            if (Mathf.Abs(d.x) > half.x + ox * HalfLength + oz * HalfWidth)
            {
                return false;
            }
            if (Mathf.Abs(d.y) > half.y + oz * HalfLength + ox * HalfWidth)
            {
                return false;
            }
            if (Mathf.Abs(Vector2.Dot(d, Out)) > HalfLength + half.x * ox + half.y * oz)
            {
                return false;
            }
            return Mathf.Abs(d.x * -Out.y + d.y * Out.x) <= HalfWidth + half.x * oz + half.y * ox;
        }
    }

    /// <summary>
    /// What a settled island holds ready for a village: where the ground meets the water on its
    /// lee side, which way the sea lies from there, and the rectangles that follow. The default
    /// is an island that is not settled.
    /// </summary>
    public readonly struct IslandSettlement
    {
        /// <summary>Whether the island is settled.</summary>
        public readonly bool Settled;

        /// <summary>Where the ground crosses the waterline on the lee side (x, z): the pier's root.</summary>
        public readonly Vector2 Root;

        /// <summary>The bearing out to sea from the root, in degrees clockwise from north.</summary>
        public readonly float BearingDeg;

        /// <summary>The unit direction out to sea (x, z).</summary>
        public readonly Vector2 Seaward;

        /// <summary>The low flat ground, inland of the root.</summary>
        public readonly OrientedRect Strip;

        /// <summary>The pier, from just inland of the root out to sea.</summary>
        public readonly OrientedRect Pier;

        /// <summary>The ground and water no other island may reach into: the strip, the pier and its approach.</summary>
        public readonly OrientedRect KeepClear;

        /// <summary>Whether a fort stands beyond one end of the strip.</summary>
        public readonly bool HasFort;

        /// <summary>The fort's origin (x, z): the waterline height of its model under the tip of its seaward front.</summary>
        public readonly Vector2 FortPoint;

        /// <summary>The way the fort faces, out from the island's centre, in degrees clockwise from north.</summary>
        public readonly float FortFacingDeg;

        /// <summary>The ground the fort stands on: from its front inland, its length along its facing.</summary>
        public readonly OrientedRect FortFootprint;

        /// <summary>A settlement at <paramref name="root"/>, its sea along <paramref name="bearingDeg"/>, with no fort.</summary>
        public IslandSettlement(Vector2 root, float bearingDeg, Vector2 seaward, OrientedRect strip, OrientedRect pier, OrientedRect keepClear)
            : this(root, bearingDeg, seaward, strip, pier, keepClear, false, default, 0f, default)
        {
        }

        private IslandSettlement(
            Vector2 root, float bearingDeg, Vector2 seaward, OrientedRect strip, OrientedRect pier, OrientedRect keepClear,
            bool hasFort, Vector2 fortPoint, float fortFacingDeg, OrientedRect fortFootprint)
        {
            Settled = true;
            Root = root;
            BearingDeg = bearingDeg;
            Seaward = seaward;
            Strip = strip;
            Pier = pier;
            KeepClear = keepClear;
            HasFort = hasFort;
            FortPoint = fortPoint;
            FortFacingDeg = fortFacingDeg;
            FortFootprint = fortFootprint;
        }

        /// <summary>The same settlement with a fort at <paramref name="point"/> facing <paramref name="facingDeg"/>, standing on <paramref name="footprint"/>.</summary>
        public IslandSettlement WithFort(Vector2 point, float facingDeg, OrientedRect footprint)
        {
            return new IslandSettlement(Root, BearingDeg, Seaward, Strip, Pier, KeepClear, true, point, facingDeg, footprint);
        }
    }

    /// <summary>One lobe of an island: where its centre is from the island's, and how large it is, in radii.</summary>
    public readonly struct IslandLobe
    {
        /// <summary>The lobe's centre from the island's, in radii (x, z).</summary>
        public readonly Vector2 Offset;

        /// <summary>The lobe's size, as a share of the radius; 0 for no lobe.</summary>
        public readonly float Size;

        /// <summary>A lobe at <paramref name="offset"/> of <paramref name="size"/>.</summary>
        public IslandLobe(Vector2 offset, float size)
        {
            Offset = offset;
            Size = size;
        }
    }

    /// <summary>
    /// One island: where it is, how large, long, turned and high, its lobes, the world area it
    /// can touch, its own seed for its coastline and, later, whatever is put on it, and for a
    /// settled island its settlement. Its cell is its stable id.
    /// </summary>
    public readonly struct IslandSite
    {
        /// <summary>The cell the island belongs to; it is the island's id.</summary>
        public readonly CellCoord Cell;

        /// <summary>The centre on the water plane (x, z), in metres.</summary>
        public readonly Vector2 Centre;

        /// <summary>The main lobe's radius at the waterline, before stretch and wobble, in metres.</summary>
        public readonly float Radius;

        /// <summary>The highest the land rises above the waterline, in metres.</summary>
        public readonly float Peak;

        /// <summary>How long the island is against its width (1 is round).</summary>
        public readonly float Stretch;

        /// <summary>The direction of its length, in radians from world X toward Z.</summary>
        public readonly float Angle;

        /// <summary>The second lobe; size 0 if none.</summary>
        public readonly IslandLobe LobeB;

        /// <summary>The third lobe; size 0 if none.</summary>
        public readonly IslandLobe LobeC;

        /// <summary>How far noise pushes the shape about, as a share of the radius.</summary>
        public readonly float Warp;

        /// <summary>How far the coastline wanders in and out, as a share of the radius.</summary>
        public readonly float CoastWobble;

        /// <summary>What the island holds for a village; not settled by default.</summary>
        public readonly IslandSettlement Settlement;

        /// <summary>The world area (x, z) outside which the island is open seabed.</summary>
        public readonly Rect Bounds;

        /// <summary>The island's own seed.</summary>
        public readonly int Seed;

        /// <summary>An island in <paramref name="cell"/>.</summary>
        public IslandSite(
            CellCoord cell, Vector2 centre, float radius, float peak, float stretch, float angle,
            IslandLobe lobeB, IslandLobe lobeC, float warp, float coastWobble, Rect bounds, int seed,
            IslandSettlement settlement = default)
        {
            Cell = cell;
            Centre = centre;
            Radius = radius;
            Peak = peak;
            Stretch = stretch;
            Angle = angle;
            LobeB = lobeB;
            LobeC = lobeC;
            Warp = warp;
            CoastWobble = coastWobble;
            Settlement = settlement;
            Bounds = bounds;
            Seed = seed;
        }

        /// <summary>The same island with <paramref name="settlement"/>.</summary>
        public IslandSite WithSettlement(IslandSettlement settlement)
        {
            return new IslandSite(Cell, Centre, Radius, Peak, Stretch, Angle, LobeB, LobeC, Warp, CoastWobble, Bounds, Seed, settlement);
        }
    }
}
