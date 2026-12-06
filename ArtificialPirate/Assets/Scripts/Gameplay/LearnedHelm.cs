namespace Game.Gameplay
{
    using UnityEngine;
    using Game.Systems;

    /// <summary>
    /// Sails its ship as the captain trained in the simulator (Tools/sim, plans/22_rl_pirates): at each
    /// decision, every <see cref="MlpPolicy.DecisionSeconds"/> of game time, it observes its own ship and
    /// the nearest afloat ship of another side, of any type, runs the network, and holds the throttle and
    /// steering it gives through <see cref="ShipController.SetInput"/> until the next. The observation is
    /// the simulator's (Tools/sim/sim/env.py, <c>OBSERVATION</c>): forts are not observed. With no such
    /// ship within its search radius it holds throttle 0 and the rudder amidships. A sinking ship no longer
    /// answers its helm. See docs/systems/combat.md.
    /// </summary>
    public sealed class LearnedHelm : MonoBehaviour
    {
        /// <summary>How many numbers it observes.</summary>
        internal const int ObservationSize = 14;

        private const int ActionSize = 2;
        private const int MaxFound = 16;

        // A decision falls due within this of its time, so steps of 1/30 s, summed in floats, make one every third step.
        private const float DueSlackSeconds = 1e-4f;

        /// <summary>The observation in order, as the simulator names it; the weights file must list the same.</summary>
        internal static readonly string[] ObservationNames =
        {
            "speed", "steering", "health",
            "starboard_reload", "starboard_firing", "port_reload", "port_firing",
            "enemy_range", "enemy_bearing_sin", "enemy_bearing_cos", "enemy_heading_sin", "enemy_heading_cos",
            "enemy_speed", "enemy_health",
        };

        [SerializeField] private ShipController _ship;

        [Tooltip("The ship's guns: its side, the gunnery it observes by, and the reloads it observes.")]
        [SerializeField] private Broadside _guns;

        [Tooltip("The exported policy, the simulator's JSON (Tools/sim/weights).")]
        [SerializeField] private TextAsset _weights;

        [Tooltip("How far it looks for a ship to fight (m); the simulator sees the nearest at any range.")]
        [SerializeField] private float _searchRadius = 400f;

        private readonly Collider[] _found = new Collider[MaxFound];
        private readonly float[] _observation = new float[ObservationSize];
        private readonly float[] _action = new float[ActionSize];
        private MlpPolicy _policy;
        private float _untilDecision;
        private Broadside _enemy;
        private ShipController _enemyShip;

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

        private void Awake()
        {
            Load();
        }

        /// <summary>Sets the ship, its guns and the weights in code (tests).</summary>
        internal void Configure(ShipController ship, Broadside guns, TextAsset weights, float searchRadius)
        {
            _ship = ship;
            _guns = guns;
            _weights = weights;
            _searchRadius = searchRadius;
            Load();
        }

        private void Load()
        {
            _policy = null;
            _untilDecision = 0f;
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
            _untilDecision -= dt;
            if (_untilDecision > DueSlackSeconds)
            {
                return;
            }
            // A step longer than a decision drops the ones it missed rather than catching up on them.
            _untilDecision = Mathf.Max(_untilDecision + _policy.DecisionSeconds, 0f);
            Decide();
        }

        /// <summary>Observes, runs the network and sets the helm. Exposed internally for tests.</summary>
        internal void Decide()
        {
            if (!_guns.Afloat || _guns.Gunnery == null || _ship.Type == null)
            {
                return;
            }
            if (FindEnemy())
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
        }

        /// <summary>The yaw of <paramref name="t"/>'s bow on the water, in radians, clockwise from +z seen from above.</summary>
        private static float Yaw(Transform t)
        {
            Vector3 forward = t.forward;
            return Mathf.Atan2(forward.x, forward.z);
        }
    }
}
