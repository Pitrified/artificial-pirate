namespace Game.Editor
{
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Globalization;
    using System.IO;
    using Game.Gameplay.World;
    using UnityEditor;
    using UnityEngine;
    using Debug = UnityEngine.Debug;

    /// <summary>
    /// Writes the generated ground as files a simulator can read without Unity.
    /// Batch mode, under xvfb-run on Linux:
    /// <c>-executeMethod Game.Editor.TerrainExport.ExportFromCommandLine -terrainOut DIR [-terrainSeeds 1,2,3]</c>.
    /// Each seed gives two square patches, <c>origin</c> (centred on the start) and <c>away</c> (centred on a
    /// point drawn from the seed, in a region that is not open sea, with water under it and land somewhere in it).
    /// A patch is <c>&lt;seed&gt;_&lt;kind&gt;.heights</c> (float32 little-endian, <c>HeightAt</c>, row-major
    /// <c>[iz][ix]</c>, sample (ix, iz) at (centreX - Size / 2 + Spacing * ix, centreZ - Size / 2 + Spacing * iz)),
    /// <c>.piers</c> (one byte a sample, 1 where <c>PierAt</c>) and <c>.json</c> (the header, the forts in the patch
    /// and check points whose height and pier the simulator can compare with its own sampling).
    /// The settings are the project's <c>SO_WorldSettings</c> asset.
    /// </summary>
    public static class TerrainExport
    {
        private const string SettingsPath = "Assets/Settings/SO_WorldSettings.asset";
        private const string OriginKind = "origin";
        private const string AwayKind = "away";

        /// <summary>Side of a patch, in metres.</summary>
        public const float Size = 2000f;

        /// <summary>Distance between samples, in metres.</summary>
        public const float Spacing = 4f;

        /// <summary>Samples along a side of a patch.</summary>
        public const int Samples = 501;

        /// <summary>Points in a patch's JSON whose height and pier the simulator checks.</summary>
        public const int CheckCount = 512;

        private const float HalfSize = Size * 0.5f;
        private const float AwayReach = 4000f; // m: the away centre is drawn in a square of this half side
        private const float AwayMinDistance = 1500f; // m: from the origin
        private const float AwayMaxGround = -10f; // m: the ground under the away centre is below this
        private const float Waterline = 0f;
        private const int AwayMaxDraws = 1000;
        private const int ChecksSalt = 0x5EED;

        private static readonly int[] DefaultSeeds = { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16 };

        /// <summary>What an export wrote.</summary>
        public sealed class Result
        {
            /// <summary>Patches written, three files each.</summary>
            public int Patches;

            /// <summary>Seeds with no away patch that fits, not written at all.</summary>
            public readonly List<int> Skipped = new List<int>();
        }

        /// <summary>Entry point for -executeMethod; exits with 0 when every seed is written.</summary>
        public static void ExportFromCommandLine()
        {
            string output = CommandLine.Value("-terrainOut");
            if (string.IsNullOrEmpty(output))
            {
                Debug.LogError("TerrainExport: -terrainOut <folder> is required.");
                EditorApplication.Exit(2);
                return;
            }
            if (!TryReadSeeds(CommandLine.Value("-terrainSeeds"), out int[] seeds))
            {
                EditorApplication.Exit(2);
                return;
            }
            var settings = AssetDatabase.LoadAssetAtPath<SO_WorldSettings>(SettingsPath);
            if (settings == null)
            {
                Debug.LogError($"TerrainExport: no SO_WorldSettings at {SettingsPath}.");
                EditorApplication.Exit(1);
                return;
            }

            var timer = Stopwatch.StartNew();
            Result result = Export(seeds, settings, output);
            Debug.Log($"TerrainExport: {result.Patches} patches of {seeds.Length} seeds, {result.Skipped.Count} skipped -> {output} in {timer.Elapsed.TotalSeconds:F1} s");
            EditorApplication.Exit(result.Skipped.Count == 0 ? 0 : 1);
        }

        /// <summary>
        /// Writes the two patches of each of <paramref name="seeds"/> into <paramref name="folder"/>,
        /// creating it. A seed with no away patch that fits is logged as an error and writes nothing.
        /// </summary>
        public static Result Export(IReadOnlyList<int> seeds, SO_WorldSettings settings, string folder)
        {
            Directory.CreateDirectory(folder);
            var result = new Result();
            foreach (int seed in seeds)
            {
                var world = new WorldGenerator(seed, settings);
                if (!TryFindAway(world, seed, out Vector2 awayCentre, out float[] awayHeights))
                {
                    Debug.LogError($"TerrainExport: seed {seed}: no away patch fits in {AwayMaxDraws} draws, seed skipped.");
                    result.Skipped.Add(seed);
                    continue;
                }

                var checks = new System.Random(seed ^ ChecksSalt);
                WritePatch(world, seed, OriginKind, Vector2.zero, Heights(world, Vector2.zero), checks, folder);
                WritePatch(world, seed, AwayKind, awayCentre, awayHeights, checks, folder);
                result.Patches += 2;
            }
            return result;
        }

        private static bool TryReadSeeds(string text, out int[] seeds)
        {
            if (text == null)
            {
                seeds = DefaultSeeds;
                return true;
            }
            string[] parts = text.Split(',');
            seeds = new int[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                if (!int.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out seeds[i]))
                {
                    Debug.LogError($"TerrainExport: '{parts[i]}' in -terrainSeeds is not an integer.");
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Draws away centres from <c>System.Random(seed)</c> until one is in a region that is not open
        /// sea, further than <see cref="AwayMinDistance"/> from the origin, over ground below
        /// <see cref="AwayMaxGround"/>, with land somewhere in its patch.
        /// </summary>
        private static bool TryFindAway(WorldGenerator world, int seed, out Vector2 centre, out float[] heights)
        {
            var random = new System.Random(seed);
            for (int draw = 0; draw < AwayMaxDraws; draw++)
            {
                float x = (float)(random.NextDouble() * 2.0 - 1.0) * AwayReach;
                float z = (float)(random.NextDouble() * 2.0 - 1.0) * AwayReach;
                centre = new Vector2(x, z);
                if (world.KindOf(world.RegionAt(world.CellAt(x, z))) == RegionKind.OpenSea
                    || centre.magnitude <= AwayMinDistance
                    || world.HeightAt(x, z) >= AwayMaxGround)
                {
                    continue;
                }
                heights = Heights(world, centre);
                if (System.Array.Exists(heights, h => h > Waterline))
                {
                    return true;
                }
            }
            centre = Vector2.zero;
            heights = null;
            return false;
        }

        private static float[] Heights(WorldGenerator world, Vector2 centre)
        {
            var heights = new float[Samples * Samples];
            for (int iz = 0; iz < Samples; iz++)
            {
                for (int ix = 0; ix < Samples; ix++)
                {
                    heights[iz * Samples + ix] = world.HeightAt(centre.x - HalfSize + Spacing * ix, centre.y - HalfSize + Spacing * iz);
                }
            }
            return heights;
        }

        private static void WritePatch(WorldGenerator world, int seed, string kind, Vector2 centre, float[] heights, System.Random checks, string folder)
        {
            string stem = Path.Combine(folder, $"{seed}_{kind}");
            using (var writer = new BinaryWriter(File.Create(stem + ".heights")))
            {
                foreach (float height in heights)
                {
                    writer.Write(height);
                }
            }

            var piers = new byte[Samples * Samples];
            for (int iz = 0; iz < Samples; iz++)
            {
                for (int ix = 0; ix < Samples; ix++)
                {
                    bool pier = world.PierAt(centre.x - HalfSize + Spacing * ix, centre.y - HalfSize + Spacing * iz);
                    piers[iz * Samples + ix] = pier ? (byte)1 : (byte)0;
                }
            }
            File.WriteAllBytes(stem + ".piers", piers);

            var header = new PatchHeader
            {
                seed = seed,
                kind = kind,
                centreX = centre.x,
                centreZ = centre.y,
                size = Size,
                spacing = Spacing,
                samples = Samples,
                seabed = world.Settings.Seabed,
                forts = FortsIn(world, centre),
                checks = new CheckPoint[CheckCount],
            };
            for (int i = 0; i < CheckCount; i++)
            {
                float x = centre.x - HalfSize + (float)(checks.NextDouble() * Size);
                float z = centre.y - HalfSize + (float)(checks.NextDouble() * Size);
                header.checks[i] = new CheckPoint { x = x, z = z, height = world.HeightAt(x, z), pier = world.PierAt(x, z) ? 1 : 0 };
            }
            File.WriteAllText(stem + ".json", JsonUtility.ToJson(header, true));
            Debug.Log($"TerrainExport: seed {seed} {kind}: centre ({centre.x:F0}, {centre.y:F0}), {header.forts.Length} forts");
        }

        /// <summary>The forts whose point is inside the patch, from the settled islands of every region it touches.</summary>
        private static Fort[] FortsIn(WorldGenerator world, Vector2 centre)
        {
            RegionCoord low = world.RegionAt(world.CellAt(centre.x - HalfSize, centre.y - HalfSize));
            RegionCoord high = world.RegionAt(world.CellAt(centre.x + HalfSize, centre.y + HalfSize));
            var forts = new List<Fort>();
            for (int rx = low.X; rx <= high.X; rx++)
            {
                for (int rz = low.Z; rz <= high.Z; rz++)
                {
                    var region = new RegionCoord(rx, rz);
                    for (int i = 0; i < world.SettledCount(region); i++)
                    {
                        IslandSettlement settlement = world.Settled(region, i).Settlement;
                        if (settlement.HasFort
                            && Mathf.Abs(settlement.FortPoint.x - centre.x) <= HalfSize
                            && Mathf.Abs(settlement.FortPoint.y - centre.y) <= HalfSize)
                        {
                            forts.Add(new Fort { x = settlement.FortPoint.x, z = settlement.FortPoint.y, facingDeg = settlement.FortFacingDeg });
                        }
                    }
                }
            }
            return forts.ToArray();
        }

        /// <summary>The JSON beside a patch's binaries.</summary>
        [System.Serializable]
        public sealed class PatchHeader
        {
            /// <summary>The world's seed.</summary>
            public int seed;

            /// <summary><c>origin</c> or <c>away</c>.</summary>
            public string kind;

            /// <summary>World X of the patch's centre, in metres.</summary>
            public float centreX;

            /// <summary>World Z of the patch's centre, in metres.</summary>
            public float centreZ;

            /// <summary>Side of the patch, in metres.</summary>
            public float size;

            /// <summary>Distance between samples, in metres.</summary>
            public float spacing;

            /// <summary>Samples along a side.</summary>
            public int samples;

            /// <summary>The open seabed's height, in metres: the ground outside every island.</summary>
            public float seabed;

            /// <summary>The forts whose point is in the patch.</summary>
            public Fort[] forts;

            /// <summary>Points drawn uniformly in the patch, off the grid, with the game's height and pier there.</summary>
            public CheckPoint[] checks;
        }

        /// <summary>A fort: where it stands and the way it faces.</summary>
        [System.Serializable]
        public sealed class Fort
        {
            /// <summary>World X of the fort's origin, in metres.</summary>
            public float x;

            /// <summary>World Z of the fort's origin, in metres.</summary>
            public float z;

            /// <summary>The way it faces, in degrees clockwise from north.</summary>
            public float facingDeg;
        }

        /// <summary>A point with the height and pier the game gives there.</summary>
        [System.Serializable]
        public sealed class CheckPoint
        {
            /// <summary>World X, in metres.</summary>
            public float x;

            /// <summary>World Z, in metres.</summary>
            public float z;

            /// <summary><c>HeightAt</c>, in metres.</summary>
            public float height;

            /// <summary>1 where <c>PierAt</c>, else 0.</summary>
            public int pier;
        }
    }
}
