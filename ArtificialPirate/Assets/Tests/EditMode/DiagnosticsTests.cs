namespace Game.Tests.EditMode
{
    using System;
    using NUnit.Framework;
    using UnityEngine;
    using Game.Systems;

    /// <summary>
    /// The diagnostics report's parts: histogram statistics against exact ones, problems kept apart
    /// and de-duplicated, and the report's sections in order.
    /// </summary>
    public sealed class DiagnosticsTests
    {
        [SetUp]
        public void SetUp()
        {
            Log.ResetForTesting();
        }

        [Test]
        public void Histogram_QuantilesWithinOneBinOfExact()
        {
            var h = new Histogram(400, 0.5f);
            var rng = new System.Random(5);
            var values = new float[5000];
            for (int i = 0; i < values.Length; i++)
            {
                values[i] = (float)(rng.NextDouble() * rng.NextDouble() * 120.0);
                h.Add(values[i]);
            }
            Array.Sort(values);
            foreach (float q in new[] { 0.05f, 0.5f, 0.95f })
            {
                float exact = values[(int)Math.Ceiling(q * values.Length) - 1];
                Assert.AreEqual(exact, h.Quantile(q), 0.5f, $"q {q}");
            }
            Assert.AreEqual(values[0], h.Min, 1e-5f);
            Assert.AreEqual(values[values.Length - 1], h.Max, 1e-5f);
        }

        [Test]
        public void Histogram_EmptyIsNaN_OverflowIsExactMax()
        {
            var h = new Histogram(10, 1f);
            Assert.IsNaN(h.Quantile(0.5f));
            Assert.IsNaN(h.Mean);
            h.Add(2f);
            h.Add(250f);
            Assert.AreEqual(250f, h.Quantile(1f), 1e-5f, "past the last bin, the quantile is the exact max");
        }

        [Test]
        public void ProblemLog_DeduplicatesCountsAndCaps()
        {
            var log = new ProblemLog();
            string stack = "at A.B ()\nat C.D ()\nat E.F ()\nat G.H ()\nat I.J ()\nat K.L ()\nat M.N ()\nat O.P ()\n";
            log.Add("Exception", "NullReferenceException: x", stack, 1f);
            log.Add("Exception", "NullReferenceException: x", stack, 4f);
            Assert.AreEqual(1, log.Entries.Count);
            Assert.AreEqual(2, log.Entries[0].Count);
            Assert.AreEqual(1f, log.Entries[0].First);
            Assert.AreEqual(4f, log.Entries[0].Last);
            Assert.AreEqual(ProblemLog.StackLines, log.Entries[0].Stack.Split('\n').Length, "the top of the stack only");

            for (int i = 0; i < ProblemLog.MaxDistinct + 3; i++)
            {
                log.Add("Error", $"error {i}", "", 5f);
            }
            Assert.AreEqual(ProblemLog.MaxDistinct, log.Entries.Count);
            Assert.AreEqual(4, log.Dropped, "the 1 exception + 9 errors were kept; 4 more counted only");
        }

        [Test]
        public void Files_RotateTheLastSessionToPrevious()
        {
            string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "diagnostics-test-" + Guid.NewGuid().ToString("N"));
            try
            {
                var files = new DiagnosticsFiles(folder);
                Assert.IsNull(files.ReadPrevious(), "no previous session yet");
                files.WriteCurrent("session one, first");
                files.WriteCurrent("session one, last");
                files.Rotate();
                Assert.AreEqual("session one, last", files.ReadPrevious(), "the last write of the last session");
                Assert.IsFalse(System.IO.File.Exists(files.CurrentPath), "the new session starts without a report");
                files.WriteCurrent("session two");
                files.Rotate();
                Assert.AreEqual("session two", files.ReadPrevious(), "a rotation replaces the older previous");
            }
            finally
            {
                if (System.IO.Directory.Exists(folder))
                {
                    System.IO.Directory.Delete(folder, true);
                }
            }
        }

        [Test]
        public void Share_WithoutAShareSheet_WritesTheFile()
        {
            string path = System.IO.Path.Combine(Application.persistentDataPath, "diagnostics", "shared.txt");
            new PlatformDiagnosticsExport().Share("Diagnostics", "the report");
            Assert.AreEqual("the report", System.IO.File.ReadAllText(path));
        }

        [Test]
        public void Report_HasHeaderStatsProblemsAndLogInOrder()
        {
            var go = new GameObject("Recorder");
            try
            {
                var recorder = go.AddComponent<DiagnosticsRecorder>();
                var build = ScriptableObject.CreateInstance<SO_BuildInfo>();
                build.Stamp("abc1234", "2026-11-18T03:00:00Z", "dev", 7);
                recorder.UseBuild(build);
                for (int i = 0; i < 120; i++)
                {
                    recorder.RecordFrame(16f + i % 5);
                }
                recorder.RecordSecond(Time.realtimeSinceStartup, 300f, 40f);
                recorder.Problems.Add("Exception", "InvalidOperationException: boom", "at X.Y ()\n", 2f);
                Log.Warn(LogCat.Gameplay, "something odd");

                string report = recorder.BuildReport(detailed: false);
                string[] lines = report.Split('\n');
                StringAssert.Contains(Application.version, lines[0]);
                StringAssert.Contains("dev abc1234 built 2026-11-18T03:00:00Z", lines[0]);
                StringAssert.Contains("(7)", lines[0]);

                int stats = report.IndexOf("stats play: 120 frames over 2.2 s played", StringComparison.Ordinal);
                int recent = report.IndexOf("stats last 60 s of play", StringComparison.Ordinal);
                int problems = report.IndexOf("problems: 1 distinct", StringComparison.Ordinal);
                int log = report.IndexOf("log: last 1 lines", StringComparison.Ordinal);
                Assert.That(stats, Is.GreaterThan(0), "session statistics");
                Assert.That(recent, Is.GreaterThan(stats), "then the last minute");
                Assert.That(problems, Is.GreaterThan(recent), "then the problems");
                Assert.That(log, Is.GreaterThan(problems), "then the log");
                StringAssert.Contains("memory MB", report);
                StringAssert.Contains("1x 2.0..2.0 s Exception: InvalidOperationException: boom", report);
                StringAssert.Contains(" W Gameplay something odd", report);
                StringAssert.DoesNotContain("detail:", report);

                StringAssert.Contains("detail: one line a second, last 1 s", recorder.BuildReport(detailed: true));
                UnityEngine.Object.DestroyImmediate(build);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Report_HasCpuAndGpuTimes_OrSaysTheyAreNotReported()
        {
            var go = new GameObject("Recorder");
            try
            {
                var recorder = go.AddComponent<DiagnosticsRecorder>();
                for (int i = 0; i < 60; i++)
                {
                    recorder.RecordFrame(16.7f, cpuMs: 0f, gpuMs: 0f);
                }
                string none = recorder.BuildReport(detailed: false);
                StringAssert.Contains("cpu ms        not reported by this device", none);
                StringAssert.Contains("gpu ms        not reported by this device", none);

                for (int i = 0; i < 60; i++)
                {
                    recorder.RecordFrame(16.7f, cpuMs: 6f, gpuMs: 9f);
                }
                Assert.AreEqual(60, recorder.CpuMs.Count, "only the frames with a time");
                Assert.AreEqual(9f, recorder.GpuMs.Quantile(0.5f), 0.5f);
                Assert.AreEqual(60, recorder.RecentGpuMs().Count, "the last minute too");
                string report = recorder.BuildReport(detailed: false);
                StringAssert.DoesNotContain("not reported", report);
                StringAssert.Contains("cpu ms", report);
                StringAssert.Contains("gpu ms", report);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Frames_Count_OnlyWhilePlayed_PastTheSettlingTime()
        {
            var go = new GameObject("Recorder");
            try
            {
                var recorder = go.AddComponent<DiagnosticsRecorder>();
                Assert.IsFalse(recorder.TakeFrame(400f, 5f), "the menu's load");

                recorder.SetPlaying(true, 10f);
                Assert.IsFalse(recorder.TakeFrame(300f, 10.5f, cpuMs: 1083257f, gpuMs: 0.2f), "the Game scene's load, settling");
                Assert.IsTrue(recorder.TakeFrame(16.7f, 10f + DiagnosticsRecorder.SettleSeconds, cpuMs: 15f, gpuMs: 12f), "settled");

                recorder.SetPlaying(false, 12f);
                Assert.IsFalse(recorder.TakeFrame(133f, 12.1f), "building the report on the pause screen");

                Assert.AreEqual(1, recorder.FrameMs.Count);
                Assert.AreEqual(15f, recorder.CpuMs.Max, "no timing from the load");
                Assert.AreEqual(12f, recorder.GpuMs.Min, "no timing from the load");
                Assert.AreEqual(0, recorder.SlowFrames, "loads and screens are not slow frames of play");
                Assert.AreEqual(0.0167, recorder.PlayedSeconds, 1e-4);
                Assert.AreEqual(0.533, recorder.NotPlayingSeconds, 1e-4);
                Assert.AreEqual(0.3, recorder.SettlingSeconds, 1e-4);
                StringAssert.Contains("left out 0.5 s not playing", recorder.BuildReport(detailed: false));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void LastMinute_IsOfPlay_NotOfTheTimeAway()
        {
            var go = new GameObject("Recorder");
            try
            {
                var recorder = go.AddComponent<DiagnosticsRecorder>();
                recorder.SetPlaying(true, 0f);
                for (int i = 0; i < 100; i++)
                {
                    recorder.TakeFrame(16.7f, DiagnosticsRecorder.SettleSeconds + i * 0.0167f);
                }
                recorder.SetPlaying(false, 10f);
                recorder.TakeFrame(600000f, 610f);

                Assert.AreEqual(100, recorder.RecentFrameMs().Count, "ten minutes paused leave the last minute of play in place");
                Assert.AreEqual(16.7f, recorder.RecentFrameMs().Max, 1e-3f);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Rows_KeepAValueWiderThanItsColumn_ApartFromTheOneBefore()
        {
            var go = new GameObject("Recorder");
            try
            {
                var recorder = go.AddComponent<DiagnosticsRecorder>();
                for (int i = 0; i < 99; i++)
                {
                    recorder.RecordFrame(16.8f, cpuMs: 18.8f);
                }
                recorder.RecordFrame(16.8f, cpuMs: 1083257f);

                foreach (string line in recorder.BuildReport(detailed: false).Split('\n'))
                {
                    if (line.StartsWith("cpu ms", StringComparison.Ordinal))
                    {
                        StringAssert.EndsWith(" 1083257.0", line);
                        Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(line, @"\.\d\d"), "two values joined: " + line);
                        return;
                    }
                }
                Assert.Fail("no cpu ms row");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
