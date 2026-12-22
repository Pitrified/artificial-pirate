namespace Game.Gameplay
{
    using UnityEngine;
    using Game.Gameplay.World;
    using Game.Systems;

    /// <summary>
    /// Sails its ship as the captain trained in the simulator (Tools/sim): at each
    /// decision, every <see cref="MlpPolicy.DecisionSeconds"/> of game time, it observes its own ship and
    /// the nearest afloat ship of another side, of any type, the land round it and the nearest fort of its own
    /// side, runs the network, and holds the throttle and steering it gives through
    /// <see cref="ShipController.SetInput"/> until the next. The observation is the simulator's
    /// (Tools/sim/sim/env.py, <c>OBSERVATION</c>): eight land rays, as Tools/sim/sim/terrain.py's
    /// <c>land_rays</c> samples them on the world's ground (<see cref="UseGround"/>; with none the sea is
    /// open), and the fort. With no enemy ship within its search radius it holds throttle 0 and the rudder
    /// amidships. A sinking ship no longer answers its helm.
    /// With a <see cref="CircleHelm"/> beside it, the ship sails that circle until an enemy comes within
    /// <c>_engageRange</c> or a hit lands with an enemy within the search radius; the helm then takes over, and
    /// gives the ship back to the circle after <c>_leaveSeconds</c> with no enemy within <c>_leaveRange</c>.
    /// With none it is always engaged. See docs/systems/combat.md.
    /// </summary>
    public sealed class LearnedHelm : MonoBehaviour
    {
        /// <summary>How many numbers it observes.</summary>
        internal const int ObservationSize = 26;

        /// <summary>The land rays: the first along the bow, then every 360 / LandRays degrees clockwise.</summary>
        internal const int LandRays = 8;

        /// <summary>How far a land ray reaches (m), and the gap between its samples (m); the simulator's.</summary>
        internal const float LandRayMetres = 120f;
        internal const float LandRayStepMetres = 4f;

        /// <summary>How far it sees a fort (m), to the fort's root; the simulator's FORT_SEE_M.</summary>
        internal const float FortSeeMetres = 240f;

        private const int ActionSize = 2;
        private const int MaxFound = 16;
        private const int FightSize = 14;
        private const int LandFirst = FightSize;
        private const int FortFirst = LandFirst + LandRays;
        private const int LandSamples = (int)(LandRayMetres / LandRayStepMetres);
        private const string FortLayerName = "Fort";

        // A fort's body lies behind its root, so its collider can reach a sphere that its root is outside of.
        private const float FortBodyMarginMetres = 30f;

        // A decision falls due within this of its time, so steps of 1/30 s, summed in floats, make one every third step.
        private const float DueSlackSeconds = 1e-4f;

        /// <summary>The observation in order, as the simulator names it; the weights file must list the same.</summary>
        internal static readonly string[] ObservationNames =
        {
            "speed", "steering", "health",
            "starboard_reload", "starboard_firing", "port_reload", "port_firing",
            "enemy_range", "enemy_bearing_sin", "enemy_bearing_cos", "enemy_heading_sin", "enemy_heading_cos",
            "enemy_speed", "enemy_health",
            "land_0", "land_1", "land_2", "land_3", "land_4", "land_5", "land_6", "land_7",
            "fort_range", "fort_bearing_sin", "fort_bearing_cos", "fort_seen",
        };

        [SerializeField] private ShipController _ship;

        [Tooltip("The ship's guns: its side, the gunnery it observes by, and the reloads it observes.")]
        [SerializeField] private Broadside _guns;

        [Tooltip("The exported policy, the simulator's JSON (Tools/sim/weights).")]
        [SerializeField] private TextAsset _weights;

        [Tooltip("How far it looks for a ship to fight (m); the simulator sees the nearest at any range.")]
        [SerializeField] private float _searchRadius = 400f;

        [Tooltip("With a CircleHelm beside it: an enemy this near (m) takes the helm from the circle.")]
        [SerializeField] private float _engageRange = 150f;

        [Tooltip("With a CircleHelm beside it: the helm is given back to the circle after this long (s) with no enemy within the leave range.")]
        [SerializeField] private float _leaveSeconds = 10f;

        [Tooltip("With a CircleHelm beside it: an enemy within this (m) keeps the helm engaged.")]
        [SerializeField] private float _leaveRange = 300f;

        private readonly Collider[] _found = new Collider[MaxFound];
        private readonly float[] _observation = new float[ObservationSize];
        private readonly float[] _action = new float[ActionSize];
        private MlpPolicy _policy;
        private WorldGenerator _ground;
        private int _fortMask;
        private float _untilDecision;
        private Broadside _enemy;
        private ShipController _enemyShip;
        private float _enemyDistance;
        private CircleHelm _circle;
        private ShipDamage _damage;
        private bool _circleResolved;
        private bool _engaged;
        private bool _struck;
        private float _sinceEnemyNear;

        /// <summary>The ship it last observed, or null when it saw none.</summary>
        public Broadside Enemy => _enemy;

        /// <summary>The throttle it holds, -1 to 1.</summary>
        public float Throttle => _action[0];

        /// <summary>The steering it holds, -1 to 1.</summary>
        public float Steering => _action[1];

        /// <summary>The last observation, scaled, in <see cref="ObservationNames"/> order (tests).</summary>
        internal float[] Observation => _observation;

        /// <summary>Whether its weights were read; without them it does not steer.</summary>
        internal bool Ready => _policy != null;

        /// <summary>Whether it has the helm: always, with no <see cref="CircleHelm"/> beside it; otherwise from the engagement to the hand-back.</summary>
        public bool Engaged => _engaged;

        private void Awake()
        {
            Load();
        }

        // A ship made by ShipRespawn is copied inactive and switched on after it, so this runs on each copy.
        private void OnEnable()
        {
            Subscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void Subscribe()
        {
            Unsubscribe();
            _damage = GetComponent<ShipDamage>();
            if (_damage != null)
            {
                _damage.Damaged += OnDamaged;
            }
        }

        private void Unsubscribe()
        {
            if (_damage != null)
            {
                _damage.Damaged -= OnDamaged;
                _damage = null;
            }
        }

        private void OnDamaged(Vector3 point, float amount)
        {
            _struck = true;
        }

        /// <summary>Sets the ship, its guns and the weights in code (tests).</summary>
        internal void Configure(ShipController ship, Broadside guns, TextAsset weights, float searchRadius)
        {
            _ship = ship;
            _guns = guns;
            _weights = weights;
            _searchRadius = searchRadius;
            Load();
            if (isActiveAndEnabled)
            {
                Subscribe();
            }
        }

        /// <summary>The world whose ground the land rays read; none, and the sea is open to the horizon.</summary>
        public void UseGround(WorldGenerator ground)
        {
            _ground = ground;
        }

        private void Load()
        {
            _policy = null;
            _fortMask = LayerMask.GetMask(FortLayerName);
            _untilDecision = 0f;
            _circleResolved = false;
            if (_weights == null)
            {
                return;
            }
            if (!MlpPolicy.TryParse(_weights.text, out MlpPolicy policy, out string error))
            {
                Log.Error(LogCat.Gameplay, "LearnedHelm: {0} is not a policy: {1}", _weights.name, error);
                return;
            }
            if (policy.Inputs != ObservationSize || policy.Outputs != ActionSize)
            {
                Log.Error(LogCat.Gameplay, "LearnedHelm: {0} takes {1} inputs to {2} outputs, not {3} to {4}",
                    _weights.name, policy.Inputs, policy.Outputs, ObservationSize, ActionSize);
                return;
            }
            for (int i = 0; i < ObservationSize; i++)
            {
                if (policy.ObservationName(i) != ObservationNames[i])
                {
                    Log.Error(LogCat.Gameplay, "LearnedHelm: {0} observes {1} at {2}, not {3}",
                        _weights.name, policy.ObservationName(i), i, ObservationNames[i]);
                    return;
                }
            }
            _policy = policy;
        }

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        /// <summary>One step of <paramref name="dt"/> seconds: a decision when one is due. Exposed internally for tests.</summary>
        internal void Tick(float dt)
        {
            if (_policy == null || _ship == null || _guns == null)
            {
                return;
            }
            _sinceEnemyNear += dt;
            _untilDecision -= dt;
            if (_untilDecision > DueSlackSeconds)
            {
                return;
            }
            // A step longer than a decision drops the ones it missed rather than catching up on them.
            _untilDecision = Mathf.Max(_untilDecision + _policy.DecisionSeconds, 0f);
            Decide();
        }

        /// <summary>
        /// One decision. Idle (a <see cref="CircleHelm"/> sails the ship) it only looks for an enemy; engaged it
        /// observes, runs the network and sets the helm. Exposed internally for tests.
        /// </summary>
        internal void Decide()
        {
            if (!_guns.Afloat || _guns.Gunnery == null || _ship.Type == null)
            {
                return;
            }
            ResolveCircle();
            bool struck = _struck;
            _struck = false;
            bool found = FindEnemy();
            if (_circle != null)
            {
                if (!_engaged)
                {
                    if (!found || (_enemyDistance > _engageRange && !struck))
                    {
                        return;
                    }
                    Engage();
                }
                else if (found && _enemyDistance <= _leaveRange)
                {
                    _sinceEnemyNear = 0f;
                }
                else if (_sinceEnemyNear >= _leaveSeconds)
                {
                    HandBack();
                    return;
                }
            }
            if (found)
            {
                Observe();
                _policy.Act(_observation, _action);
            }
            else
            {
                _action[0] = 0f;
                _action[1] = 0f;
            }
            _ship.SetInput(_action[0], _action[1]);
        }

        // Looked up at the first decision, not at Awake: a circle removed in the same frame the helm is added is gone by then.
        private void ResolveCircle()
        {
            if (_circleResolved)
            {
                return;
            }
            _circleResolved = true;
            _circle = GetComponent<CircleHelm>();
            _engaged = _circle == null;
            if (_circle != null)
            {
                _circle.enabled = true;
            }
        }

        private void Engage()
        {
            _engaged = true;
            _sinceEnemyNear = 0f;
            _circle.enabled = false;
        }

        // The circle steers the ship back onto its circle from wherever it is, as after a push.
        private void HandBack()
        {
            _engaged = false;
            _action[0] = 0f;
            _action[1] = 0f;
            _circle.enabled = true;
        }

        /// <summary>The nearest afloat ship of another side within the search radius, as the simulator's nearest enemy; false when none.</summary>
        internal bool FindEnemy()
        {
            _enemy = null;
            _enemyShip = null;
            Vector3 position = _ship.transform.position;
            float best = float.MaxValue;
            int count = Physics.OverlapSphereNonAlloc(position, _searchRadius, _found, _guns.Targets, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Broadside other = _found[i].GetComponentInParent<Broadside>();
                if (other == null || other == _guns || other.Side == _guns.Side || !other.Afloat
                    || !other.TryGetComponent(out ShipController ship) || ship.Type == null)
                {
                    continue;
                }
                float distance = Broadside.Flat(other.transform.position - position).sqrMagnitude;
                if (distance < best)
                {
                    best = distance;
                    _enemy = other;
                    _enemyShip = ship;
                }
            }
            _enemyDistance = Mathf.Sqrt(best);
            return _enemy != null;
        }

        /// <summary>
        /// The observation of <see cref="Enemy"/>, as Tools/sim/sim/env.py's <c>observe_ship</c>: angles in the
        /// ship's frame, clockwise from above as Unity's yaw (a bearing with a positive sine is to starboard).
        /// </summary>
        internal void Observe()
        {
            Transform own = _ship.transform;
            Transform other = _enemy.transform;
            float yaw = Yaw(own);
            Vector3 to = Broadside.Flat(other.position - own.position);
            float bearing = Mathf.Atan2(to.x, to.z) - yaw;
            float heading = Yaw(other) - yaw;
            SO_Gunnery gunnery = _guns.Gunnery;
            float reload = gunnery.ReloadSeconds;

            _observation[0] = _ship.Speed / _ship.Type.MaxSpeed;
            _observation[1] = _ship.Steering;
            _observation[2] = _guns.Health;
            _observation[3] = _guns.ReloadLeft(Battery.Starboard) / reload;
            _observation[4] = _guns.IsFiring(Battery.Starboard) ? 1f : 0f;
            _observation[5] = _guns.ReloadLeft(Battery.Port) / reload;
            _observation[6] = _guns.IsFiring(Battery.Port) ? 1f : 0f;
            _observation[7] = to.magnitude / gunnery.Range;
            _observation[8] = Mathf.Sin(bearing);
            _observation[9] = Mathf.Cos(bearing);
            _observation[10] = Mathf.Sin(heading);
            _observation[11] = Mathf.Cos(heading);
            _observation[12] = _enemyShip.Speed / _enemyShip.Type.MaxSpeed;
            _observation[13] = _enemy.Health;
            ObserveLand(own.position, yaw);
            ObserveFort(own.position, yaw);
        }

        /// <summary>
        /// The land rays, as Tools/sim/sim/terrain.py's <c>land_rays</c>: each the distance to the first
        /// sample, every <see cref="LandRayStepMetres"/>, where the ground is shallower than the ship's draft
        /// or on a pier, over <see cref="LandRayMetres"/>; 1 when none is, and on no ground.
        /// </summary>
        private void ObserveLand(Vector3 position, float yaw)
        {
            float draft = _ship.Type.Draft;
            for (int k = 0; k < LandRays; k++)
            {
                float result = 1f;
                if (_ground != null)
                {
                    float angle = yaw + k * (2f * Mathf.PI / LandRays);
                    float dx = Mathf.Sin(angle);
                    float dz = Mathf.Cos(angle);
                    for (int s = 1; s <= LandSamples; s++)
                    {
                        float distance = s * LandRayStepMetres;
                        float x = position.x + dx * distance;
                        float z = position.z + dz * distance;
                        if (_ground.HeightAt(x, z) > -draft || _ground.PierAt(x, z))
                        {
                            result = distance / LandRayMetres;
                            break;
                        }
                    }
                }
                _observation[LandFirst + k] = result;
            }
        }

        /// <summary>
        /// The nearest fort of its own side that can fight within <see cref="FortSeeMetres"/> of the ship,
        /// measured to the fort's root; with none, range 1 and the rest 0.
        /// </summary>
        private void ObserveFort(Vector3 position, float yaw)
        {
            Fort nearest = null;
            float best = FortSeeMetres * FortSeeMetres;
            int count = Physics.OverlapSphereNonAlloc(position, FortSeeMetres + FortBodyMarginMetres, _found, _fortMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Fort fort = _found[i].GetComponentInParent<Fort>();
                if (fort == null || fort.Side != _guns.Side || !fort.CanFight)
                {
                    continue;
                }
                float distance = Broadside.Flat(fort.transform.position - position).sqrMagnitude;
                if (distance <= best)
                {
                    best = distance;
                    nearest = fort;
                }
            }
            if (nearest == null)
            {
                _observation[FortFirst] = 1f;
                _observation[FortFirst + 1] = 0f;
                _observation[FortFirst + 2] = 0f;
                _observation[FortFirst + 3] = 0f;
                return;
            }
            Vector3 to = Broadside.Flat(nearest.transform.position - position);
            float bearing = Mathf.Atan2(to.x, to.z) - yaw;
            _observation[FortFirst] = to.magnitude / FortSeeMetres;
            _observation[FortFirst + 1] = Mathf.Sin(bearing);
            _observation[FortFirst + 2] = Mathf.Cos(bearing);
            _observation[FortFirst + 3] = 1f;
        }

        /// <summary>The yaw of <paramref name="t"/>'s bow on the water, in radians, clockwise from +z seen from above.</summary>
        private static float Yaw(Transform t)
        {
            Vector3 forward = t.forward;
            return Mathf.Atan2(forward.x, forward.z);
        }
    }
}
