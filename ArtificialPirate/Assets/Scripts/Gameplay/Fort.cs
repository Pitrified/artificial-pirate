namespace Game.Gameplay
{
    using System;
    using UnityEngine;
    using Game.Systems;

    /// <summary>
    /// A shore battery that fights on its own. Every look of the gunnery's it finds the nearest
    /// <see cref="IGunTarget"/> of another side on the gunnery's target layers within its range and its
    /// arc about its own +Z (out to sea), and while it has one fires, every gun gap, its next loaded gun
    /// whose own arc (about the way it points at rest) holds the target, each gun reloading on its own;
    /// a gun never fires or turns across the fort. A shot is aimed, led and scattered as a ship's
    /// (<see cref="Broadside.AimAndSolve"/>), from the barrel's mouth through the scene's <see cref="Cannonballs"/>;
    /// the barrels that bear turn toward the target, the others ease back, and they recoil as a ship's do
    /// (<see cref="GunBarrels"/>).
    /// It is a target itself, by its box collider on the Fort layer: each ball takes its firer's ball
    /// damage over the fort's strength off a health of 1. At none it is silenced: it stops firing, its
    /// barrels ease back and it smokes from its guns' places in turn; <see cref="Restore"/> makes it
    /// whole. See docs/systems/combat.md.
    /// </summary>
    public sealed class Fort : MonoBehaviour, IGunTarget
    {
        private const int MaxFound = 8;

        [Tooltip("The side this fort fights on.")]
        [SerializeField] private ShipSide _side = ShipSide.Pirates;

        [SerializeField] private SO_Fort _settings;
        [SerializeField] private SO_Gunnery _gunnery;

        [Tooltip("The fort's box collider, on its root, on the Fort layer: what balls strike and aim along.")]
        [SerializeField] private BoxCollider _body;

        [Tooltip("The scene's balls, which fly what this fort fires.")]
        [SerializeField] private Cannonballs _balls;

        [Tooltip("The scene's effects, whose smoke a silenced fort sends up.")]
        [SerializeField] private CombatEffects _effects;

        [Tooltip("Seeds the aim and the scatter.")]
        [SerializeField] private int _seed = 1;

        [Tooltip("The barrels, in the order of the settings' guns, each turning about its own origin; none, and the guns do not move.")]
        [SerializeField] private Transform[] _barrels = Array.Empty<Transform>();

        [Tooltip("How fast a barrel turns toward its aim (degrees per second).")]
        [SerializeField] private float _barrelTurnDeg = 30f;

        [Tooltip("How far a barrel runs in when it fires (m).")]
        [SerializeField] private float _recoil = 0.5f;

        [Tooltip("The share of a gun's reload its barrel takes to run out again.")]
        [SerializeField] private float _runOutShare = 0.6f;

        [Tooltip("Between puffs of smoke while silenced (s).")]
        [SerializeField] private float _smokeInterval = 0.3f;

        [Tooltip("Puffs each time while silenced.")]
        [SerializeField] private int _smokePuffs = 3;

        private readonly Collider[] _found = new Collider[MaxFound];
        private System.Random _random;
        private Transform _transform;
        private GunBarrels _laid = new GunBarrels(null);
        private float[] _reload = Array.Empty<float>();
        private Vector3[] _bearings = Array.Empty<Vector3>();
        private IGunTarget _target;
        private float _lookTimer;
        private float _gapTimer;
        private int _nextGun;
        private float _health = 1f;
        private bool _silenced;
        private float _smokeTimer;
        private int _smokeGun;

        /// <summary>The side this fort fights on.</summary>
        public ShipSide Side => _side;

        /// <summary>The fort's health, from 1 (whole) to 0 (silenced).</summary>
        public float Health => _health;

        /// <summary>Whether the fort has no health left: it does not fire, and smokes.</summary>
        public bool Silenced => _silenced;

        /// <summary>Whether the fort can fight: active and not silenced.</summary>
        public bool CanFight => isActiveAndEnabled && !_silenced;

        Transform IGunTarget.Root => transform;

        /// <summary>A fort does not move.</summary>
        public Vector3 Velocity => Vector3.zero;

        /// <summary>The middle of its body at the aim height, in the world.</summary>
        public Vector3 Centre => AcrossBody(0f);

        /// <summary>A point across its body at the aim height, <paramref name="along"/> of its half width off the middle; <paramref name="gun"/> and <paramref name="arrival"/> do not move it.</summary>
        public Vector3 AimPoint(float along, Vector3 gun, float arrival) => AcrossBody(along);

        private Vector3 AcrossBody(float along)
        {
            Vector3 centre = _body != null ? _body.center : Vector3.zero;
            float halfWidth = _body != null ? _body.size.x * 0.5f : 0f;
            return transform.TransformPoint(new Vector3(centre.x + along * halfWidth, _settings.AimHeight, centre.z));
        }

        /// <summary>The middle of its body at the bar's height, in the world.</summary>
        public Vector3 BarPoint
        {
            get
            {
                Vector3 centre = _body != null ? _body.center : Vector3.zero;
                return transform.TransformPoint(new Vector3(centre.x, _settings.BarHeight, centre.z));
            }
        }

        /// <summary>The settings' ball damage.</summary>
        public float BallDamage => _settings != null ? _settings.BallDamage : 0f;

        /// <summary>The target the guns are firing at, or null.</summary>
        internal IGunTarget Target => _target;

        /// <summary>Takes <paramref name="damage"/> over the fort's strength off its health; at none it is silenced.</summary>
        public void TakeBall(Vector3 point, float damage)
        {
            if (_silenced || _settings == null)
            {
                return;
            }
            float amount = Mathf.Min(damage / Mathf.Max(_settings.Strength, Mathf.Epsilon), _health);
            if (amount <= 0f)
            {
                return;
            }
            _health -= amount;
            Log.Info(LogCat.Gameplay, "Fort: {0} hit for {1:0.000}, health {2:0.000}", name, amount, _health);
            if (_health <= 0f)
            {
                _silenced = true;
                _target = null;
                Log.Info(LogCat.Gameplay, "Fort: {0} is silenced", name);
            }
        }

        /// <summary>Makes the fort whole: full health, firing again, every gun loaded.</summary>
        public void Restore()
        {
            _health = 1f;
            _silenced = false;
            _target = null;
            _lookTimer = 0f;
            _gapTimer = 0f;
            _smokeTimer = 0f;
            Array.Clear(_reload, 0, _reload.Length);
        }

        /// <summary>
        /// Hands the fort the scene's <paramref name="balls"/>, which fly what it fires, and
        /// <paramref name="effects"/>, whose smoke it sends up when silenced: a prefab cannot hold them,
        /// so whatever places the fort in a scene gives them.
        /// </summary>
        public void Use(Cannonballs balls, CombatEffects effects)
        {
            _balls = balls;
            _effects = effects;
        }

        private void Awake()
        {
            _transform = transform;
            _random = new System.Random(_seed);
            KeepBarrelsAtRest();
        }

        /// <summary>Wires the fort in code (tests).</summary>
        internal void Configure(ShipSide side, SO_Fort settings, SO_Gunnery gunnery, BoxCollider body, Cannonballs balls, CombatEffects effects,
            int seed, Transform[] barrels = null)
        {
            _side = side;
            _settings = settings;
            _gunnery = gunnery;
            _body = body;
            _balls = balls;
            _effects = effects;
            _transform = transform;
            _random = new System.Random(seed);
            _barrels = barrels ?? Array.Empty<Transform>();
            KeepBarrelsAtRest();
        }

        private void KeepBarrelsAtRest()
        {
            int guns = _settings != null ? _settings.GunCount : 0;
            _reload = new float[guns];
            _bearings = new Vector3[guns];
            for (int i = 0; i < guns; i++)
            {
                _bearings[i] = Vector3.forward;
            }
            if (guns == 0 || _barrels.Length != guns)
            {
                _laid = new GunBarrels(null);
                return;
            }
            _laid = new GunBarrels(_barrels);
            for (int i = 0; i < guns; i++)
            {
                _laid.Keep(i, _transform.TransformPoint(_settings.Gun(i)));
                _bearings[i] = Broadside.Flat(_transform.InverseTransformDirection(_laid.Rest(i))).normalized;
            }
        }

        /// <summary>Gun <paramref name="gun"/>'s bearing at rest, flat, in the world: its barrel's, or the fort's facing without barrels.</summary>
        private Vector3 GunBearing(int gun) => Broadside.Flat(_transform.TransformDirection(_bearings[gun])).normalized;

        /// <summary>Whether <paramref name="other"/> is within gun <paramref name="gun"/>'s own arc, seen from its mouth.</summary>
        internal bool GunBears(int gun, IGunTarget other)
        {
            Vector3 to = Broadside.Flat(other.Root.position - _transform.TransformPoint(_settings.Gun(gun)));
            return Vector3.Angle(GunBearing(gun), to) <= _settings.GunArcDeg;
        }

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        /// <summary>One step of <paramref name="dt"/> seconds. Exposed internally for tests.</summary>
        internal void Tick(float dt)
        {
            if (dt <= 0f || _settings == null || _gunnery == null)
            {
                return;
            }
            for (int i = 0; i < _reload.Length; i++)
            {
                _reload[i] = Mathf.Max(_reload[i] - dt, 0f);
            }
            _gapTimer = Mathf.Max(_gapTimer - dt, 0f);

            if (_silenced)
            {
                Smoke(dt);
            }
            else
            {
                _lookTimer -= dt;
                if (_lookTimer <= 0f)
                {
                    _lookTimer = _gunnery.LookSeconds;
                    Look();
                }
                if (_target != null && (!_target.CanFight || !InArc(_target)))
                {
                    _target = null;
                }
                if (_target != null && _gapTimer <= 0f && FireNext())
                {
                    _gapTimer = _settings.GunGap;
                }
            }
            Aim(dt);
        }

        private void Look()
        {
            _target = null;
            float best = float.MaxValue;
            int count = Physics.OverlapSphereNonAlloc(_transform.position, _settings.Range, _found, _gunnery.Targets, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                IGunTarget other = _found[i].GetComponentInParent<IGunTarget>();
                if (other == null || ReferenceEquals(other, this) || other.Side == _side || !other.CanFight)
                {
                    continue;
                }
                float distance = Broadside.Flat(other.Root.position - _transform.position).magnitude;
                if (distance < best && InArc(other))
                {
                    best = distance;
                    _target = other;
                }
            }
        }

        /// <summary>Whether <paramref name="other"/> is within range and within the arc about the fort's facing.</summary>
        internal bool InArc(IGunTarget other)
        {
            Vector3 to = Broadside.Flat(other.Root.position - _transform.position);
            return to.magnitude <= _settings.Range && Vector3.Angle(Facing, to) <= _settings.ArcDeg;
        }

        private Vector3 Facing => Broadside.Flat(_transform.forward).normalized;

        /// <summary>Fires the next loaded gun that bears, after the last one fired; false when none does.</summary>
        private bool FireNext()
        {
            int guns = _reload.Length;
            for (int k = 0; k < guns; k++)
            {
                int gun = (_nextGun + k) % guns;
                if (_reload[gun] <= 0f && GunBears(gun, _target))
                {
                    Fire(gun);
                    _reload[gun] = _settings.ReloadSeconds;
                    _nextGun = (gun + 1) % guns;
                    return true;
                }
            }
            return false;
        }

        private void Fire(int gun)
        {
            bool barrels = _laid.Count > 0;
            Vector3 muzzle = barrels ? _laid.Mouth(gun) : _transform.TransformPoint(_settings.Gun(gun));
            if (barrels)
            {
                _laid.Recoil(gun, _recoil);
            }
            if (!Broadside.AimAndSolve(_target, Broadside.Spread(_random, _gunnery.AimAlongLength), muzzle, _gunnery.MuzzleSpeed,
                    out Vector3 velocity, out Vector3 aim))
            {
                return;
            }
            velocity = Broadside.WithinArc(velocity, GunBearing(gun), _settings.GunArcDeg);
            float stray = _gunnery.SpreadDeg * Mathf.Clamp01(Broadside.Flat(aim - muzzle).magnitude / _settings.Range);
            // Across the shot, so the scatter's second turn lifts or drops it whichever way the gun bears.
            Vector3 across = Vector3.Cross(Vector3.up, Broadside.Flat(velocity)).normalized;
            if (_balls != null)
            {
                _balls.Launch(muzzle, Broadside.Scatter(velocity, stray, across, _random), this);
            }
        }

        /// <summary>Turns each barrel that bears toward the target's centre on the solved arc, the others back to rest, and runs them out.</summary>
        private void Aim(float dt)
        {
            float runOut = _recoil / Mathf.Max(_settings.ReloadSeconds * _runOutShare, Mathf.Epsilon);
            for (int i = 0; i < _laid.Count; i++)
            {
                Vector3 velocity = Vector3.zero;
                bool aimed = _target != null && GunBears(i, _target)
                    && Broadside.Solve(_laid.Mouth(i), _target.Centre, _target.Velocity, _gunnery.MuzzleSpeed, out velocity);
                Vector3 direction = aimed ? Broadside.WithinArc(velocity, GunBearing(i), _settings.GunArcDeg) : Vector3.zero;
                _laid.Turn(i, aimed, direction, _barrelTurnDeg, runOut, dt);
            }
        }

        private void Smoke(float dt)
        {
            if (_effects == null || _settings.GunCount == 0)
            {
                return;
            }
            _smokeTimer -= dt;
            if (_smokeTimer > 0f)
            {
                return;
            }
            _smokeTimer = _smokeInterval;
            _effects.Smoke(_transform.TransformPoint(_settings.Gun(_smokeGun)), _smokePuffs);
            _smokeGun = (_smokeGun + 1) % _settings.GunCount;
        }
    }
}
