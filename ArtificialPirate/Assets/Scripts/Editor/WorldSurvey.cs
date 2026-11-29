namespace Game.Editor
{
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Globalization;
    using System.IO;
    using System.Text;
    using Game.Gameplay.World;
    using UnityEditor;
    using UnityEngine;
    using Debug = UnityEngine.Debug;

    /// <summary>
    /// Draws and measures the generated world without a scene (docs/systems/world.md).
    /// Batch mode, under xvfb-run on Linux:
    /// <c>-executeMethod Game.Editor.WorldSurvey.RenderFromCommandLine -surveySeed 1 -surveyOut map.png
    /// [-surveySize 8000] [-surveyPixel 8]</c> writes a PNG of the ground, north (+Z) up and east (+X) right:
    /// water shaded by depth, land by height, the settled islands' strips (orange), piers (red) and forts (grey),
    /// each region's border tinted by kind (open sea cyan, archipelago yellow, settled magenta),
    /// and the start clearing outlined in white.
    /// <c>-executeMethod Game.Editor.WorldSurvey.MeasureFromCommandLine -surveySeeds 1,2,3,4,5 -surveyOut report.json
    /// [-surveySize 10000] [-surveyPixel 10] [-surveyLoadRadius 2]</c> writes the numbers per seed and in total: the distance
    /// from water to the nearest land by region kind, the sailing distance between settled islands along
    /// straight tracks, the regions' kinds, and the islands and triangles in each streamer square.
    /// The settings are the project's <c>SO_WorldSettings</c> asset; <c>-surveySet _field=value,_field=x:y</c>
    /// changes fields of a copy of it, to try values without touching the asset.
    /// </summary>
    public static class WorldSurvey
    {
        private const string SettingsPath = "Assets/Settings/SO_WorldSettings.asset";
        private const float DefaultRenderSize = 8000f;
        private const float DefaultRenderPixel = 8f;
        private const float DefaultMeasureSize = 10000f;
        private const float DefaultMeasurePixel = 10f;

        // The land is what rises above the waterline.
        private const float Waterline = 0f;

        // Water further from the area's edge than this has the same nearest land with or without the margin.
        private const float EdgeMargin = 1000f;

        private const int TrackCount = 200;
        private const float TrackLength = 20000f;
        private const float VillageReach = 500f; // a settled island counts when its centre is this close to the track
        private const int TrackSeed = 20241128;
        private const float Median = 0.5f;
        private const float NinetiethPercentile = 0.9f;

        // The streamer's square: the cells within this many of the ship's cell are loaded (-surveyLoadRadius).
        private const int DefaultLoadRadius = 2;
        private const int DrawsPerIsland = 1;

        private const float LandSandTop = 2f; // m: the ramp from sand to grass
        private const float BorderTint = 0.75f;
        private const float ClearingRing = 1.5f; // pixels

        private static readonly Color32 ShallowWater = new Color32(115, 204, 217, 255);
        private static readonly Color32 DeepWater = new Color32(10, 41, 97, 255);
        private static readonly Color32 Sand = new Color32(219, 204, 140, 255);
        private static readonly Color32 Grass = new Color32(77, 153, 64, 255);
        private static readonly Color32 Rock = new Color32(140, 128, 115, 255);
        private static readonly Color32 StripMark = new Color32(255, 140, 0, 255);
        private static readonly Color32 PierMark = new Color32(230, 20, 20, 255);
        private static readonly Color32 FortMark = new Color32(90, 90, 90, 255);
        private static readonly Color32 ClearingMark = new Color32(255, 255, 255, 255);
        private static readonly Color32 OpenSeaTint = new Color32(0, 255, 255, 255);
        private static readonly Color32 ArchipelagoTint = new Color32(255, 230, 0, 255);
        private static readonly Color32 SettledTint = new Color32(255, 0, 255, 255);

        private static readonly RegionKind[] Kinds = { RegionKind.OpenSea, RegionKind.Archipelago, RegionKind.Settled };

        /// <summary>Entry point for -executeMethod; exits with 0 when the PNG is written.</summary>
        public static void RenderFromCommandLine()
        {
            string output = CommandLine.Value("-surveyOut");
            if (string.IsNullOrEmpty(output) || !TryReadInt("-surveySeed", out int seed))
            {
                Debug.LogError("WorldSurvey: -surveySeed <n> and -surveyOut <file.png> are required.");
                EditorApplication.Exit(2);
                return;
            }
            if (!TryReadFloat("-surveySize", DefaultRenderSize, out float size) || !TryReadFloat("-surveyPixel", DefaultRenderPixel, out float pixel))
            {
                EditorApplication.Exit(2);
                return;
            }
            SO_WorldSettings settings = LoadSettings();
            if (settings == null)
            {
                EditorApplication.Exit(1);
                return;
            }

            var timer = Stopwatch.StartNew();
            Render(new WorldGenerator(seed, settings), size, pixel, output);
            Debug.Log($"WorldSurvey: seed {seed}, {size} m at {pixel} m a pixel -> {output} in {timer.Elapsed.TotalSeconds:F1} s");
            EditorApplication.Exit(0);
        }

        /// <summary>Entry point for -executeMethod; exits with 0 when the JSON is written.</summary>
        public static void MeasureFromCommandLine()
        {
            string output = CommandLine.Value("-surveyOut");
            string seedList = CommandLine.Value("-surveySeeds");
            if (string.IsNullOrEmpty(output) || string.IsNullOrEmpty(seedList))
            {
                Debug.LogError("WorldSurvey: -surveySeeds <n,n,...> and -surveyOut <file.json> are required.");
                EditorApplication.Exit(2);
                return;
            }
            var seeds = new List<int>();
            foreach (string part in seedList.Split(','))
            {
                if (!int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out int seed))
                {
                    Debug.LogError($"WorldSurvey: '{part}' in -surveySeeds is not an integer.");
                    EditorApplication.Exit(2);
                    return;
                }
                seeds.Add(seed);
            }
            if (!TryReadFloat("-surveySize", DefaultMeasureSize, out float size) || !TryReadFloat("-surveyPixel", DefaultMeasurePixel, out float pixel))
            {
                EditorApplication.Exit(2);
                return;
            }
            int loadRadius = DefaultLoadRadius;
            if (CommandLine.Value("-surveyLoadRadius") != null && (!TryReadInt("-surveyLoadRadius", out loadRadius) || loadRadius < 1))
            {
                Debug.LogError("WorldSurvey: -surveyLoadRadius wants a whole number of cells from 1.");
                EditorApplication.Exit(2);
                return;
            }
            SO_WorldSettings settings = LoadSettings();
            if (settings == null)
            {
                EditorApplication.Exit(1);
                return;
            }

            var timer = Stopwatch.StartNew();
            var report = new SurveyReport { size = size, pixel = pixel, seeds = new SeedReport[seeds.Count] };
            var total = new Measurements();
            for (int i = 0; i < seeds.Count; i++)
            {
                var seedTimer = Stopwatch.StartNew();
                Measurements seedMeasurements = Measure(new WorldGenerator(seeds[i], settings), size, pixel, loadRadius);
                report.seeds[i] = seedMeasurements.Summarize(settings);
                report.seeds[i].seed = seeds[i];
                report.seeds[i].seconds = (float)seedTimer.Elapsed.TotalSeconds;
                total.Add(seedMeasurements);
                Debug.Log(Describe($"seed {seeds[i]}", report.seeds[i]));
            }
            report.total = total.Summarize(settings);
            report.total.seconds = (float)timer.Elapsed.TotalSeconds;
            Debug.Log(Describe("total", report.total));

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
            File.WriteAllText(output, JsonUtility.ToJson(report, true));
            Debug.Log($"WorldSurvey: {seeds.Count} seeds, {size} m at {pixel} m a pixel -> {output} in {timer.Elapsed.TotalSeconds:F1} s");
            EditorApplication.Exit(0);
        }

        private static SO_WorldSettings LoadSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<SO_WorldSettings>(SettingsPath);
            if (settings == null)
            {
                Debug.LogError($"WorldSurvey: no SO_WorldSettings at {SettingsPath}.");
                return null;
            }
            string overrides = CommandLine.Value("-surveySet");
            return string.IsNullOrEmpty(overrides) ? settings : WithOverrides(settings, overrides);
        }

        /// <summary>
        /// A copy of <paramref name="settings"/> with fields set from "_field=value,_field=x:y", so
        /// values can be tried without touching the asset; null if one does not apply.
        /// </summary>
        private static SO_WorldSettings WithOverrides(SO_WorldSettings settings, string overrides)
        {
            SO_WorldSettings copy = Object.Instantiate(settings);
            var serialized = new SerializedObject(copy);
            foreach (string pair in overrides.Split(','))
            {
                string[] parts = pair.Split('=');
                SerializedProperty property = parts.Length == 2 ? serialized.FindProperty(parts[0]) : null;
                if (property == null || !TrySet(property, parts[1]))
                {
                    Debug.LogError($"WorldSurvey: cannot apply '{pair}' from -surveySet.");
                    return null;
                }
                Debug.Log($"WorldSurvey: {parts[0]} = {parts[1]}");
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return copy;
        }

        private static bool TrySet(SerializedProperty property, string text)
        {
            const NumberStyles Style = NumberStyles.Float;
            CultureInfo culture = CultureInfo.InvariantCulture;
            switch (property.propertyType)
            {
                case SerializedPropertyType.Float when float.TryParse(text, Style, culture, out float f):
                    property.floatValue = f;
                    return true;
                case SerializedPropertyType.Integer when int.TryParse(text, NumberStyles.Integer, culture, out int i):
                    property.intValue = i;
                    return true;
                case SerializedPropertyType.Vector2:
                    string[] xy = text.Split(':');
                    if (xy.Length == 2 && float.TryParse(xy[0], Style, culture, out float x) && float.TryParse(xy[1], Style, culture, out float y))
                    {
                        property.vector2Value = new Vector2(x, y);
                        return true;
                    }
                    return false;
                default:
                    return false;
            }
        }

        private static bool TryReadInt(string name, out int value)
        {
            string text = CommandLine.Value(name);
            return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        private static bool TryReadFloat(string name, float fallback, out float value)
        {
            string text = CommandLine.Value(name);
            if (text == null)
            {
                value = fallback;
                return true;
            }
            if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && value > 0f)
            {
                return true;
            }
            Debug.LogError($"WorldSurvey: {name} wants a number of metres above 0, got '{text}'.");
            return false;
        }

        #region Render

        private static void Render(WorldGenerator world, float size, float pixel, string output)
        {
            SO_WorldSettings settings = world.Settings;
            int side = Mathf.CeilToInt(size / pixel);
            float origin = -side * pixel * 0.5f;
            var colours = new Color32[side * side];
            var regions = new RegionCoord[side * side];

            // Row 0 of a Texture2D is the bottom, so a row's Z grows with it and north is up.
            for (int row = 0; row < side; row++)
            {
                float z = origin + (row + 0.5f) * pixel;
                for (int column = 0; column < side; column++)
                {
                    float x = origin + (column + 0.5f) * pixel;
                    colours[row * side + column] = GroundColour(settings, world.HeightAt(x, z));
                    regions[row * side + column] = world.RegionAt(world.CellAt(x, z));
                }
            }

            TintRegionBorders(world, regions, colours, side);
            MarkSettlements(world, colours, side, origin, pixel);
            OutlineClearing(settings.StartClearing, colours, side, origin, pixel);

            var texture = new Texture2D(side, side, TextureFormat.RGB24, false);
            texture.SetPixels32(colours);
            texture.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
            File.WriteAllBytes(output, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
        }

        private static Color32 GroundColour(SO_WorldSettings settings, float height)
        {
            if (height <= Waterline)
            {
                return Color32.Lerp(ShallowWater, DeepWater, Mathf.Clamp01(height / settings.Seabed));
            }
            if (height < LandSandTop)
            {
                return Color32.Lerp(Sand, Grass, height / LandSandTop);
            }
            return Color32.Lerp(Grass, Rock, Mathf.Clamp01((height - LandSandTop) / (settings.SettledPeak.y - LandSandTop)));
        }

        /// <summary>Tints the pixels either side of a region's border with the region's own kind.</summary>
        private static void TintRegionBorders(WorldGenerator world, RegionCoord[] regions, Color32[] colours, int side)
        {
            for (int row = 0; row < side; row++)
            {
                for (int column = 0; column < side; column++)
                {
                    int i = row * side + column;
                    bool border = (column > 0 && !regions[i - 1].Equals(regions[i]))
                        || (column < side - 1 && !regions[i + 1].Equals(regions[i]))
                        || (row > 0 && !regions[i - side].Equals(regions[i]))
                        || (row < side - 1 && !regions[i + side].Equals(regions[i]));
                    if (border)
                    {
                        colours[i] = Color32.Lerp(colours[i], TintOf(world.KindOf(regions[i])), BorderTint);
                    }
                }
            }
        }

        private static Color32 TintOf(RegionKind kind)
        {
            switch (kind)
            {
                case RegionKind.OpenSea:
                    return OpenSeaTint;
                case RegionKind.Archipelago:
                    return ArchipelagoTint;
                default:
                    return SettledTint;
            }
        }

        private static void MarkSettlements(WorldGenerator world, Color32[] colours, int side, float origin, float pixel)
        {
            float half = -origin;
            int regionCells = world.Settings.RegionCells;
            float regionSize = regionCells * world.Settings.CellSize;
            int reach = Mathf.CeilToInt(half / regionSize) + 1;
            for (int rx = -reach; rx <= reach; rx++)
            {
                for (int rz = -reach; rz <= reach; rz++)
                {
                    var region = new RegionCoord(rx, rz);
                    for (int i = 0; i < world.SettledCount(region); i++)
                    {
                        IslandSite site = world.Settled(region, i);
                        FillRect(site.Settlement.Strip, StripMark, colours, side, origin, pixel);
                        FillRect(site.Settlement.Pier, PierMark, colours, side, origin, pixel);
                        if (site.Settlement.HasFort)
                        {
                            FillRect(site.Settlement.FortFootprint, FortMark, colours, side, origin, pixel);
                        }
                    }
                }
            }
        }

        private static void FillRect(OrientedRect rect, Color32 colour, Color32[] colours, int side, float origin, float pixel)
        {
            float reach = Mathf.Abs(rect.Out.x) * rect.HalfLength + Mathf.Abs(rect.Out.y) * rect.HalfWidth;
            float reachZ = Mathf.Abs(rect.Out.y) * rect.HalfLength + Mathf.Abs(rect.Out.x) * rect.HalfWidth;
            int columnMin = Mathf.Max(0, Mathf.FloorToInt((rect.Centre.x - reach - origin) / pixel));
            int columnMax = Mathf.Min(side - 1, Mathf.CeilToInt((rect.Centre.x + reach - origin) / pixel));
            int rowMin = Mathf.Max(0, Mathf.FloorToInt((rect.Centre.y - reachZ - origin) / pixel));
            int rowMax = Mathf.Min(side - 1, Mathf.CeilToInt((rect.Centre.y + reachZ - origin) / pixel));
            for (int row = rowMin; row <= rowMax; row++)
            {
                for (int column = columnMin; column <= columnMax; column++)
                {
                    var at = new Vector2(origin + (column + 0.5f) * pixel, origin + (row + 0.5f) * pixel);
                    if (rect.Contains(at))
                    {
                        colours[row * side + column] = colour;
                    }
                }
            }
        }

        private static void OutlineClearing(float radius, Color32[] colours, int side, float origin, float pixel)
        {
            for (int row = 0; row < side; row++)
            {
                float z = origin + (row + 0.5f) * pixel;
                for (int column = 0; column < side; column++)
                {
                    float x = origin + (column + 0.5f) * pixel;
                    if (Mathf.Abs(Mathf.Sqrt(x * x + z * z) - radius) < ClearingRing * pixel * 0.5f)
                    {
                        colours[row * side + column] = ClearingMark;
                    }
                }
            }
        }

        #endregion

        #region Measure

        private static Measurements Measure(WorldGenerator world, float size, float pixel, int loadRadius)
        {
            var measurements = new Measurements();
            MeasureWater(world, size, pixel, measurements);
            MeasureVillages(world, size, measurements);
            MeasureRegions(world, size, measurements);
            MeasureCost(world, size, loadRadius, measurements);
            return measurements;
        }

        /// <summary>
        /// The distance from each water pixel of the area to the nearest land pixel, by the kind of
        /// the region the pixel is in. The grid reaches <see cref="EdgeMargin"/> past the area so
        /// land just outside it counts; only the area's own pixels are kept.
        /// </summary>
        private static void MeasureWater(WorldGenerator world, float size, float pixel, Measurements measurements)
        {
            int inner = Mathf.CeilToInt(size / pixel);
            int margin = Mathf.CeilToInt(EdgeMargin / pixel);
            int side = inner + 2 * margin;
            float origin = -side * pixel * 0.5f;

            var land = new bool[side * side];
            var squared = new float[side * side];
            for (int row = 0; row < side; row++)
            {
                float z = origin + (row + 0.5f) * pixel;
                for (int column = 0; column < side; column++)
                {
                    land[row * side + column] = world.HeightAt(origin + (column + 0.5f) * pixel, z) > Waterline;
                }
            }
            SquaredDistanceToLand(land, side, squared);

            for (int row = margin; row < side - margin; row++)
            {
                float z = origin + (row + 0.5f) * pixel;
                for (int column = margin; column < side - margin; column++)
                {
                    int i = row * side + column;
                    if (!land[i])
                    {
                        float x = origin + (column + 0.5f) * pixel;
                        RegionKind kind = world.KindOf(world.RegionAt(world.CellAt(x, z)));
                        float distance = Mathf.Sqrt(squared[i]) * pixel;
                        measurements.Water[(int)kind].Add(distance);
                        if (distance > measurements.FarthestDistance[(int)kind])
                        {
                            measurements.FarthestDistance[(int)kind] = distance;
                            measurements.FarthestAt[(int)kind] = new Vector2(x, z);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Exact squared Euclidean distance, in pixels, from each pixel to the nearest land pixel:
        /// the lower envelope of parabolas down each column and then along each row
        /// (Felzenszwalb and Huttenlocher), linear in the pixel count.
        /// </summary>
        private static void SquaredDistanceToLand(bool[] land, int side, float[] squared)
        {
            const float Far = 1e20f;
            for (int i = 0; i < land.Length; i++)
            {
                squared[i] = land[i] ? 0f : Far;
            }

            var output = new float[side];
            var parabola = new int[side];
            var boundary = new float[side + 1];
            for (int column = 0; column < side; column++)
            {
                LowerEnvelope(squared, column, side, side, output, parabola, boundary);
            }
            for (int row = 0; row < side; row++)
            {
                LowerEnvelope(squared, row * side, 1, side, output, parabola, boundary);
            }
        }

        private static void LowerEnvelope(float[] f, int start, int stride, int count, float[] output, int[] parabola, float[] boundary)
        {
            int k = 0;
            parabola[0] = 0;
            boundary[0] = float.NegativeInfinity;
            boundary[1] = float.PositiveInfinity;
            for (int q = 1; q < count; q++)
            {
                float s = Crossing(f, start, stride, q, parabola[k]);
                while (s <= boundary[k])
                {
                    k--;
                    s = Crossing(f, start, stride, q, parabola[k]);
                }
                k++;
                parabola[k] = q;
                boundary[k] = s;
                boundary[k + 1] = float.PositiveInfinity;
            }

            k = 0;
            for (int q = 0; q < count; q++)
            {
                while (boundary[k + 1] < q)
                {
                    k++;
                }
                int p = parabola[k];
                output[q] = (q - p) * (q - p) + f[start + p * stride];
            }
            for (int q = 0; q < count; q++)
            {
                f[start + q * stride] = output[q];
            }
        }

        private static float Crossing(float[] f, int start, int stride, int q, int p)
        {
            return ((f[start + q * stride] + q * q) - (f[start + p * stride] + p * p)) / (2f * q - 2f * p);
        }

        /// <summary>
        /// Straight tracks of <see cref="TrackLength"/> from random points of the area in random
        /// directions: the settled islands whose centre passes within <see cref="VillageReach"/>,
        /// ordered along the track, and the distance along it between successive ones.
        /// </summary>
        private static void MeasureVillages(WorldGenerator world, float size, Measurements measurements)
        {
            var random = new System.Random(TrackSeed);
            float half = size * 0.5f;
            var along = new List<float>();
            for (int track = 0; track < TrackCount; track++)
            {
                var from = new Vector2((float)(random.NextDouble() * 2.0 - 1.0) * half, (float)(random.NextDouble() * 2.0 - 1.0) * half);
                float angle = (float)(random.NextDouble() * 2.0 * System.Math.PI);
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 to = from + direction * TrackLength;

                float lowX = Mathf.Min(from.x, to.x) - VillageReach;
                float highX = Mathf.Max(from.x, to.x) + VillageReach;
                float lowZ = Mathf.Min(from.y, to.y) - VillageReach;
                float highZ = Mathf.Max(from.y, to.y) + VillageReach;
                RegionCoord first = world.RegionAt(world.CellAt(lowX, lowZ));
                RegionCoord last = world.RegionAt(world.CellAt(highX, highZ));
                along.Clear();
                for (int rx = first.X; rx <= last.X; rx++)
                {
                    for (int rz = first.Z; rz <= last.Z; rz++)
                    {
                        var region = new RegionCoord(rx, rz);
                        for (int i = 0; i < world.SettledCount(region); i++)
                        {
                            IslandSite site = world.Settled(region, i);
                            float t = Vector2.Dot(site.Centre - from, direction);
                            float onTrack = Mathf.Clamp(t, 0f, TrackLength);
                            if (Vector2.Distance(site.Centre, from + direction * onTrack) <= VillageReach)
                            {
                                along.Add(onTrack);
                            }
                        }
                    }
                }
                along.Sort();
                measurements.Tracks++;
                measurements.TracksWithNone += along.Count == 0 ? 1 : 0;
                for (int i = 1; i < along.Count; i++)
                {
                    measurements.Gaps.Add(along[i] - along[i - 1]);
                }
            }
        }

        private static void MeasureRegions(WorldGenerator world, float size, Measurements measurements)
        {
            int cells = world.Settings.RegionCells;
            float half = size * 0.5f;
            float cell = world.Settings.CellSize;
            int reach = Mathf.CeilToInt(half / (cells * cell)) + 1;
            for (int rx = -reach; rx <= reach; rx++)
            {
                for (int rz = -reach; rz <= reach; rz++)
                {
                    // The middle of the region's cells: its first cell's centre plus half the rest.
                    float centreX = (rx * cells + (cells - 1) * 0.5f) * cell;
                    float centreZ = (rz * cells + (cells - 1) * 0.5f) * cell;
                    if (Mathf.Abs(centreX) <= half && Mathf.Abs(centreZ) <= half)
                    {
                        measurements.Regions[(int)world.KindOf(new RegionCoord(rx, rz))]++;
                    }
                }
            }
        }

        /// <summary>
        /// The islands and triangles of every streamer square whose centre cell is in the area,
        /// with each island's mesh built once by <see cref="IslandMeshBuilder"/> into a scratch mesh.
        /// </summary>
        private static void MeasureCost(WorldGenerator world, float size, int loadRadius, Measurements measurements)
        {
            int reach = Mathf.FloorToInt(size * 0.5f / world.Settings.CellSize);
            var builder = new IslandMeshBuilder();
            var mesh = new Mesh();
            var triangles = new Dictionary<CellCoord, int>();
            for (int cx = -reach - loadRadius; cx <= reach + loadRadius; cx++)
            {
                for (int cz = -reach - loadRadius; cz <= reach + loadRadius; cz++)
                {
                    var cell = new CellCoord(cx, cz);
                    if (world.TryGetIsland(cell, out IslandSite site))
                    {
                        builder.Build(world, site, mesh);
                        triangles.Add(cell, (int)(mesh.GetIndexCount(0) / 3));
                    }
                }
            }
            Object.DestroyImmediate(mesh);

            for (int cx = -reach; cx <= reach; cx++)
            {
                for (int cz = -reach; cz <= reach; cz++)
                {
                    int islands = 0;
                    int count = 0;
                    for (int dx = -loadRadius; dx <= loadRadius; dx++)
                    {
                        for (int dz = -loadRadius; dz <= loadRadius; dz++)
                        {
                            if (triangles.TryGetValue(new CellCoord(cx + dx, cz + dz), out int cellTriangles))
                            {
                                islands++;
                                count += cellTriangles;
                            }
                        }
                    }
                    measurements.SquareIslands.Add(islands);
                    measurements.SquareTriangles.Add(count);
                    if (count > measurements.MostTriangles)
                    {
                        measurements.MostTriangles = count;
                        measurements.MostTrianglesAt = $"cell ({cx}, {cz})";
                    }
                }
            }
        }

        #endregion

        #region Report

        /// <summary>The numbers collected over one world, or summed over several.</summary>
        private sealed class Measurements
        {
            public readonly List<float>[] Water = { new List<float>(), new List<float>(), new List<float>() };
            public readonly int[] Regions = new int[3];
            public readonly float[] FarthestDistance = new float[3];
            public readonly Vector2[] FarthestAt = new Vector2[3];
            public readonly List<float> Gaps = new List<float>();
            public readonly List<int> SquareIslands = new List<int>();
            public readonly List<int> SquareTriangles = new List<int>();
            public int Tracks;
            public int TracksWithNone;
            public int MostTriangles;
            public string MostTrianglesAt = string.Empty;

            public void Add(Measurements other)
            {
                for (int i = 0; i < Water.Length; i++)
                {
                    Water[i].AddRange(other.Water[i]);
                    Regions[i] += other.Regions[i];
                    if (other.FarthestDistance[i] > FarthestDistance[i])
                    {
                        FarthestDistance[i] = other.FarthestDistance[i];
                        FarthestAt[i] = other.FarthestAt[i];
                    }
                }
                Gaps.AddRange(other.Gaps);
                SquareIslands.AddRange(other.SquareIslands);
                SquareTriangles.AddRange(other.SquareTriangles);
                Tracks += other.Tracks;
                TracksWithNone += other.TracksWithNone;
                if (other.MostTriangles > MostTriangles)
                {
                    MostTriangles = other.MostTriangles;
                    MostTrianglesAt = other.MostTrianglesAt;
                }
            }

            public SeedReport Summarize(SO_WorldSettings settings)
            {
                var report = new SeedReport { water = new WaterReport[Kinds.Length] };
                var all = new List<float>();
                for (int i = 0; i < Kinds.Length; i++)
                {
                    report.water[i] = Spread(Kinds[i].ToString(), Water[i]);
                    report.water[i].maxAt = $"({FarthestAt[i].x:F0}, {FarthestAt[i].y:F0})";
                    all.AddRange(Water[i]);
                }
                report.waterAll = Spread("All", all);

                int regions = Regions[0] + Regions[1] + Regions[2];
                report.regions = new RegionReport
                {
                    count = regions,
                    openSeaShare = Share(Regions[(int)RegionKind.OpenSea], regions),
                    archipelagoShare = Share(Regions[(int)RegionKind.Archipelago], regions),
                    settledShare = Share(Regions[(int)RegionKind.Settled], regions),
                    drawnOpenSeaShare = settings.OpenSeaShare,
                    drawnSettledShare = settings.SettledShare,
                    drawnArchipelagoShare = 1f - settings.OpenSeaShare - settings.SettledShare,
                };
                report.regions.drawnSettledWithoutIslandShare = settings.SettledShare > 0f
                    ? 1f - report.regions.settledShare / settings.SettledShare
                    : 0f;

                var gaps = new List<float>(Gaps);
                gaps.Sort();
                float sum = 0f;
                foreach (float gap in gaps)
                {
                    sum += gap;
                }
                report.villages = new VillageReport
                {
                    tracks = Tracks,
                    noneShare = Share(TracksWithNone, Tracks),
                    gaps = gaps.Count,
                    meanGap = gaps.Count > 0 ? sum / gaps.Count : 0f,
                    medianGap = Percentile(gaps, Median),
                };

                report.cost = new CostReport
                {
                    squares = SquareIslands.Count,
                    meanIslands = Mean(SquareIslands),
                    maxIslands = Max(SquareIslands),
                    meanTriangles = Mean(SquareTriangles),
                    maxTriangles = Max(SquareTriangles),
                    maxTrianglesAt = MostTrianglesAt,
                    drawsPerIsland = DrawsPerIsland,
                    meanDraws = Mean(SquareIslands) * DrawsPerIsland,
                    maxDraws = Max(SquareIslands) * DrawsPerIsland,
                };
                return report;
            }
        }

        private static WaterReport Spread(string kind, List<float> distances)
        {
            distances.Sort();
            return new WaterReport
            {
                kind = kind,
                pixels = distances.Count,
                median = Percentile(distances, Median),
                p90 = Percentile(distances, NinetiethPercentile),
                max = distances.Count > 0 ? distances[distances.Count - 1] : 0f,
            };
        }

        /// <summary>The nearest-rank percentile of an ascending list; 0 for an empty one.</summary>
        private static float Percentile(List<float> sorted, float share)
        {
            if (sorted.Count == 0)
            {
                return 0f;
            }
            int rank = Mathf.CeilToInt(share * sorted.Count);
            return sorted[Mathf.Clamp(rank - 1, 0, sorted.Count - 1)];
        }

        private static float Share(int part, int whole)
        {
            return whole > 0 ? (float)part / whole : 0f;
        }

        private static float Mean(List<int> values)
        {
            long sum = 0;
            foreach (int value in values)
            {
                sum += value;
            }
            return values.Count > 0 ? (float)sum / values.Count : 0f;
        }

        private static int Max(List<int> values)
        {
            int max = 0;
            foreach (int value in values)
            {
                max = Mathf.Max(max, value);
            }
            return max;
        }

        private static string Describe(string label, SeedReport report)
        {
            var text = new StringBuilder();
            text.AppendLine($"WorldSurvey: {label} ({report.seconds:F1} s)");
            foreach (WaterReport water in report.water)
            {
                text.AppendLine($"  water near {water.kind}: median {water.median:F0} m, p90 {water.p90:F0} m, max {water.max:F0} m at {water.maxAt} ({water.pixels} pixels)");
            }
            text.AppendLine($"  water overall: median {report.waterAll.median:F0} m, p90 {report.waterAll.p90:F0} m, max {report.waterAll.max:F0} m");
            RegionReport r = report.regions;
            text.AppendLine($"  regions {r.count}: open sea {r.openSeaShare:P0}, archipelago {r.archipelagoShare:P0}, settled {r.settledShare:P0}"
                + $" (drawn {r.drawnOpenSeaShare:P0}, {r.drawnArchipelagoShare:P0}, {r.drawnSettledShare:P0}); drawn settled without an island {r.drawnSettledWithoutIslandShare:P0}");
            VillageReport v = report.villages;
            text.AppendLine($"  villages: {v.gaps} gaps, mean {v.meanGap:F0} m, median {v.medianGap:F0} m, {v.noneShare:P0} of {v.tracks} tracks with none");
            CostReport c = report.cost;
            text.Append($"  cost over {c.squares} squares: islands mean {c.meanIslands:F1} max {c.maxIslands},"
                + $" triangles mean {c.meanTriangles:F0} max {c.maxTriangles} at {c.maxTrianglesAt}, draws mean {c.meanDraws:F1} max {c.maxDraws}");
            return text.ToString();
        }

        /// <summary>The JSON report: one entry a seed, and the total over them.</summary>
        [System.Serializable]
        private sealed class SurveyReport
        {
            /// <summary>Side of the square measured, in metres.</summary>
            public float size;

            /// <summary>Metres a pixel.</summary>
            public float pixel;

            /// <summary>One per seed.</summary>
            public SeedReport[] seeds;

            /// <summary>All seeds pooled.</summary>
            public SeedReport total;
        }

        /// <summary>The numbers for one seed, or for all.</summary>
        [System.Serializable]
        private sealed class SeedReport
        {
            /// <summary>The world's seed; 0 in the total.</summary>
            public int seed;

            /// <summary>Run time of the measurement, in seconds.</summary>
            public float seconds;

            /// <summary>Distance from water to the nearest land by the kind of region, in metres.</summary>
            public WaterReport[] water;

            /// <summary>The same over every kind.</summary>
            public WaterReport waterAll;

            /// <summary>The regions' kinds.</summary>
            public RegionReport regions;

            /// <summary>The distances sailed between settled islands.</summary>
            public VillageReport villages;

            /// <summary>Islands and triangles in a streamer square.</summary>
            public CostReport cost;
        }

        /// <summary>Distance from water to the nearest land, for one kind of region.</summary>
        [System.Serializable]
        private sealed class WaterReport
        {
            /// <summary>The kind of region the water pixel is in.</summary>
            public string kind;

            /// <summary>Water pixels measured.</summary>
            public int pixels;

            /// <summary>Median distance, in metres.</summary>
            public float median;

            /// <summary>90th percentile distance, in metres.</summary>
            public float p90;

            /// <summary>Largest distance, in metres.</summary>
            public float max;

            /// <summary>Where the largest distance is, as world (x, z) in metres; empty for all kinds together.</summary>
            public string maxAt;
        }

        /// <summary>The regions in the area, by kind as <c>KindOf</c> says, against what the settings draw.</summary>
        [System.Serializable]
        private sealed class RegionReport
        {
            /// <summary>Regions whose centre is in the area.</summary>
            public int count;

            /// <summary>Share that are open sea.</summary>
            public float openSeaShare;

            /// <summary>Share that are archipelagos, including settled ones left without an island.</summary>
            public float archipelagoShare;

            /// <summary>Share that hold a settled island.</summary>
            public float settledShare;

            /// <summary>The settings' share drawn open sea.</summary>
            public float drawnOpenSeaShare;

            /// <summary>The settings' share drawn archipelago.</summary>
            public float drawnArchipelagoShare;

            /// <summary>The settings' share drawn settled.</summary>
            public float drawnSettledShare;

            /// <summary>The share of regions drawn settled that ended with no settled island, from the shares.</summary>
            public float drawnSettledWithoutIslandShare;
        }

        /// <summary>The distance sailed along straight tracks from one settled island to the next.</summary>
        [System.Serializable]
        private sealed class VillageReport
        {
            /// <summary>Tracks sailed.</summary>
            public int tracks;

            /// <summary>Share of tracks that pass no settled island.</summary>
            public float noneShare;

            /// <summary>Distances between successive settled islands.</summary>
            public int gaps;

            /// <summary>Their mean, in metres.</summary>
            public float meanGap;

            /// <summary>Their median, in metres.</summary>
            public float medianGap;
        }

        /// <summary>What a streamer square holds.</summary>
        [System.Serializable]
        private sealed class CostReport
        {
            /// <summary>Squares measured.</summary>
            public int squares;

            /// <summary>Mean islands in a square.</summary>
            public float meanIslands;

            /// <summary>Most islands in a square.</summary>
            public int maxIslands;

            /// <summary>Mean triangles in a square.</summary>
            public float meanTriangles;

            /// <summary>Most triangles in a square.</summary>
            public int maxTriangles;

            /// <summary>The centre cell of the square with the most triangles.</summary>
            public string maxTrianglesAt;

            /// <summary>Draws an island costs.</summary>
            public int drawsPerIsland;

            /// <summary>Mean draws in a square.</summary>
            public float meanDraws;

            /// <summary>Most draws in a square.</summary>
            public int maxDraws;
        }

        #endregion
    }
}
