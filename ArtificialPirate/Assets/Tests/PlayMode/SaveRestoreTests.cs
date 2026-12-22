// PlayMode test: save → reload scene → Continue restores ship position.
//
// Flow:
//   1. Boot → Menu → StartNewGameAsync → Playing          (save deleted by StartNewGame)
//   2. Teleport ship to a known far-away position
//   3. ReturnToMenuAsync                                   (PersistCurrentState runs first,
//                                                          before Game scene unloads)
//   4. ContinueAsync → Game scene reloaded fresh
//   5. GameSceneWiring.Start() → RegisterShip() reads save → Teleport(savedPos, savedYaw)
//   6. Assert new ship instance is at the saved position
//
// The test writes a real save file to Application.persistentDataPath.
// Each run starts with StartNewGameAsync which deletes any prior save,
// so runs are isolated from each other.
//
// Run via Window > General > Test Runner > PlayMode.
namespace Game.Tests.PlayMode
{
    using System.Collections;
    using NUnit.Framework;
    using UnityEngine;
    using UnityEngine.SceneManagement;
    using UnityEngine.TestTools;
    using Game.Core;
    using Game.Gameplay;
    using Game.Gameplay.Sky;
    using Game.Gameplay.World;
    using Game.UI;

    /// <summary>
    /// PlayMode test verifying that the save-and-restore cycle correctly
    /// persists and rehydrates the ship's world position and yaw.
    /// </summary>
    public sealed class SaveRestoreTests
    {
        private const int   WaitFrames  = 900;
        private const float PosEpsilon  = 0.1f;
        private const float YawEpsilon  = 0.1f;

        /// <summary>
        /// Far-from-origin position used as the canonical "saved" location.
        /// The integer values round-trip through JSON without floating-point error.
        /// </summary>
        private static readonly Vector3 SavedPos = new Vector3(100f, 0f, 100f);
        private const float SavedYaw = 90f;

        // ------------------------------------------------------------------ setup / teardown

        [SetUp]
        public void SetUp()
        {
            Time.captureDeltaTime = 0.016f;
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
        }

        /// <summary>Destroys the DontDestroyOnLoad GameManager so the next test boots fresh.</summary>
        [UnityTearDown]
        public IEnumerator UnityTearDown() => PlayModeTestReset.DestroyPersistentGameManager();

        // ------------------------------------------------------------------ test

        /// <summary>
        /// Teleports the ship to a known position, returns to Menu (which triggers a save),
        /// then continues (which reloads the Game scene and restores the position from save).
        /// Asserts the freshly loaded ship is within <see cref="PosEpsilon"/> metres of the
        /// saved location and within <see cref="YawEpsilon"/> degrees of the saved yaw.
        /// </summary>
        [UnityTest]
        public IEnumerator SaveReloadContinue_RestoresShipPosition()
        {
            // ---- Arrange: boot to Playing (StartNewGameAsync deletes any prior save) ---- //

            yield return SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
            yield return WaitForState(GameState.Menu);

            var startTask = GameManager.Instance.StartNewGameAsync();
            while (!startTask.IsCompleted)
                yield return null;

            yield return WaitForState(GameState.Playing);

            // One frame so that GameSceneWiring.Start() runs and RegisterShip() wires
            // _activeShip into GameManager before we move it.
            yield return null;

            ShipController ship = GameManager.Instance.PlayerShip;
            Assert.IsNotNull(ship, "The Game scene registers the player's ship");

            // ---- Act: teleport to known position then return to Menu (triggers save) ---- //

            ship.Teleport(SavedPos, SavedYaw);

            var returnTask = GameManager.Instance.ReturnToMenuAsync();
            while (!returnTask.IsCompleted)
                yield return null;

            yield return WaitForState(GameState.Menu);
            Assert.IsTrue(GameManager.Instance.SaveSystem.HasSave,
                "A save file must exist after ReturnToMenuAsync");

            // ---- Act: Continue → Game scene reloaded → RegisterShip restores position ---- //

            var continueTask = GameManager.Instance.ContinueAsync();
            while (!continueTask.IsCompleted)
                yield return null;

            yield return WaitForState(GameState.Playing);

            // One frame so that GameSceneWiring.Start() runs and RegisterShip() teleports
            // the freshly spawned ship to the saved coordinates.
            yield return null;

            // ---- Assert ---- //

            ShipController restored = GameManager.Instance.PlayerShip;
            Assert.IsNotNull(restored, "The Game scene registers the player's ship after the reload");

            float posDelta = Vector3.Distance(restored.transform.position, SavedPos);
            float yawDelta = Mathf.Abs(Mathf.DeltaAngle(restored.transform.eulerAngles.y, SavedYaw));

            Assert.That(posDelta, Is.LessThan(PosEpsilon),
                $"Ship position must be restored to {SavedPos} (actual={restored.transform.position}, delta={posDelta:F4} m)");
            Assert.That(yawDelta, Is.LessThan(YawEpsilon),
                $"Ship yaw must be restored to {SavedYaw} deg (actual={restored.transform.eulerAngles.y:F4}, delta={yawDelta:F4} deg)");
        }

        /// <summary>
        /// A new game begins a world of a random seed; the save keeps the seed and the cells
        /// explored, and Continue begins the same world with them.
        /// </summary>
        [UnityTest]
        public IEnumerator SaveReloadContinue_RestoresTheWorld()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
            yield return WaitForState(GameState.Menu);

