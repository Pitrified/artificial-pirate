namespace Game.Gameplay
{
    /// <summary>Saved ship position and heading.</summary>
    [System.Serializable]
    public struct ShipSaveData
    {
        /// <summary>World-space X position.</summary>
        public float x;

        /// <summary>World-space Y position.</summary>
        public float y;

        /// <summary>World-space Z position.</summary>
        public float z;

        /// <summary>Yaw angle in degrees.</summary>
        public float yawDeg;
    }

    /// <summary>A cell of the world, by its coordinates.</summary>
    [System.Serializable]
    public struct CellSaveData
    {
        /// <summary>Column, along world X.</summary>
        public int x;

        /// <summary>Row, along world Z.</summary>
        public int z;
    }

    /// <summary>The world: its seed and the cells the player has seen.</summary>
    [System.Serializable]
    public struct WorldSaveData
    {
        /// <summary>The world's seed; 0 when no world was saved.</summary>
        public int seed;

        /// <summary>The cells explored, in no order.</summary>
        public CellSaveData[] explored;
    }

    /// <summary>A hit on the hull, in the hull's local space.</summary>
    [System.Serializable]
    public struct HitSaveData
    {
        /// <summary>Where it landed, along the hull's X (starboard).</summary>
        public float x;

        /// <summary>Where it landed, along the hull's Y (up).</summary>
        public float y;

        /// <summary>Where it landed, along the hull's Z (the bow).</summary>
        public float z;

        /// <summary>The health it took, 0 to 1.</summary>
        public float amount;
    }

    /// <summary>The hull's damage: the health lost, on each side, the latest hits and the masts lost.</summary>
    [System.Serializable]
    public struct DamageSaveData
    {
        /// <summary>Health lost in all, 0 (whole) to 1 (ruined).</summary>
        public float lost;

        /// <summary>Health lost to hits on the starboard side.</summary>
        public float starboard;

        /// <summary>Health lost to hits on the port side.</summary>
        public float port;

        /// <summary>The latest hits, oldest first.</summary>
        public HitSaveData[] hits;

        /// <summary>The masts brought down, by the builder's number.</summary>
        public int[] brokenMasts;
    }

    /// <summary>
    /// The game's save payload, written by <c>Game.Systems.SaveSystem</c> inside its envelope.
    /// Must stay in sync with the JSON schema in docs/systems/save-system.md.
    /// </summary>
    [System.Serializable]
    public struct GameSaveData
    {
        /// <summary>
        /// Payload schema version, passed to the save system on every load and save.
        /// Increment on any breaking field change; a mismatch resets the save.
        /// 2: the payload moved inside the save system's envelope (1 had the ship at the top level).
        /// 3: the world's seed and explored cells.
        /// 4: the hull's damage.
        /// </summary>
        public const int CurrentVersion = 4;

        /// <summary>Ship state at the time of save.</summary>
        public ShipSaveData ship;

        /// <summary>The world at the time of save.</summary>
        public WorldSaveData world;

        /// <summary>The ship's hull at the time of save.</summary>
        public DamageSaveData damage;

        /// <summary>The time of day, 0 (the morning) up to 1; 0 in a save from before it was kept, so the version stays.</summary>
        public float timeOfDay;
    }
}
