namespace Game.Tests.PlayMode
{
    using System.Collections;
    using System.Reflection;
    using NUnit.Framework;
    using UnityEngine;
    using UnityEngine.SceneManagement;
    using UnityEngine.TestTools;
    using Game.Core;
    using Game.Gameplay;
    using Game.Gameplay.World;

    /// <summary>
    /// Ships other than the player's. <see cref="ShipRespawn"/> with a ship built in code: a copy is
    /// made at the template's place when it starts; once the copy sinks a whole new one comes after
    /// the delay, and not while the player's ship is within the clearance. The Game scene's circling
    /// brig keeps its circle for a minute without running aground while the player is far, and turns
    /// to fight a ship that comes near.
    /// </summary>
    public sealed class ShipsAtSeaTests
    {
        private const int GiantWorlds = 3;
        private const float GiantStep = 5f;
        private const float Delay = 0.5f;
        private const float Clearance = 300f;
        private const int WaitFrames = 900;
        private static readonly Vector3 Far = new Vector3(4000f, 0f, 4000f);

        // In the start clearing, 222 m from the brig's circle centre (70, -70), so at least 177 m from the brig, beyond its engage range.
        private static readonly Vector3 PlayerFarFromTheBrig = new Vector3(250f, 0f, -200f);
        private const float FightRange = 120f;
        private const int FightFrames = 1200;
        private const float HitAmount = 0.05f;
        // A decision every 0.1 s, so one in every third step of 1/30 s: two decisions fall within this.
        private const int DecisionFrames = 6;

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

        private static GameObject Template(SO_ShipType type)
        {
            var root = new GameObject("Template");
            root.SetActive(false);
            root.transform.position = Far;
            var hull = new GameObject("Hull");
            hull.transform.SetParent(root.transform, false);
            hull.layer = LayerMask.NameToLayer("Ship");
            BoxCollider box = hull.AddComponent<BoxCollider>();
            HullContact contact = root.AddComponent<HullContact>();
            contact.Configure(type, box, 1 << LayerMask.NameToLayer("Ship"), 0.5f);
            ShipDamage damage = root.AddComponent<ShipDamage>();
            damage.Configure(contact);
            return root;
        }

        [UnityTest]
        public IEnumerator Respawn_ASunkShip_ComesBackWholeAfterTheDelayWhenThePlayerIsClear()
        {
            var type = ScriptableObject.CreateInstance<SO_ShipType>();
            typeof(SO_ShipType).GetField("_sinkSeconds", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(type, 0.2f);
            GameObject template = Template(type);
            var player = new GameObject("Player").transform;
            player.position = Far + Vector3.right * 50f;
            var respawn = new GameObject("Respawn").AddComponent<ShipRespawn>();
            respawn.Configure(template, player, Delay, Clearance);
            yield return null;

            Assert.AreEqual(1, respawn.Made, "a ship made at the start");
            GameObject first = respawn.Current;
            Assert.IsTrue(first.activeSelf);
            Assert.AreEqual(Far, first.transform.position);

            first.GetComponent<ShipDamage>().Hit(first.transform.position, 1f);
            for (float t = 0f; t < 0.5f + 2f * Delay; t += Time.captureDeltaTime)
            {
                yield return null;
            }
            Assert.IsFalse(first.activeSelf, "sunk");
            Assert.AreEqual(1, respawn.Made, "not while the player is within the clearance");

            player.position = Far + Vector3.right * (Clearance + 10f);
            yield return null;
            yield return null;

            Assert.AreEqual(2, respawn.Made, "a new ship once the player is clear");
            Assert.AreEqual(1f, respawn.Current.GetComponent<ShipDamage>().Health, "whole");
            Assert.IsTrue(first == null, "the sunk ship removed");

            Object.Destroy(respawn.gameObject);
            Object.Destroy(player.gameObject);
            Object.Destroy(template);
            Object.Destroy(type);
        }

        [UnityTest]
        public IEnumerator GameScene_CirclingBrig_KeepsItsCircleWithoutRunningAground()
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

            CircleHelm helm = Object.FindAnyObjectByType<CircleHelm>();
            Assert.IsNotNull(helm, "the Game scene has a ship sailing a circle");
            Transform brig = helm.transform;
            LearnedHelm learned = brig.GetComponent<LearnedHelm>();
            Assert.IsNotNull(learned, "with a learned helm beside the circle");
            Assert.IsTrue(learned.Ready, "which has read its weights");
            GameManager.Instance.PlayerShip.Teleport(PlayerFarFromTheBrig, 0f);
            yield return null;
            float sailed = 0f;
            Vector3 last = brig.position;
            float worst = 0f;
            for (float t = 0f; t < 60f; t += Time.captureDeltaTime)
            {
                yield return null;
                sailed += Vector3.Distance(brig.position, last);
                last = brig.position;
                if (t > 20f)
                {
                    Vector3 from = brig.position - helm.Centre;
                    worst = Mathf.Max(worst, Mathf.Abs(new Vector2(from.x, from.z).magnitude - helm.Radius));
                }
            }

            Assert.That(worst, Is.LessThan(6f), "on its circle after the first lap's approach");
            Assert.That(sailed, Is.GreaterThan(150f), "still sailing: it did not run aground");
            Assert.IsFalse(learned.Engaged, "the player is far, so the circle kept the helm");
            Assert.IsTrue(helm.enabled);
        }

