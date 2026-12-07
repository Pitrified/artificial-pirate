namespace Game.Gameplay
{
    using System;
    using UnityEngine;
    using Game.Gameplay.Water;

    /// <summary>
    /// A ship's guns, fired on their own: each <see cref="Battery"/> (the broadsides, and the bow
    /// chasers and stern guns of a type that carries them) looks for the nearest <see cref="IGunTarget"/>
    /// (a ship or a fort) of another <see cref="ShipSide"/> on the gunnery's target layers within its
    /// range and the battery's arc (the beam's, or the chase arc ahead or astern), and when loaded fires
    /// a volley at it, one gun after another along each row of guns, the rows together, then reloads.
    /// The ship is itself a target, its <see cref="ShipDamage"/> taking a ball's damage over its type's strength.
    /// Each ball is aimed at a point along the target, led by the target's velocity, on the
    /// low arc at the muzzle speed, kept within the arc and scattered more the farther it flies.
    /// A ship is aimed at the middle of the hull that shows above the water at its side toward the
    /// gun, the water read where the ball will arrive (<see cref="AimPoint"/>, <see cref="AimAndSolve"/>).
    /// <see cref="Cannonballs"/> flies it. The guns are the type's (<see cref="SO_ShipType.Gun"/>). A
    /// ship whose barrels are set turns each toward its battery's target within the arc and raises it
    /// to the shot, fires from its mouth, and runs it in on firing and out again over the reload; with
    /// no target they ease back.
    /// A sinking ship does not fire. See docs/systems/combat.md.
    /// </summary>
    public sealed class Broadside : MonoBehaviour, IGunTarget
    {
        private const int MaxFound = 8;
        private const int LeadIterations = 2;
        private const float StarboardDeg = 90f;
        private const float PortDeg = 270f;
        private const float AheadDeg = 0f;
        private const float AsternDeg = 180f;

        [Tooltip("The side this ship fights on.")]
        [SerializeField] private ShipSide _side = ShipSide.Pirates;

        [SerializeField] private SO_Gunnery _gunnery;
        [SerializeField] private HullContact _contact;
        [SerializeField] private ShipDamage _damage;

        [Tooltip("The scene's balls, which fly what this ship fires.")]
        [SerializeField] private Cannonballs _balls;

        [Tooltip("Seeds the scatter.")]
        [SerializeField] private int _seed = 1;

        [Tooltip("The barrels, starboard stern to bow, port stern to bow, then the bow chasers and the stern guns as the type lists them, each turning about its own origin; none, and the guns do not move.")]
        [SerializeField] private Transform[] _barrels = Array.Empty<Transform>();

        [Tooltip("How fast a barrel turns toward its aim (degrees per second).")]
        [SerializeField] private float _barrelTurnDeg = 30f;

        [Tooltip("How far a barrel runs in when it fires (m).")]
        [SerializeField] private float _recoil = 0.5f;

        [Tooltip("The share of the reload a barrel takes to run out again.")]
        [SerializeField] private float _runOutShare = 0.6f;

        private readonly Collider[] _found = new Collider[MaxFound];
        private readonly Guns[] _batteries =
        {
            new Guns(Battery.Starboard, StarboardDeg),
            new Guns(Battery.Port, PortDeg),
            new Guns(Battery.Bow, AheadDeg),
            new Guns(Battery.Stern, AsternDeg),
        };
        private System.Random _random;
        private Transform _transform;
        private Vector3 _lastPosition;
        private bool _hasLast;
        private Vector3 _velocity;
        private float _lookTimer;
        private GunBarrels _laid = new GunBarrels(null);
        private WaveRider _rider;
        private bool _riderLooked;

        /// <summary>The side this ship fights on.</summary>
        public ShipSide Side => _side;

        /// <summary>The ship's velocity over the last step, in m/s, from its root's movement.</summary>
        public Vector3 Velocity => _velocity;

        /// <summary>The ship's type.</summary>
        public SO_ShipType Type => _contact != null ? _contact.Type : null;

        /// <summary>The ship's hull, whose space the guns are in.</summary>
        public Transform Hull => _contact != null ? _contact.Hull : null;

        /// <summary>Whether the ship can fight: active and not sinking.</summary>
        public bool Afloat => isActiveAndEnabled && (_damage == null || !_damage.Sinking);

        bool IGunTarget.CanFight => Afloat;

        /// <summary>The hull's health, from 1 (whole) to 0; 1 with no damage component.</summary>
        public float Health => _damage != null ? _damage.Health : 1f;

        /// <summary>The layers its guns look on for a target; none without settings.</summary>
        public LayerMask Targets => _gunnery != null ? _gunnery.Targets : (LayerMask)0;

        Transform IGunTarget.Root => transform;

        /// <summary>The hull amidships at half its freeboard, in the world.</summary>
        public Vector3 Centre => Hull.TransformPoint(new Vector3(0f, Type.Freeboard * 0.5f, 0f));

        /// <summary>
        /// A point along the hull, <paramref name="along"/> of its half length off amidships, at the middle between
        /// its rail and the higher of its waterline and the water at its side toward <paramref name="gun"/> (the water
        /// read <paramref name="arrival"/> seconds ahead); at the rail when the water stands above it. A hull whole on a
        /// flat sea gives half its freeboard; with no <see cref="WaveRider"/> or water it is always that.
        /// </summary>
        public Vector3 AimPoint(float along, Vector3 gun, float arrival)
        {
            Transform hull = Hull;
            float z = along * Type.HalfLength;
            Vector3 aim = hull.TransformPoint(new Vector3(0f, Type.Freeboard * 0.5f, z));
            WaterSurface water = Water;
            if (water == null)
            {
                return aim;
            }
            float rail = hull.TransformPoint(new Vector3(0f, Type.Freeboard, z)).y;
            float waterline = hull.TransformPoint(new Vector3(0f, 0f, z)).y;
            float side = Vector3.Dot(hull.right, Flat(gun - hull.position)) < 0f ? -1f : 1f;
            Vector3 near = hull.TransformPoint(new Vector3(side * Type.HalfBeam, 0f, z));
            float surface = water.Waves.HeightAt(near.x, near.z, water.Now + arrival);
            float low = Mathf.Max(waterline, surface);
            aim.y = low >= rail ? rail : (low + rail) * 0.5f;
            return aim;
        }

        /// <summary>The water the ship rides, from the <see cref="WaveRider"/> on its object (looked for once); null without one.</summary>
        private WaterSurface Water
        {
            get
            {
                if (!_riderLooked)
                {
                    _rider = GetComponent<WaveRider>();
                    _riderLooked = true;
                }
                return _rider != null ? _rider.Water : null;
            }
        }

        /// <summary>The rail amidships (its type's freeboard), in the world.</summary>
        public Vector3 BarPoint => Hull.TransformPoint(new Vector3(0f, Type.Freeboard, 0f));

        /// <summary>The type's ball damage; none without a type.</summary>
        public float BallDamage => Type != null ? Type.BallDamage : 0f;

        /// <summary>The ship's <see cref="ShipDamage"/> takes <paramref name="damage"/> over its type's hull strength at <paramref name="point"/>.</summary>
        public void TakeBall(Vector3 point, float damage)
        {
            if (_damage != null && Type != null)
            {
                _damage.Hit(point, damage / Mathf.Max(Type.HullStrength, Mathf.Epsilon));
            }
        }

        /// <summary>What a battery is firing at, or null.</summary>
        public IGunTarget TargetOf(Battery battery) => _batteries[(int)battery].Target;

        /// <summary>The gunnery its guns follow; null without settings.</summary>
        internal SO_Gunnery Gunnery => _gunnery;

        /// <summary>A battery's reload left, in seconds, 0 when it is ready (<see cref="LearnedHelm"/> observes it).</summary>
        internal float ReloadLeft(Battery battery) => Mathf.Max(_batteries[(int)battery].Timer, 0f);

        /// <summary>Whether a battery is firing a volley (<see cref="LearnedHelm"/> observes it).</summary>
        internal bool IsFiring(Battery battery) => _batteries[(int)battery].Firing;

        /// <summary>Raised once per volley as its first gun fires: the battery.</summary>
        public event Action<Battery> VolleyFired;

        /// <summary>A battery's bearing off the bow, its first barrel and count, its rows, and its volley.</summary>
        private sealed class Guns
        {
            public readonly Battery Battery;
            public readonly float BearingDeg;
            public int First;
            public int Count;
            public int[] RowStarts = Array.Empty<int>();
            public int Steps;
            public IGunTarget Target;
            public float Best;
            public bool Firing;
            public int NextStep;
            public float Timer;

            public Guns(Battery battery, float bearingDeg)
            {
                Battery = battery;
                BearingDeg = bearingDeg;
            }
        }

        private void Awake()
        {
            _transform = transform;
            _random = new System.Random(_seed);
            KeepBarrelsAtRest();
        }

        /// <summary>Each battery's guns from the type, and the barrels' places at rest; while they are unturned.</summary>
        private void KeepBarrelsAtRest()
        {
            SO_ShipType type = Type;
            int guns = 0;
            foreach (Guns battery in _batteries)
            {
                battery.First = guns;
                battery.Count = type != null ? type.GunCount(battery.Battery) : 0;
                KeepRows(type, battery);
                guns += battery.Count;
            }
            if (type == null || Hull == null || _barrels.Length != guns)
            {
                _laid = new GunBarrels(null);
                return;
            }
            _laid = new GunBarrels(_barrels);
            foreach (Guns battery in _batteries)
            {
                for (int k = 0; k < battery.Count; k++)
                {
                    _laid.Keep(battery.First + k, Hull.TransformPoint(type.Gun(battery.Battery, k)));
                }
            }
        }

        /// <summary>
        /// Where each row of a battery's guns starts, the guns listed row after row, each stern to bow:
        /// a new row wherever the next gun is farther aft. A volley fires a gun of every row at each step.
        /// </summary>
        private static void KeepRows(SO_ShipType type, Guns battery)
        {
            int rows = battery.Count > 0 ? 1 : 0;
            for (int k = 1; k < battery.Count; k++)
            {
                if (NewRow(type, battery.Battery, k))
                {
                    rows++;
                }
            }
            battery.RowStarts = new int[rows];
            battery.Steps = 0;
            int row = 0;
            for (int k = 0; k < battery.Count; k++)
            {
                if (k > 0 && NewRow(type, battery.Battery, k))
                {
                    battery.Steps = Mathf.Max(battery.Steps, k - battery.RowStarts[row]);
                    row++;
                    battery.RowStarts[row] = k;
                }
            }
            if (rows > 0)
            {
                battery.Steps = Mathf.Max(battery.Steps, battery.Count - battery.RowStarts[row]);
            }
        }

        private static bool NewRow(SO_ShipType type, Battery battery, int gun) => type.Gun(battery, gun).z < type.Gun(battery, gun - 1).z;

        private bool HasBarrels => _laid.Count > 0;

        /// <summary>Wires the ship in code (tests).</summary>
        internal void Configure(ShipSide side, SO_Gunnery gunnery, HullContact contact, ShipDamage damage, Cannonballs balls, int seed,
            Transform[] barrels = null)
        {
            _side = side;
            _gunnery = gunnery;
            _contact = contact;
            _damage = damage;
            _balls = balls;
            _transform = transform;
            _random = new System.Random(seed);
            _barrels = barrels ?? Array.Empty<Transform>();
            KeepBarrelsAtRest();
        }

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        /// <summary>One step of <paramref name="dt"/> seconds. Exposed internally for tests.</summary>
        internal void Tick(float dt)
        {
            if (dt <= 0f || _gunnery == null || _contact == null || Type == null)
            {
                return;
            }
            Vector3 position = _transform.position;
            _velocity = _hasLast ? (position - _lastPosition) / dt : Vector3.zero;
            _lastPosition = position;
            _hasLast = true;

            if (!Afloat)
            {
                foreach (Guns battery in _batteries)
                {
                    battery.Target = null;
                    battery.Firing = false;
                }
                return;
            }
            _lookTimer -= dt;
            if (_lookTimer <= 0f)
            {
                _lookTimer = _gunnery.LookSeconds;
                Look();
            }
            foreach (Guns battery in _batteries)
            {
                Step(battery, dt);
                if (HasBarrels)
                {
                    Aim(battery, dt);
                }
            }
        }

        /// <summary>Turns a battery's barrels toward its target's centre on the solved arc, or back to rest, and runs them out.</summary>
        private void Aim(Guns battery, float dt)
        {
            float runOut = _recoil / Mathf.Max(_gunnery.ReloadSeconds * _runOutShare, Mathf.Epsilon);
            for (int i = battery.First; i < battery.First + battery.Count; i++)
            {
                Vector3 velocity = Vector3.zero;
                bool aimed = battery.Target != null
                    && Solve(_laid.Mouth(i), battery.Target.Centre, battery.Target.Velocity, _gunnery.MuzzleSpeed, out velocity);
                Vector3 direction = aimed ? WithinArc(velocity, Bearing(battery), Arc(battery)) : Vector3.zero;
                _laid.Turn(i, aimed, direction, _barrelTurnDeg, runOut, dt);
            }
        }

        private void Look()
        {
            foreach (Guns battery in _batteries)
            {
                battery.Target = null;
                battery.Best = float.MaxValue;
            }
            int count = Physics.OverlapSphereNonAlloc(_transform.position, _gunnery.Range, _found, _gunnery.Targets, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                IGunTarget other = _found[i].GetComponentInParent<IGunTarget>();
                if (other == null || ReferenceEquals(other, this) || other.Side == _side || !other.CanFight)
                {
                    continue;
                }
                float distance = Flat(other.Root.position - _transform.position).magnitude;
                foreach (Guns battery in _batteries)
                {
                    if (battery.Count > 0 && distance < battery.Best && InArc(other, battery))
                    {
                        battery.Best = distance;
                        battery.Target = other;
                    }
                }
            }
        }

        /// <summary>Whether <paramref name="other"/>'s centre is within range and within the arc of <paramref name="battery"/>.</summary>
        internal bool InArc(IGunTarget other, Battery battery) => InArc(other, _batteries[(int)battery]);

        private bool InArc(IGunTarget other, Guns battery)
        {
            Vector3 to = Flat(other.Root.position - _transform.position);
            if (to.magnitude > _gunnery.Range)
            {
                return false;
            }
            return Vector3.Angle(Bearing(battery), to) <= Arc(battery);
        }

        private void Step(Guns battery, float dt)
        {
            battery.Timer -= dt;
            if (!battery.Firing)
            {
                if (battery.Timer <= 0f && battery.Target != null)
                {
                    battery.Firing = true;
                    battery.NextStep = 0;
                    battery.Timer = 0f;
                    VolleyFired?.Invoke(battery.Battery);
                }
                else
                {
                    return;
                }
            }
            while (battery.Firing && battery.Timer <= 0f)
            {
                if (battery.Target == null || !battery.Target.CanFight || !InArc(battery.Target, battery))
                {
                    EndVolley(battery);
                    return;
                }
                FireStep(battery, battery.NextStep);
                battery.NextStep++;
                battery.Timer += _gunnery.VolleyGap;
                if (battery.NextStep >= battery.Steps)
                {
                    EndVolley(battery);
                }
            }
        }

        private void EndVolley(Guns battery)
        {
            battery.Firing = false;
            battery.Timer = _gunnery.ReloadSeconds;
        }

        /// <summary>Fires gun <paramref name="step"/> of each of the battery's rows that has one.</summary>
        private void FireStep(Guns battery, int step)
        {
            int[] starts = battery.RowStarts;
            for (int row = 0; row < starts.Length; row++)
            {
                int end = row + 1 < starts.Length ? starts[row + 1] : battery.Count;
                int gun = starts[row] + step;
                if (gun < end)
                {
                    Fire(battery, gun);
                }
            }
        }

        private void Fire(Guns battery, int gun)
        {
            Transform hull = Hull;
            IGunTarget target = battery.Target;
            int barrel = battery.First + gun;
            Vector3 muzzle = HasBarrels ? _laid.Mouth(barrel) : hull.TransformPoint(Type.Gun(battery.Battery, gun));
            if (HasBarrels)
            {
                _laid.Recoil(barrel, _recoil);
            }
            if (!AimAndSolve(target, Spread(_random, _gunnery.AimAlongLength), muzzle, _gunnery.MuzzleSpeed, out Vector3 velocity, out Vector3 aim))
            {
                return;
            }
            velocity = WithinArc(velocity, Bearing(battery), Arc(battery));
            float stray = _gunnery.SpreadDeg * Mathf.Clamp01(Flat(aim - muzzle).magnitude / _gunnery.Range);
            if (_balls != null)
            {
                _balls.Launch(muzzle, Scatter(velocity, stray, hull.right, _random), this);
            }
        }

        /// <summary>
        /// The velocity that carries a ball fired at <paramref name="speed"/> from
        /// <paramref name="from"/> onto <paramref name="to"/>, moving at <paramref name="targetVelocity"/>,
        /// on the low arc under gravity; false when out of reach.
        /// </summary>
        internal static bool Solve(Vector3 from, Vector3 to, Vector3 targetVelocity, float speed, out Vector3 velocity) =>
            Solve(from, to, targetVelocity, speed, out velocity, out _);

        /// <summary><see cref="Solve(Vector3, Vector3, Vector3, float, out Vector3)"/>, also giving the last lead iteration's flight <paramref name="time"/> in seconds.</summary>
        internal static bool Solve(Vector3 from, Vector3 to, Vector3 targetVelocity, float speed, out Vector3 velocity, out float time)
        {
            velocity = Vector3.zero;
            time = 0f;
            Vector3 lead = to;
            for (int i = 0; i <= LeadIterations; i++)
            {
                if (!SolveStill(from, lead, speed, out velocity, out time))
                {
                    return false;
                }
                lead = to + targetVelocity * time;
            }
            return true;
        }

        /// <summary>
        /// Aims a ball fired from <paramref name="muzzle"/> at <paramref name="target"/>, <paramref name="along"/> of its half length
        /// off its centre: solves for the flight time at the point as aimed for an arrival now, then aims again for that arrival (a ship's
        /// aim follows the water ahead) and solves again. Gives the velocity and the aim used, whose distance the scatter scales with;
        /// false when out of reach. Per ball.
        /// </summary>
        internal static bool AimAndSolve(IGunTarget target, float along, Vector3 muzzle, float speed, out Vector3 velocity, out Vector3 aim)
        {
            aim = target.AimPoint(along, muzzle, 0f);
            if (!Solve(muzzle, aim, target.Velocity, speed, out velocity, out float time))
            {
                return false;
            }
            aim = target.AimPoint(along, muzzle, time);
            return Solve(muzzle, aim, target.Velocity, speed, out velocity);
        }

        private static bool SolveStill(Vector3 from, Vector3 to, float speed, out Vector3 velocity, out float time)
        {
            velocity = Vector3.zero;
            time = 0f;
            Vector3 flat = Flat(to - from);
            float d = flat.magnitude;
            float h = to.y - from.y;
            float g = -Physics.gravity.y;
            float v2 = speed * speed;
            float root = v2 * v2 - g * (g * d * d + 2f * h * v2);
            if (d < Mathf.Epsilon || root < 0f)
            {
                return false;
            }
            float angle = Mathf.Atan((v2 - Mathf.Sqrt(root)) / (g * d));
            float cos = Mathf.Cos(angle);
            time = d / (speed * cos);
            velocity = flat / d * (speed * cos) + Vector3.up * (speed * Mathf.Sin(angle));
            return true;
        }

        /// <summary><paramref name="velocity"/>'s heading held within <paramref name="arcDeg"/> either side of the flat <paramref name="bearing"/>, its climb kept.</summary>
        internal static Vector3 WithinArc(Vector3 velocity, Vector3 bearing, float arcDeg)
        {
            Vector3 flat = Flat(velocity);
            float yaw = Vector3.SignedAngle(bearing, flat, Vector3.up);
            float clamped = Mathf.Clamp(yaw, -arcDeg, arcDeg);
            Vector3 heading = Quaternion.AngleAxis(clamped, Vector3.up) * bearing * flat.magnitude;
            return heading + Vector3.up * velocity.y;
        }

        /// <summary>The way a battery bears, flat, from the ship's heading.</summary>
        private Vector3 Bearing(Guns battery)
        {
            Vector3 forward = Flat(_transform.forward).normalized;
            return Quaternion.AngleAxis(battery.BearingDeg, Vector3.up) * forward;
        }

        private float Arc(Guns battery) =>
            battery.Battery == Battery.Bow || battery.Battery == Battery.Stern ? _gunnery.ChaseArcDeg : _gunnery.ArcDeg;

        /// <summary><paramref name="velocity"/> turned at random up to <paramref name="strayDeg"/> each way about the vertical, then about <paramref name="across"/>.</summary>
        internal static Vector3 Scatter(Vector3 velocity, float strayDeg, Vector3 across, System.Random random) =>
            Quaternion.AngleAxis(Spread(random, strayDeg), Vector3.up) * Quaternion.AngleAxis(Spread(random, strayDeg), across) * velocity;

        /// <summary>A random number from -<paramref name="most"/> to <paramref name="most"/>.</summary>
        internal static float Spread(System.Random random, float most) => most * (float)(random.NextDouble() * 2.0 - 1.0);

        /// <summary><paramref name="v"/> on the water plane.</summary>
        internal static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
