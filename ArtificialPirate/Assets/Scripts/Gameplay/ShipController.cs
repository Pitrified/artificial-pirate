namespace Game.Gameplay
{
    using UnityEngine;
    using Game.Systems;

    /// <summary>
    /// Kinematic ship controller. Moves the Transform directly, not by physics forces; where its
    /// hull meets another ship's, its <see cref="HullContact"/> moves it out and shares a ram,
    /// and where it would run aground the step is undone and it stops. A damaged hull
    /// (<see cref="ShipDamage"/>) lowers its top speed, and a sinking one no longer answers the helm.
    /// The player's ship reads movement input from an injected <see cref="IInputManager"/> each frame;
    /// any other ship is steered through <see cref="SetInput"/> (<see cref="CircleHelm"/>).
    /// </summary>
    public sealed class ShipController : MonoBehaviour
    {
        private const float DriftWarnDistanceSq = 10000f * 10000f;

        [SerializeField] private SO_ShipType _type;

        [Tooltip("This ship's hull against other ships' hulls; none sails through them.")]
        [SerializeField] private HullContact _contact;

        [Tooltip("The hull's damage, which lowers the top speed; none, and it sails at full speed.")]
        [SerializeField] private ShipDamage _damage;

        /// <summary>World-space Y position the ship is locked to (sea surface). Constant in v0.2.</summary>
        [SerializeField] private float _seaSurfaceY = 0f;

        private IInputManager _input;
        private Transform _transform;
        private float _currentSpeed;
        private float _smoothedSteering;
        private float _throttleInput;
        private float _steeringInput;

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            _transform = transform;
        }

        private void Update()
        {
            if (_input != null)
            {
                MovementInput mi = _input.GetMovementInput();
                SetInput(mi.Throttle, mi.Steering);
            }
            Tick(Time.deltaTime);
        }

        // ------------------------------------------------------------------ public API

        /// <summary>The kind of ship this is.</summary>
        public SO_ShipType Type => _type;

        /// <summary>The hull's damage; null for a ship that takes none.</summary>
        public ShipDamage Damage => _damage;

        /// <summary>The speed along the bow, in m/s, negative astern (<see cref="LearnedHelm"/> observes it).</summary>
        internal float Speed => _currentSpeed;

        /// <summary>The smoothed steering the ship turns by, -1 to 1 (<see cref="LearnedHelm"/> observes it).</summary>
        internal float Steering => _smoothedSteering;

        /// <summary>
        /// Wires the input source. Called by the scene wiring script after the Game scene loads.
        /// </summary>
        public void Inject(IInputManager input)
        {
            _input = input;
        }

        /// <summary>
        /// Sets the current movement intent. Each axis is clamped to [-1, 1].
        /// NaN or Infinity values are clamped to 0 and a warning is logged.
        /// </summary>
        public void SetInput(float throttle, float steering)
        {
            if (float.IsNaN(throttle) || float.IsInfinity(throttle))
            {
                Log.Warn(LogCat.Gameplay, "ShipController: invalid throttle {0}, clamping to 0", throttle);
                throttle = 0f;
            }

            if (float.IsNaN(steering) || float.IsInfinity(steering))
            {
                Log.Warn(LogCat.Gameplay, "ShipController: invalid steering {0}, clamping to 0", steering);
                steering = 0f;
            }

            _throttleInput = Mathf.Clamp(throttle, -1f, 1f);
            _steeringInput = Mathf.Clamp(steering, -1f, 1f);
        }

        /// <summary>
        /// Instantly places the ship at <paramref name="position"/> facing <paramref name="yawDeg"/>.
        /// Called by SaveSystem on load. Resets accumulated speed and steering.
        /// </summary>
        public void Teleport(Vector3 position, float yawDeg)
        {
            if (_transform == null)
                _transform = transform;
            _transform.position = new Vector3(position.x, _seaSurfaceY, position.z);
            _transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            _currentSpeed = 0f;
            _smoothedSteering = 0f;
        }

        /// <summary>Returns a snapshot of the ship's current world position and yaw.</summary>
        public ShipState GetState()
        {
            if (_transform == null)
                _transform = transform;
            return new ShipState(_transform.position, _transform.eulerAngles.y);
        }

        // ------------------------------------------------------------------ internal (testable)

        /// <summary>
        /// Applies one simulation step of <paramref name="dt"/> seconds.
        /// Called by <see cref="Update"/> with <see cref="Time.deltaTime"/>;
        /// exposed internally for EditMode tests.
        /// </summary>
        internal void Tick(float dt)
        {
            if (_transform == null)
                _transform = transform;

            if (_type == null)
                return;

            if (_damage != null && _damage.Sinking)
            {
                _throttleInput = 0f;
                _steeringInput = 0f;
            }

            float maxSpeed = _type.MaxSpeed * (_damage != null ? _damage.SpeedFactor : 1f);
            float targetSpeed = _throttleInput >= 0f
                ? maxSpeed * _throttleInput
                : maxSpeed * _type.ReverseFactor * _throttleInput;

            _currentSpeed = Mathf.MoveTowards(_currentSpeed, targetSpeed, _type.Acceleration * dt);

            _smoothedSteering = Mathf.Lerp(_smoothedSteering, _steeringInput, _type.SteeringResponseLerp * dt);

            Vector3 before = _transform.position;
            Vector3 pos = before;
            pos += _transform.forward * (_currentSpeed * dt);
            pos.y = _seaSurfaceY;
            _transform.position = pos;

            _transform.Rotate(Vector3.up, _type.YawRateDeg * _smoothedSteering * dt);

            if (_contact != null)
            {
                Vector3 forward = _transform.forward;
                _currentSpeed = Vector3.Dot(_contact.Collide(forward * _currentSpeed), forward);
                if (_contact.RunAground(forward * _currentSpeed))
                {
                    _transform.position = before;
                    _currentSpeed = 0f;
                }
            }

            if (pos.sqrMagnitude > DriftWarnDistanceSq)
            {
                Log.Warn(LogCat.Gameplay, "ShipController: position drifted beyond +-10 km from origin");
            }
        }
    }
}
