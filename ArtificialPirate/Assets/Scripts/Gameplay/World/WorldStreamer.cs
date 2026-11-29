namespace Game.Gameplay.World
{
    using System.Collections.Generic;
    using UnityEngine;
    using Game.Systems;

    /// <summary>
    /// Keeps the islands around a target (the player's ship) built: the cells within
    /// <see cref="_loadRadius"/> of the target's cell are loaded, and a cell left behind is
    /// unloaded. Islands are built one a frame, nearest first, into pooled objects with a mesh
    /// collider; a settled island also gets its village and pier, and its fort if it has one, pooled the same way. The cells within <see cref="_seeRadius"/> of the target's are marked explored.
    /// See docs/systems/world.md.
    /// </summary>
    public sealed class WorldStreamer : MonoBehaviour
    {
        [SerializeField] private SO_WorldSettings _settings;

        [Tooltip("What the world is built around: the player's ship.")]
        [SerializeField] private Transform _target;

        [Tooltip("The island material: sand and grass blended by height.")]
        [SerializeField] private Material _island;

        [Tooltip("The village model: layouts Village0, Village1, ... and a Pier, all with their origin at the pier's root and +Z toward the sea.")]
        [SerializeField] private GameObject _village;

        [Tooltip("The fort (PF_Fort), its origin at the waterline under the tip of its front and +Z toward the sea, built on a settled island that has one.")]
        [SerializeField] private Fort _fort;

        [Tooltip("The scene's balls, handed to each fort built: a prefab cannot hold them.")]
        [SerializeField] private Cannonballs _balls;

        [Tooltip("The scene's effects, handed to each fort built: a prefab cannot hold them.")]
        [SerializeField] private CombatEffects _effects;

        [Tooltip("Cells loaded each way from the target's cell: 2 is a 5 x 5 square.")]
        [SerializeField] private int _loadRadius = 2;

        [Tooltip("Cells marked explored each way from the target's cell: 1 is a 3 x 3 square.")]
        [SerializeField] private int _seeRadius = 1;

        [Tooltip("The world built when nothing hands it a seed (the scene played on its own).")]
        [SerializeField] private int _seed = 1;

        private const string LayoutPrefix = "Village"; // the model's layouts: Village0, Village1, ...
        private const string PierName = "Pier";
        private const int LayoutStream = 1; // the island's seed hashed with these picks its layout and its mirroring
        private const int MirrorStream = 2;
        private const float MirrorShare = 0.5f;

        private readonly Dictionary<CellCoord, IslandTile> _loaded = new Dictionary<CellCoord, IslandTile>();
        private readonly Stack<IslandTile> _pool = new Stack<IslandTile>();
        private readonly Stack<Settlement> _settlementPool = new Stack<Settlement>();
        private readonly Stack<Fort> _fortPool = new Stack<Fort>();
        private readonly List<CellCoord> _queue = new List<CellCoord>();
        private readonly List<CellCoord> _leaving = new List<CellCoord>();
        private readonly IslandMeshBuilder _builder = new IslandMeshBuilder();
        private readonly ExploredCells _explored = new ExploredCells();
        private WorldGenerator _world;
        private CellCoord _centre;
        private bool _centred;

        /// <summary>The world being built, from <see cref="Begin"/>.</summary>
        public WorldGenerator World => _world;

        /// <summary>The cells the player has seen in this world.</summary>
        public ExploredCells Explored => _explored;

        /// <summary>The cells with an island built, for tests.</summary>
        internal int LoadedCount => _loaded.Count;

        /// <summary>Whether the island in <paramref name="cell"/> is built, for tests.</summary>
        internal bool IsLoaded(CellCoord cell) => _loaded.ContainsKey(cell);

        /// <summary>The village built with the island in <paramref name="cell"/>, or null, for tests.</summary>
        internal Transform SettlementOf(CellCoord cell)
        {
            return _loaded.TryGetValue(cell, out IslandTile tile) && tile.Settlement != null ? tile.Settlement.Root.transform : null;
        }

        /// <summary>Villages built and villages kept for reuse, for tests.</summary>
        internal int PooledSettlements => _settlementPool.Count;

        /// <summary>The fort built with the island in <paramref name="cell"/>, or null, for tests.</summary>
        internal Fort FortOf(CellCoord cell)
        {
            return _loaded.TryGetValue(cell, out IslandTile tile) ? tile.Fort : null;
        }

        /// <summary>Forts kept for reuse, for tests.</summary>
        internal int PooledForts => _fortPool.Count;

        /// <summary>Islands waiting to be built, for tests.</summary>
        internal int QueuedCount => _queue.Count;

        /// <summary>Streams the world around <paramref name="target"/>: the player's ship.</summary>
        public void Follow(Transform target) => _target = target;

        /// <summary>Wires the settings, the target, the material, the village model and the fort (streamers built in code: tests).</summary>
        internal void Configure(SO_WorldSettings settings, Transform target, Material island, int loadRadius, GameObject village = null, Fort fort = null)
        {
            _village = village;
            _fort = fort;
            _settings = settings;
            _target = target;
            _island = island;
            _loadRadius = loadRadius;
        }

        private void Awake()
        {
            Begin(_seed);
        }

        private void Update()
        {
            Tick();
        }

        /// <summary>Starts the world of <paramref name="seed"/>, dropping the islands built and the cells explored before.</summary>
        public void Begin(int seed)
        {
            foreach (IslandTile tile in _loaded.Values)
            {
                Release(tile);
            }
            _loaded.Clear();
            _queue.Clear();
            _explored.Clear();
            _centred = false;
            _world = _settings == null ? null : new WorldGenerator(seed, _settings);
        }

        /// <summary>
        /// One frame: re-centres on the target's cell when it changes, then builds at most one
        /// island. Exposed internally for tests.
        /// </summary>
        internal void Tick()
        {
            if (_world == null || _target == null)
            {
                return;
            }

            Vector3 at = _target.position;
            CellCoord cell = _world.CellAt(at.x, at.z);
            if (!_centred || !cell.Equals(_centre))
            {
                Recentre(cell);
            }
            BuildNext();
        }

        private bool InRange(CellCoord cell)
        {
            return Mathf.Abs(cell.X - _centre.X) <= _loadRadius && Mathf.Abs(cell.Z - _centre.Z) <= _loadRadius;
        }

        private void Recentre(CellCoord cell)
        {
            _centre = cell;
            _centred = true;
            _explored.Reveal(cell, _seeRadius);

            _leaving.Clear();
            foreach (CellCoord loaded in _loaded.Keys)
            {
                if (!InRange(loaded))
                {
                    _leaving.Add(loaded);
                }
            }
            foreach (CellCoord leaving in _leaving)
            {
                Release(_loaded[leaving]);
                _loaded.Remove(leaving);
            }

            // Ring by ring outward, so the nearest islands are built first.
            _queue.Clear();
            for (int ring = 0; ring <= _loadRadius; ring++)
            {
                for (int dx = -ring; dx <= ring; dx++)
                {
                    for (int dz = -ring; dz <= ring; dz++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != ring)
                        {
                            continue;
                        }
                        var candidate = new CellCoord(cell.X + dx, cell.Z + dz);
                        if (!_loaded.ContainsKey(candidate) && _world.TryGetIsland(candidate, out _))
                        {
                            _queue.Add(candidate);
                        }
                    }
                }
            }
        }

        private void BuildNext()
        {
            if (_queue.Count == 0)
            {
                return;
            }
            CellCoord cell = _queue[0];
            _queue.RemoveAt(0);
            if (!_world.TryGetIsland(cell, out IslandSite site))
            {
                return;
            }

            IslandTile tile = _pool.Count > 0 ? _pool.Pop() : CreateTile();
            _builder.Build(_world, site, tile.Mesh);
            tile.Collider.sharedMesh = null; // re-assigning the same mesh is what makes the collider re-bake
            tile.Collider.sharedMesh = tile.Mesh;
            tile.Object.transform.position = new Vector3(site.Centre.x, 0f, site.Centre.y);
            tile.Object.name = $"Island {cell}";
            tile.Object.SetActive(true);
            tile.Settlement = site.Settlement.Settled && _village != null ? BuildSettlement(site) : null;
            tile.Fort = site.Settlement.HasFort && _fort != null ? BuildFort(site) : null;
            _loaded.Add(cell, tile);
        }

        private Settlement BuildSettlement(in IslandSite site)
        {
            Settlement settlement = _settlementPool.Count > 0 ? _settlementPool.Pop() : CreateSettlement();
            if (settlement == null)
            {
                return null;
            }

            int layout = (int)(WorldHash.Hash(site.Seed, LayoutStream, 0) % (uint)settlement.Layouts.Length);
            bool mirrored = WorldHash.Unit(WorldHash.Hash(site.Seed, MirrorStream, 0)) < MirrorShare;
            for (int i = 0; i < settlement.Layouts.Length; i++)
            {
                settlement.Layouts[i].gameObject.SetActive(i == layout);
            }
            settlement.Layouts[layout].localScale = new Vector3(mirrored ? -1f : 1f, 1f, 1f);

            Transform root = settlement.Root.transform;
            root.SetPositionAndRotation(
                new Vector3(site.Settlement.Root.x, 0f, site.Settlement.Root.y),
                Quaternion.Euler(0f, site.Settlement.BearingDeg, 0f));
            root.gameObject.name = $"Village {site.Cell}";
            root.gameObject.SetActive(true);
            return settlement;
        }

        /// <summary>A fort from the pool at the settlement's fort point at y 0, turned by its facing, whole.</summary>
        private Fort BuildFort(in IslandSite site)
        {
            Fort fort;
            if (_fortPool.Count > 0)
            {
                fort = _fortPool.Pop();
            }
            else
            {
                fort = Instantiate(_fort, transform);
                fort.Use(_balls, _effects);
            }
            IslandSettlement settlement = site.Settlement;
            fort.transform.SetPositionAndRotation(
                new Vector3(settlement.FortPoint.x, 0f, settlement.FortPoint.y),
                Quaternion.Euler(0f, settlement.FortFacingDeg, 0f));
            fort.gameObject.name = $"Fort {site.Cell}";
            fort.gameObject.SetActive(true);
            fort.Restore();
            return fort;
        }

        private Settlement CreateSettlement()
        {
            GameObject root = Instantiate(_village, transform);
            var layouts = new List<Transform>();
            Transform next;
            while ((next = root.transform.Find(LayoutPrefix + layouts.Count)) != null)
            {
                layouts.Add(next);
            }
            Transform pier = root.transform.Find(PierName);
            if (layouts.Count == 0 || pier == null)
            {
                Log.Error(LogCat.Gameplay, "WorldStreamer: the village model needs {0}0.. and {1}", LayoutPrefix, PierName);
                Destroy(root);
                return null;
            }
            pier.gameObject.SetActive(true);
            return new Settlement(root, layouts.ToArray());
        }

        private IslandTile CreateTile()
        {
            var go = new GameObject("Island");
            go.transform.SetParent(transform, false);
            var mesh = new Mesh { name = "Island" };
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = _island;
            MeshCollider collider = go.AddComponent<MeshCollider>();
            return new IslandTile(go, mesh, collider);
        }

        private void Release(IslandTile tile)
        {
            tile.Object.SetActive(false);
            if (tile.Settlement != null)
            {
                tile.Settlement.Root.SetActive(false);
                _settlementPool.Push(tile.Settlement);
                tile.Settlement = null;
            }
            if (tile.Fort != null)
            {
                tile.Fort.gameObject.SetActive(false);
                _fortPool.Push(tile.Fort);
                tile.Fort = null;
            }
            _pool.Push(tile);
        }

        private void OnDestroy()
        {
            foreach (IslandTile tile in _loaded.Values)
            {
                Destroy(tile.Mesh);
            }
            foreach (IslandTile tile in _pool)
            {
                Destroy(tile.Mesh);
            }
        }

        private sealed class Settlement
        {
            public readonly GameObject Root;
            public readonly Transform[] Layouts;

            public Settlement(GameObject root, Transform[] layouts)
            {
                Root = root;
                Layouts = layouts;
            }
        }

        private sealed class IslandTile
        {
            public readonly GameObject Object;
            public readonly Mesh Mesh;
            public readonly MeshCollider Collider;
            public Settlement Settlement;
            public Fort Fort;

            public IslandTile(GameObject go, Mesh mesh, MeshCollider collider)
            {
                Object = go;
                Mesh = mesh;
                Collider = collider;
            }
        }
    }
}