        [UnityTest]
        public IEnumerator GameScene_CirclingBrig_TurnsToFightAShipThatComesNear_AndFires()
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

            CircleHelm circle = Object.FindAnyObjectByType<CircleHelm>();
            Assert.IsNotNull(circle, "the Game scene has a ship sailing a circle");
            LearnedHelm learned = circle.GetComponent<LearnedHelm>();
            Broadside guns = circle.GetComponent<Broadside>();
            Assert.IsNotNull(learned, "with a learned helm beside the circle");
            GameManager.Instance.PlayerShip.Teleport(PlayerFarFromTheBrig, 0f);
            for (int i = 0; i < DecisionFrames; i++)
            {
                yield return null;
            }
            Assert.IsFalse(learned.Engaged, "idle while the player is far");
            Assert.IsTrue(circle.enabled);

            // The player's sloop 120 m from the brig, toward the start, which is open water in every world.
            Vector3 toStart = -circle.transform.position;
            toStart.y = 0f;
            ShipController player = GameManager.Instance.PlayerShip;
            player.Teleport(circle.transform.position + toStart.normalized * FightRange, 0f);
            int volleys = 0;
            guns.VolleyFired += _ => volleys++;
            for (int i = 0; i < FightFrames && volleys == 0; i++)
            {
                yield return null;
            }

            Assert.IsTrue(learned.Engaged, "the brig took the helm from its circle");
            Assert.IsFalse(circle.enabled, "the circle is off while it fights");
            Assert.That(volleys, Is.GreaterThan(0), "and fired a volley at the sloop");
        }

        [UnityTest]
        public IEnumerator GameScene_CirclingBrig_TurnsToFightAfterAHitFromFarther_OnlyWhileItsHelmIsOn()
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

            // The brig in the scene is the copy ShipRespawn made of its template: it must hear its hull's hits.
            CircleHelm circle = Object.FindAnyObjectByType<CircleHelm>();
            LearnedHelm learned = circle.GetComponent<LearnedHelm>();
            ShipDamage damage = circle.GetComponent<ShipDamage>();
            GameManager.Instance.PlayerShip.Teleport(PlayerFarFromTheBrig, 0f);
            for (int i = 0; i < DecisionFrames; i++)
            {
                yield return null;
            }
            Assert.IsFalse(learned.Engaged, "idle while the player is far");

            learned.enabled = false;
            damage.Hit(circle.transform.position, HitAmount);
            learned.enabled = true;
            for (int i = 0; i < DecisionFrames; i++)
            {
                yield return null;
            }
            Assert.IsFalse(learned.Engaged, "a hit while its helm was off is not heard");

            damage.Hit(circle.transform.position, HitAmount);
            for (int i = 0; i < DecisionFrames; i++)
            {
                yield return null;
            }
            Assert.IsTrue(learned.Engaged, "a hit with the player within its search radius takes the helm");
            Assert.IsFalse(circle.enabled);
        }

        [UnityTest]
        public IEnumerator GameScene_AnchoredGiant_LiesInWaterDeeperThanItsDraft_InEveryWorld()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
            yield return WaitForState(GameState.Menu);
            GameManager gm = GameManager.Instance;
            for (int world = 0; world < GiantWorlds; world++)
            {
                var start = gm.StartNewGameAsync();
                while (!start.IsCompleted)
                {
                    yield return null;
                }
                yield return WaitForState(GameState.Playing);
                yield return null;

                HullContact giant = System.Array.Find(Object.FindObjectsByType<HullContact>(FindObjectsInactive.Exclude),
                    c => c.Type != null && c.Type.name == "SO_Ship_Giant");
                Assert.IsNotNull(giant, "a giant at anchor in the Game scene");
                WorldGenerator ground = Object.FindAnyObjectByType<WorldStreamer>().World;
                SO_ShipType type = giant.Type;
                for (float along = -type.HalfLength; along <= type.HalfLength; along += GiantStep)
                {
                    foreach (float across in new[] { -type.HalfBeam, 0f, type.HalfBeam })
                    {
                        Vector3 point = giant.transform.TransformPoint(new Vector3(across, 0f, along));
                        Assert.Less(ground.HeightAt(point.x, point.z), -type.Draft, $"water under the giant at {point} in world {ground.Seed}");
                    }
                }

                var back = gm.ReturnToMenuAsync();
                while (!back.IsCompleted)
                {
                    yield return null;
                }
                yield return WaitForState(GameState.Menu);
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
