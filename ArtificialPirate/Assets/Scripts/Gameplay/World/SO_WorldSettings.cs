namespace Game.Gameplay.World
{
    using UnityEngine;

    /// <summary>
    /// How the world is generated: the cells and the regions of them, how often and how large
    /// islands come, their shape, the settled island and its fort, and the start island every world has at the origin. See docs/systems/world.md.
    /// </summary>
    [CreateAssetMenu(menuName = "artificial-pirate/World Settings", fileName = "SO_WorldSettings")]
    public sealed class SO_WorldSettings : ScriptableObject
    {
        [Header("Cells")]
        [Tooltip("Side of a cell (m). A cell holds at most one island, centred anywhere in it; it may spill into the next cells.")]
        [SerializeField] private float _cellSize = 400f;

        [Header("Regions")]
        [Tooltip("Side of a region, in cells. A region is open sea, an archipelago or a settled archipelago, drawn from the seed.")]
        [SerializeField] private int _regionCells = 3;

        [Tooltip("The share of regions that are open sea, 0 to 1.")]
        [Range(0f, 1f)]
        [SerializeField] private float _openSeaShare = 0.3f;

        [Tooltip("The share of regions that are settled archipelagos, 0 to 1; the rest are archipelagos.")]
        [Range(0f, 1f)]
        [SerializeField] private float _settledShare = 0.5f;

        [Tooltip("The share of an open sea region's cells with an island, 0 to 1.")]
        [Range(0f, 1f)]
        [SerializeField] private float _openSeaChance = 0f;

        [Tooltip("The share of an archipelago's cells with an island, 0 to 1; a settled region's other cells use it too.")]
        [Range(0f, 1f)]
        [SerializeField] private float _archipelagoChance = 1f;

        [Tooltip("The most settled islands a settled region holds; one that fits fewer holds those.")]
        [Min(1)]
        [SerializeField] private int _settledPerRegion = 2;

        [Header("Islands")]
        [Tooltip("Island radius at the waterline (m), smallest and largest, before stretch and lobes; shrunk if it would reach past the next cell.")]
        [SerializeField] private Vector2 _radius = new Vector2(30f, 110f);

        [Tooltip("Island peak above the waterline (m), lowest and highest.")]
        [SerializeField] private Vector2 _peak = new Vector2(4f, 40f);

        [Tooltip("How long an island is against its width, at most (1 is round).")]
        [SerializeField] private float _stretch = 2f;

        [Tooltip("Extra lobes an island may have, at most.")]
        [SerializeField] private int _lobes = 2;

        [Tooltip("How far a lobe's centre lies from the island's, at most, in radii.")]
        [SerializeField] private float _lobeSpread = 1.3f;

        [Tooltip("A lobe's size, smallest and largest, as a share of the radius.")]
        [SerializeField] private Vector2 _lobeSize = new Vector2(0.35f, 0.75f);

        [Tooltip("How far the coastline wanders in and out, as a share of the radius.")]
        [SerializeField] private float _coastWobble = 0.3f;

        [Tooltip("How far the shape is pushed about by noise before it is measured, as a share of the radius: bays, spits and bends.")]
        [SerializeField] private float _warp = 0.6f;

        [Tooltip("How much hills and hollows vary the land, 0 a smooth cone to 1 strongly varied.")]
        [Range(0f, 1f)]
        [SerializeField] private float _hills = 0.5f;

        [Tooltip("Power on the land's height: over 1 gives flat shores and a sharper peak.")]
        [SerializeField] private float _redistribution = 1.6f;

        [Tooltip("Width of the slope from the waterline down to the seabed (m).")]
        [SerializeField] private float _shelfWidth = 25f;

        [Tooltip("The open sea's floor (m, negative).")]
        [SerializeField] private float _seabed = -20f;

        [Header("Settled island")]
        [Tooltip("Radius of a settled region's island at the waterline (m), smallest and largest.")]
        [SerializeField] private Vector2 _settledRadius = new Vector2(120f, 180f);

        [Tooltip("Peak of a settled island above the waterline (m), lowest and highest.")]
        [SerializeField] private Vector2 _settledPeak = new Vector2(10f, 25f);

        [Tooltip("How far noise pushes a settled island's shape about, as a share of the radius.")]
        [SerializeField] private float _settledWarp = 0.15f;

        [Tooltip("How far a settled island's coastline wanders, as a share of the radius.")]
        [SerializeField] private float _settledCoastWobble = 0.08f;

        [Tooltip("The low flat strip on the lee side (m): along the shore, then inland.")]
        [SerializeField] private Vector2 _stripSize = new Vector2(100f, 60f);

        [Tooltip("The strip's height above the waterline (m).")]
        [SerializeField] private float _stripHeight = 2f;

        [Tooltip("How far inland from the waterline the strip is blended in (m), so the beach still rises from the water.")]
        [SerializeField] private float _stripBeach = 10f;

        [Tooltip("How far outside the strip's other edges the land is blended back to its own height (m).")]
        [SerializeField] private float _stripMargin = 15f;

        [Tooltip("How far the pier reaches out from the waterline (m).")]
        [SerializeField] private float _pierLength = 50f;

        [Tooltip("The pier's width (m).")]
        [SerializeField] private float _pierWidth = 8f;

        [Tooltip("How far the pier starts inland of the waterline (m).")]
        [SerializeField] private float _pierInland = 5f;

        [Tooltip("Water kept clear of other islands beyond the pier's end (m).")]
        [SerializeField] private float _pierApproach = 80f;

        [Tooltip("Water kept clear of other islands to each side of the pier (m).")]
        [SerializeField] private float _pierSide = 40f;

        [Tooltip("Radius of the settled island near the start, in every world (m).")]
        [SerializeField] private float _fixedSettledRadius = 150f;

        [Header("Fort")]
        [Tooltip("The share of settled islands with a fort, 0 to 1; the one near the start always has one.")]
        [Range(0f, 1f)]
        [SerializeField] private float _fortShare = 0.5f;

        [Tooltip("How far along the shore from the pier's root the fort stands, beyond the strip's end (m).")]
        [SerializeField] private float _fortAlong = 85f;

        [Tooltip("How far out at sea, from the pier's root, the march inland to the fort's place starts (m).")]
        [SerializeField] private float _fortOffshore = 60f;

        [Tooltip("The ground's height where the fort's front stands (m): the march inland stops where the ground first reaches it; 0 is the waterline.")]
        [SerializeField] private float _fortGround = 0f;

        [Tooltip("The fort model's footprint (m): across its front, then from its front inland.")]
        [SerializeField] private Vector2 _fortSize = new Vector2(31.2f, 28f);

        [Header("Start island")]
        [Tooltip("The island at the origin in every world: its radius and peak (m).")]
        [SerializeField] private float _startRadius = 24f;
        [SerializeField] private float _startPeak = 8f;

        [Tooltip("Open water kept around the origin (m): no other island reaches inside it.")]
        [SerializeField] private float _startClearing = 160f;

        /// <summary>Side of a cell, in metres.</summary>
        public float CellSize => _cellSize;

        /// <summary>Side of a region, in cells.</summary>
        public int RegionCells => _regionCells;

        /// <summary>The share of regions that are open sea.</summary>
        public float OpenSeaShare => _openSeaShare;

        /// <summary>The share of regions that are settled archipelagos.</summary>
        public float SettledShare => _settledShare;

        /// <summary>The share of an open sea region's cells with an island.</summary>
        public float OpenSeaChance => _openSeaChance;

        /// <summary>The share of an archipelago's cells with an island.</summary>
        public float ArchipelagoChance => _archipelagoChance;

        /// <summary>The most settled islands a settled region holds.</summary>
        public int SettledPerRegion => _settledPerRegion;

        /// <summary>Smallest (x) and largest (y) island radius, in metres.</summary>
        public Vector2 Radius => _radius;

        /// <summary>Lowest (x) and highest (y) island peak, in metres.</summary>
        public Vector2 Peak => _peak;

        /// <summary>The most an island is stretched (1 is round).</summary>
        public float Stretch => _stretch;

        /// <summary>The most extra lobes an island has.</summary>
        public int Lobes => _lobes;

        /// <summary>How far a lobe's centre lies from the island's, at most, in radii.</summary>
        public float LobeSpread => _lobeSpread;

        /// <summary>Smallest (x) and largest (y) lobe, as a share of the radius.</summary>
        public Vector2 LobeSize => _lobeSize;

        /// <summary>How far the coastline wanders, as a share of the radius.</summary>
        public float CoastWobble => _coastWobble;

        /// <summary>How far noise pushes the shape about, as a share of the radius.</summary>
        public float Warp => _warp;

        /// <summary>How much the land's height varies from a smooth cone, 0 to 1.</summary>
        public float Hills => _hills;

        /// <summary>Power on the land's height.</summary>
        public float Redistribution => _redistribution;

        /// <summary>Width of the slope from the waterline to the seabed, in metres.</summary>
        public float ShelfWidth => _shelfWidth;

        /// <summary>The open sea's floor, in metres (negative).</summary>
        public float Seabed => _seabed;

        /// <summary>Smallest (x) and largest (y) radius of a settled island, in metres.</summary>
        public Vector2 SettledRadius => _settledRadius;

        /// <summary>Lowest (x) and highest (y) peak of a settled island, in metres.</summary>
        public Vector2 SettledPeak => _settledPeak;

        /// <summary>How far noise pushes a settled island's shape about, as a share of the radius.</summary>
        public float SettledWarp => _settledWarp;

        /// <summary>How far a settled island's coastline wanders, as a share of the radius.</summary>
        public float SettledCoastWobble => _settledCoastWobble;

        /// <summary>The strip's size, in metres: along the shore (x), inland (y).</summary>
        public Vector2 StripSize => _stripSize;

        /// <summary>The strip's height above the waterline, in metres.</summary>
        public float StripHeight => _stripHeight;

        /// <summary>How far inland the strip is blended in from the waterline, in metres.</summary>
        public float StripBeach => _stripBeach;

        /// <summary>How far outside the strip's other edges the land is blended back, in metres.</summary>
        public float StripMargin => _stripMargin;

        /// <summary>How far the pier reaches out from the waterline, in metres.</summary>
        public float PierLength => _pierLength;

        /// <summary>The pier's width, in metres.</summary>
        public float PierWidth => _pierWidth;

        /// <summary>How far the pier starts inland of the waterline, in metres.</summary>
        public float PierInland => _pierInland;

        /// <summary>Water kept clear beyond the pier's end, in metres.</summary>
        public float PierApproach => _pierApproach;

        /// <summary>Water kept clear to each side of the pier, in metres.</summary>
        public float PierSide => _pierSide;

        /// <summary>Radius of the settled island near the start, in metres.</summary>
        public float FixedSettledRadius => _fixedSettledRadius;

        /// <summary>The share of settled islands with a fort.</summary>
        public float FortShare => _fortShare;

        /// <summary>How far along the shore from the pier's root the fort stands, in metres.</summary>
        public float FortAlong => _fortAlong;

        /// <summary>How far out at sea the march inland to the fort's place starts, in metres.</summary>
        public float FortOffshore => _fortOffshore;

        /// <summary>The ground's height where the fort's front stands, in metres.</summary>
        public float FortGround => _fortGround;

        /// <summary>The fort's footprint, in metres: across its front (x), from its front inland (y).</summary>
        public Vector2 FortSize => _fortSize;

        /// <summary>The start island's radius, in metres.</summary>
        public float StartRadius => _startRadius;

        /// <summary>The start island's peak, in metres.</summary>
        public float StartPeak => _startPeak;

        /// <summary>Open water kept around the origin, in metres.</summary>
        public float StartClearing => _startClearing;
    }
}
