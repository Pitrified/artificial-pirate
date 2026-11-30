namespace Game.Tests.PlayMode
{
    using System.Collections;
    using NUnit.Framework;
    using UnityEngine;
    using UnityEngine.SceneManagement;
    using UnityEngine.TestTools;
    using Game.Core;
    using Game.Gameplay.World;
    using Game.UI;

    /// <summary>
    /// The ships on the maps in the Game scene: the minimap shows the anchored brig near the start as
    /// an enemy's icon, and the full map both brigs and the giant beside the player's ship.
    /// The fixed village and its fort show on the minimap once their cell is explored.
    /// </summary>
    public sealed class MapIconsTests
    {
        private const int WaitFrames = 900;

        [UnityTearDown]
        public IEnumerator UnityTearDown() => PlayModeTestReset.DestroyPersistentGameManager();

        [UnityTest]
        public IEnumerator Maps_ShowTheOtherShips()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
            yield return WaitForState(GameState.Menu);
            var start = GameManager.Instance.StartNewGameAsync();
            while (!start.IsCompleted)
            {
                yield return null;
            }
            yield return WaitForState(GameState.Playing);
            yield return null;
            yield return null;

            Minimap minimap = Object.FindAnyObjectByType<Minimap>();
            Assert.That(minimap.OthersShowing, Is.GreaterThanOrEqualTo(1), "the anchored brig on the minimap");
            Color tint = minimap.OtherIcon(0).color;
            Assert.That(tint.r, Is.GreaterThan(tint.g), "an enemy's red");

            int villages = 0;
            WorldMap map = Object.FindAnyObjectByType<WorldMap>();
            Vector3 at = GameManager.Instance.PlayerShip.transform.position;
            map.ComposeExplored(map.World.CellAt(at.x, at.z), out Rect area);
            foreach (CellCoord cell in map.Explored.Cells)
            {
                if (map.World.TryGetIsland(cell, out IslandSite site) && site.Settlement.Settled && area.Contains(site.Centre))
                {
                    villages += site.Settlement.HasFort && area.Contains(site.Settlement.FortPoint) ? 2 : 1;
                }
            }
            GameManager.Instance.OpenMap(Object.FindAnyObjectByType<WorldMap>(), GameManager.Instance.PlayerShip.transform);
            UISystem ui = Object.FindAnyObjectByType<UISystem>();
            Assert.AreEqual(3, ui.Map.OthersShowing - villages, "both brigs and the giant on the full map, beside the villages and their forts");
        }

        [UnityTest]
        public IEnumerator Minimap_ShowsTheFixedVillageAndItsFort_OnceItsCellIsExplored()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
            yield return WaitForState(GameState.Menu);
            var start = GameManager.Instance.StartNewGameAsync();
            while (!start.IsCompleted)
            {
                yield return null;
            }
            yield return WaitForState(GameState.Playing);
            yield return null;

            Minimap minimap = Object.FindAnyObjectByType<Minimap>();
            WorldMap map = Object.FindAnyObjectByType<WorldMap>();
            IslandSite site = map.World.FixedSettled;
            Transform ship = GameManager.Instance.PlayerShip.transform;
            Vector3 home = ship.position;

            // The village is put in the window by moving the ship beside it, and its cell is explored or not by hand.
            ship.position = new Vector3(site.Centre.x, home.y, site.Centre.y);
            map.Explored.Clear();
            minimap.Tick();
            Assert.AreEqual(0, minimap.VillagesShowing, "not before its cell is explored");
            Assert.AreEqual(0, minimap.FortsShowing, "no fort before its cell is explored");

            map.Explored.Add(site.Cell);
            minimap.Tick();
            Assert.AreEqual(1, minimap.VillagesShowing, "once its cell is explored");
            Assert.AreSame(map.Style.VillageIcon, minimap.VillageIcon(0).texture);
            Assert.IsNotNull(minimap.VillageIcon(0).texture);
            Assert.IsTrue(site.Settlement.HasFort, "the fixed village has a fort");
            Assert.AreEqual(1, minimap.FortsShowing, "its fort once its cell is explored");
            Assert.AreSame(map.Style.FortIcon, minimap.FortIcon(0).texture);
            Assert.IsNotNull(minimap.FortIcon(0).texture);
            ship.position = home;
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
