namespace Game.Tests.PlayMode
{
    using System.Collections;
    using NUnit.Framework;
    using UnityEngine;
    using UnityEngine.SceneManagement;
    using UnityEngine.TestTools;
    using Game.Core;
    using Game.Gameplay.World;

    /// <summary>
    /// The fixed settled island near the start in the Game scene is built with its village and
    /// pier, at the pier's root on the waterline.
    /// </summary>
    public sealed class VillageTests
    {
        private const int WaitFrames = 900;
        private const float Tolerance = 1e-3f;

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