            var startTask = GameManager.Instance.StartNewGameAsync();
            while (!startTask.IsCompleted)
                yield return null;
            yield return WaitForState(GameState.Playing);
            yield return null;

            WorldStreamer world = Object.FindAnyObjectByType<WorldStreamer>();
            Assert.IsNotNull(world, "The Game scene has a world");
            int seed = world.World.Seed;
            Assert.AreNotEqual(0, seed, "A new game picks a seed");

            ShipController ship = GameManager.Instance.PlayerShip;
            ship.Teleport(SavedPos * 9f, SavedYaw); // two cells away: more cells explored
            yield return null;
            int explored = world.Explored.Count;
            Assert.That(explored, Is.GreaterThan(9), "The cells around the start and around the new place");

            var returnTask = GameManager.Instance.ReturnToMenuAsync();
            while (!returnTask.IsCompleted)
                yield return null;
            yield return WaitForState(GameState.Menu);

            var continueTask = GameManager.Instance.ContinueAsync();
            while (!continueTask.IsCompleted)
                yield return null;
            yield return WaitForState(GameState.Playing);
            yield return null;

            WorldStreamer restored = Object.FindAnyObjectByType<WorldStreamer>();
            Assert.AreEqual(seed, restored.World.Seed, "The same world");
            Assert.AreEqual(explored, restored.Explored.Count, "The same cells explored");
        }

        /// <summary>
        /// A damaged hull is saved on return to the menu, and Continue brings back its health,
        /// its hits, its broken mast and the hull bar showing them.
        /// </summary>
        [UnityTest]
        public IEnumerator SaveReloadContinue_RestoresTheDamage()
        {
            const float Damage = 0.4f;

            yield return SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
            yield return WaitForState(GameState.Menu);

            var startTask = GameManager.Instance.StartNewGameAsync();
            while (!startTask.IsCompleted)
                yield return null;
            yield return WaitForState(GameState.Playing);
            yield return null;

            ShipController ship = GameManager.Instance.PlayerShip;
            ship.Damage.Hit(ship.transform.position + ship.transform.right, Damage);
            float listDeg = ship.Damage.ListDeg;
            ship.GetComponent<ShipMasts>().Break(0, 1f);

            var returnTask = GameManager.Instance.ReturnToMenuAsync();
            while (!returnTask.IsCompleted)
                yield return null;
            yield return WaitForState(GameState.Menu);

            var continueTask = GameManager.Instance.ContinueAsync();
            while (!continueTask.IsCompleted)
                yield return null;
            yield return WaitForState(GameState.Playing);
            yield return null;

            ShipDamage restored = GameManager.Instance.PlayerShip.Damage;
            Assert.AreEqual(1f - Damage, restored.Health, 1e-4f, "The same health");
            Assert.AreEqual(1, restored.HitCount, "The hit kept");
            Assert.AreEqual(listDeg, restored.ListDeg, 1e-4f, "The same list");
            ShipMasts masts = restored.GetComponent<ShipMasts>();
            Assert.IsTrue(masts.IsBroken(0), "The mast still down");
            Assert.AreEqual(masts.Count, masts.Lost);

            HullBar bar = Object.FindAnyObjectByType<HullBar>();
            Assert.IsNotNull(bar, "The HUD has a hull bar");
            var fill = (RectTransform)bar.transform.Find("Fill");
            Assert.AreEqual(1f - Damage, fill.anchorMax.x, 1e-4f, "The bar shows it");
        }

        /// <summary>The time of day is saved as the clock has it, not as a setting holds it, and Continue goes on from there.</summary>
        [UnityTest]
        public IEnumerator SaveReloadContinue_RestoresTheTimeOfDay()
        {
            const float Evening = 0.55f;

            yield return SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
            yield return WaitForState(GameState.Menu);

            var startTask = GameManager.Instance.StartNewGameAsync();
            while (!startTask.IsCompleted)
                yield return null;
            yield return WaitForState(GameState.Playing);
            yield return null;

            TimeOfDay day = Object.FindAnyObjectByType<TimeOfDay>();
            Assert.Less(day.Clock, 0.05f, "A new game starts in the morning");
            day.SetClock(Evening);
            day.Pin(0.1f);

            var returnTask = GameManager.Instance.ReturnToMenuAsync();
            while (!returnTask.IsCompleted)
                yield return null;
            yield return WaitForState(GameState.Menu);

            var continueTask = GameManager.Instance.ContinueAsync();
            while (!continueTask.IsCompleted)
                yield return null;
            yield return WaitForState(GameState.Playing);
            yield return null;

            Assert.AreEqual(Evening, Object.FindAnyObjectByType<TimeOfDay>().Now, 0.01f, "The same time of day");
        }

        // ------------------------------------------------------------------ helpers

        private static IEnumerator WaitForState(GameState target)
        {
            for (int frame = 0; frame < WaitFrames; frame++)
            {
                if (GameManager.Instance != null
                    && GameManager.Instance.CurrentState == target)
                    yield break;

                yield return null;
            }

            string actual = GameManager.Instance?.CurrentState.ToString()
                ?? "null (no GameManager instance)";
            Assert.Fail(
                $"Timed out waiting for GameState.{target} after {WaitFrames} frames. "
                + $"Actual state: {actual}");
        }
    }
}
