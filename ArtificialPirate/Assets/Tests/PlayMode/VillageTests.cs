namespace Game.Tests.PlayMode
{
    using System.Collections;
    using NUnit.Framework;
    using UnityEngine;
    using UnityEngine.SceneManagement;
    using UnityEngine.TestTools;
    using Game.Core;
    using Game.Gameplay;
    using Game.Gameplay.World;

    /// <summary>
    /// The fixed settled island near the start in the Game scene is built with its village and
    /// pier, at the pier's root on the waterline, and with its fort, whole, which fires at the
    /// player's ship brought within its range and is silent while it is beyond.
    /// </summary>
    public sealed class VillageTests
    {
        private const int WaitFrames = 900;
        private const float Tolerance = 1e-3f;
        private const float WithinRange = 70f; // out along the fort's facing, well inside its 120 m
        private const float BeyondRange = 170f;
        private const float FortReach = 30f; // a ball launched this near the fort's origin is one of its own
        private const float FireSeconds = 6f;
        private const float QuietSeconds = 6f;
        private const float AbeamDeg = 90f;

        [SetUp]
        public void SetUp()
        {
            Time.captureDeltaTime = 1f / 30f;
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
        }

        [UnityTearDown]
        public IEnumerator UnityTearDown() => PlayModeTestReset.DestroyPersistentGameManager();

        [UnityTest]
        public IEnumerator FixedVillage_IsBuiltNearTheStart()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
            yield return WaitForState(GameState.Menu);
            var start = GameManager.Instance.StartNewGameAsync();
            while (!start.IsCompleted)
            {
                yield return null;
            }
            yield return WaitForState(GameState.Playing);

            WorldStreamer streamer = Object.FindAnyObjectByType<WorldStreamer>();
            IslandSite site = streamer.World.FixedSettled;
            string name = $"Village {site.Cell}";
            Transform village = null;
            for (int i = 0; i < WaitFrames && village == null; i++)
            {
                yield return null;
                village = streamer.transform.Find(name);
            }

            Assert.IsNotNull(village, "the fixed settled island's village is built");
            Assert.IsTrue(village.gameObject.activeInHierarchy);
            Assert.That(village.position.x, Is.EqualTo(site.Settlement.Root.x).Within(Tolerance));
            Assert.That(village.position.z, Is.EqualTo(site.Settlement.Root.y).Within(Tolerance));
            Assert.IsTrue(village.Find("Pier").gameObject.activeSelf, "with its pier");
        }

        [UnityTest]
        public IEnumerator FixedVillagesFort_IsWhole_FiresAtThePlayerInRange_AndIsSilentBeyond()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
            yield return WaitForState(GameState.Menu);
            var start = GameManager.Instance.StartNewGameAsync();
            while (!start.IsCompleted)
            {
                yield return null;
            }
            yield return WaitForState(GameState.Playing);

            WorldStreamer streamer = Object.FindAnyObjectByType<WorldStreamer>();
            IslandSite site = streamer.World.FixedSettled;
            Fort fort = null;
            for (int i = 0; i < WaitFrames && fort == null; i++)
            {
                yield return null;
                fort = streamer.FortOf(site.Cell);
            }

            Assert.IsNotNull(fort, "the fixed settled island's fort is built");
            Assert.IsTrue(fort.gameObject.activeInHierarchy);
            Assert.That(fort.transform.position.x, Is.EqualTo(site.Settlement.FortPoint.x).Within(Tolerance));
            Assert.That(fort.transform.position.z, Is.EqualTo(site.Settlement.FortPoint.y).Within(Tolerance));
            Assert.AreEqual(1f, fort.Health, "whole");
            Assert.IsFalse(fort.Silenced);

            Vector3 at = fort.transform.position;
            int fired = 0;
            void Count(Vector3 muzzle, Vector3 velocity)
            {
                if (Vector3.Distance(muzzle, at) < FortReach)
                {
                    fired++;
                }
            }

            Cannonballs balls = Object.FindAnyObjectByType<Cannonballs>();
            balls.Launched += Count;
            try
            {
                yield return Wait(QuietSeconds);
                Assert.AreEqual(0, fired, "silent while the player is at the start");

                ShipController player = GameManager.Instance.PlayerShip;
                float yaw = fort.transform.eulerAngles.y + AbeamDeg;
                player.Teleport(at + fort.transform.forward * WithinRange, yaw);
                for (float t = 0f; t < FireSeconds && fired == 0; t += Time.captureDeltaTime)
                {
                    yield return null;
                }
                Assert.That(fired, Is.GreaterThan(0), "the fort fires at the player within its range");
                Assert.IsNotNull(fort.Target, "with the player as its target");

                player.Teleport(at + fort.transform.forward * BeyondRange, yaw);
                yield return null;
                yield return null;
                int before = fired;
                yield return Wait(QuietSeconds);
                Assert.AreEqual(before, fired, "silent beyond its range");
                Assert.IsNull(fort.Target);
            }
            finally
            {
                balls.Launched -= Count;
            }
        }

        private static IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.captureDeltaTime)
            {
                yield return null;
            }
        }

        private static IEnumerator WaitForState(GameState state)
        {
            for (int i = 0; i < WaitFrames && (GameManager.Instance == null || GameManager.Instance.CurrentState != state); i++)
            {
                yield return null;
            }
            Assert.AreEqual(state, GameManager.Instance.CurrentState);
        }
    }
}
