namespace Game.Tests.EditMode
{
    using System.IO;
    using NUnit.Framework;
    using UnityEngine;
    using Game.Editor;
    using Game.Gameplay.World;

    /// <summary>
    /// <see cref="TerrainExport"/> for one seed: two patches of three files each, the binaries the size
    /// of the grid, the header's fields, a sample equal to the game's height at its point, the origin
    /// patch holding the fixed settled island's fort, and the check points equal to the game's answers.
    /// </summary>
    public sealed class TerrainExportTests
    {
        private const int Seed = 1;
        private const int GridSamples = 501;
        private const float PatchSize = 2000f;
        private const float GridSpacing = 4f;
        private const int SampleX = 123;
        private const int SampleZ = 345;
        private const int ChecksPerPatch = 512;
        private const float AwayMinDistance = 1500f;

        private SO_WorldSettings _settings;
        private string _folder;

        [SetUp]
        public void SetUp()
        {
            _settings = ScriptableObject.CreateInstance<SO_WorldSettings>();
            _folder = Path.Combine(Path.GetTempPath(), System.Guid.NewGuid().ToString());
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_settings);
            if (Directory.Exists(_folder))
            {
                Directory.Delete(_folder, true);
            }
        }

        [Test]
        public void Export_WritesTwoPatches_WithTheFilesTheirSizesAndTheHeader()
        {
            TerrainExport.Result result = TerrainExport.Export(new[] { Seed }, _settings, _folder);

            Assert.AreEqual(2, result.Patches);
            Assert.IsEmpty(result.Skipped);
            foreach (string kind in new[] { "origin", "away" })
            {
                string stem = Path.Combine(_folder, $"{Seed}_{kind}");
                Assert.AreEqual(GridSamples * GridSamples * sizeof(float), new FileInfo(stem + ".heights").Length, kind);
                Assert.AreEqual(GridSamples * GridSamples, new FileInfo(stem + ".piers").Length, kind);

                TerrainExport.PatchHeader header = ReadHeader(kind);
                Assert.AreEqual(Seed, header.seed);
                Assert.AreEqual(kind, header.kind);
                Assert.AreEqual(PatchSize, header.size);
                Assert.AreEqual(GridSpacing, header.spacing);
                Assert.AreEqual(GridSamples, header.samples);
                Assert.AreEqual(_settings.Seabed, header.seabed);
                Assert.AreEqual(ChecksPerPatch, header.checks.Length);
            }

            TerrainExport.PatchHeader origin = ReadHeader("origin");
            Assert.AreEqual(0f, origin.centreX);
            Assert.AreEqual(0f, origin.centreZ);
            TerrainExport.PatchHeader away = ReadHeader("away");
            Assert.That(new Vector2(away.centreX, away.centreZ).magnitude, Is.GreaterThan(AwayMinDistance));
        }

        [Test]
        public void Export_SamplesTheGamesHeightAndPier_AtTheirPoints()
        {
            TerrainExport.Export(new[] { Seed }, _settings, _folder);
            var world = new WorldGenerator(Seed, _settings);

            foreach (string kind in new[] { "origin", "away" })
            {
                TerrainExport.PatchHeader header = ReadHeader(kind);
                float x = header.centreX - PatchSize * 0.5f + GridSpacing * SampleX;
                float z = header.centreZ - PatchSize * 0.5f + GridSpacing * SampleZ;
                byte[] bytes = File.ReadAllBytes(Path.Combine(_folder, $"{Seed}_{kind}.heights"));
                float sample = System.BitConverter.ToSingle(bytes, (SampleZ * GridSamples + SampleX) * sizeof(float));
                Assert.AreEqual(world.HeightAt(x, z), sample, kind);

                byte[] piers = File.ReadAllBytes(Path.Combine(_folder, $"{Seed}_{kind}.piers"));
                Assert.AreEqual(world.PierAt(x, z) ? 1 : 0, piers[SampleZ * GridSamples + SampleX], kind);

                foreach (TerrainExport.CheckPoint check in header.checks)
                {
                    Assert.AreEqual(world.HeightAt(check.x, check.z), check.height, kind);
                    Assert.AreEqual(world.PierAt(check.x, check.z) ? 1 : 0, check.pier, kind);
                }
            }
        }

        [Test]
        public void Export_OriginPatch_HoldsTheFixedSettledIslandsFort()
        {
            TerrainExport.Export(new[] { Seed }, _settings, _folder);
            IslandSettlement settlement = new WorldGenerator(Seed, _settings).FixedSettled.Settlement;

            Assert.IsTrue(settlement.HasFort);
            TerrainExport.Fort[] forts = ReadHeader("origin").forts;
            Assert.That(forts, Has.Some.Matches<TerrainExport.Fort>(f =>
                f.x == settlement.FortPoint.x && f.z == settlement.FortPoint.y && f.facingDeg == settlement.FortFacingDeg));
        }

        private TerrainExport.PatchHeader ReadHeader(string kind)
        {
            string json = File.ReadAllText(Path.Combine(_folder, $"{Seed}_{kind}.json"));
            return JsonUtility.FromJson<TerrainExport.PatchHeader>(json);
        }
    }
}
