namespace Game.Tests.PlayMode
{
    using System.Collections.Generic;
    using System.Globalization;
    using System.Text;
    using UnityEngine;
    using Game.Gameplay;
    using Game.Gameplay.Water;

    /// <summary>
    /// Every ball of a <see cref="LearnedHelmCaptureTests"/> fight with one sloop, for comparing a volley with the
    /// simulator's: a row per ball (who fired it from which side, the muzzle and launch velocity, both ships' state
    /// at launch, how it ended, and its nearest pass to the sloop's hull centre), a row per volley the brig starts
    /// (both ships' state then), and a row per frame within a time window (the helm and both ships).
    /// <see cref="Cannonballs"/>' events name no ball, so each end is matched to the flying ball whose arc
    /// passes nearest the point; a launch is the brig's when its muzzle is nearer the brig than the sloop.
    /// A ball that meets the water goes on under it: its splash is kept on the ball, which stays open until it
    /// strikes a hull or the ground, or has gone the reach under water that ends it, and then it is "water".
    /// </summary>
    internal sealed class BallLog
    {
        // The ages around a ball's logged age searched for an end point or a nearest pass: the game steps a
        // ball in its own Update, before or after the frame's launch and this log's step.
        private const int SamplesPerStep = 12;
        private const float NoMatchMetres = 3f;
        // Cannonballs' default reach under water (m): a splashed ball is closed as "water" once its arc has gone this far after it.
        private const float UnderwaterReach = 2f;
        private const string Brig = "brig";
        private const string Sloop = "sloop";

        private readonly ShipController _brig;
        private readonly Broadside _brigGuns;
        private readonly ShipMasts _brigMasts;
        private readonly LearnedHelm _helm;
        private readonly ShipController _sloop;
        private readonly Broadside _sloopGuns;
        private readonly ShipMasts _sloopMasts;
        private readonly WaterSurface _water;
        private readonly float _muzzleSpeed;
        private readonly float _windowFrom;
        private readonly float _windowTo;
        private readonly List<Ball> _flying = new List<Ball>();
        private readonly StringBuilder _balls = new StringBuilder();
        private readonly StringBuilder _volleys = new StringBuilder();
        private readonly StringBuilder _frames = new StringBuilder();
        private readonly StringBuilder _unmatched = new StringBuilder();
        private float _lastDt = 1f / 30f;
        private int _count;

        private sealed class Ball
        {
            public int Id;
            public string Firer;
            public string Battery;
            public float Launch;
            public Vector3 Muzzle;
            public Vector3 Velocity;
            public float Age;
            public string AtLaunch;
            public float Nearest = float.MaxValue;
            public Vector3 NearestLocal;
            public float NearestAge;
            public bool ThroughBox;
            public bool Splashed;
            public Vector3 Splash;
            public Vector3 SplashLocal;
            public float SplashTime;
            public float SplashAge;
            public float Underwater;

            public Vector3 At(float age) => Muzzle + Velocity * age + 0.5f * age * age * Physics.gravity;
        }

        public BallLog(Cannonballs cannonballs, ShipController brig, LearnedHelm helm, ShipController sloop, WaterSurface water,
            float windowFrom, float windowTo)
        {
            _brig = brig;
            _brigGuns = brig.GetComponent<Broadside>();
            _brigMasts = brig.GetComponentInChildren<ShipMasts>();
            _helm = helm;
            _sloop = sloop;
            _sloopGuns = sloop.GetComponent<Broadside>();
            _sloopMasts = sloop.GetComponentInChildren<ShipMasts>();
            _water = water;
            _muzzleSpeed = _brigGuns.Gunnery.MuzzleSpeed;
            _windowFrom = windowFrom;
            _windowTo = windowTo;
            cannonballs.Launched += OnLaunched;
            cannonballs.HitHull += (point, normal) => End("hull", point);
            cannonballs.HitWater += Splashed;
            cannonballs.HitGround += point => End("ground", point);
            _brigGuns.VolleyFired += battery => _volleys.Append(Format("{0:F4},{1},{2}\n", Time, battery, State()));

            string ships = "brig_x,brig_y,brig_z,brig_yaw,brig_speed,brig_steering,brig_throttle_in,brig_steering_in,brig_health,brig_masts_lost,"
                + "brig_hull_y,brig_pitch,brig_roll,brig_reload_starboard,brig_reload_port,brig_firing_starboard,brig_firing_port,"
                + "sloop_x,sloop_y,sloop_z,sloop_yaw,sloop_speed,sloop_steering,sloop_health,sloop_masts_lost,sloop_hull_y,sloop_pitch,sloop_roll,"
                + "sloop_velocity_x,sloop_velocity_z,water_at_sloop";
            _balls.Append("id,firer,battery,t,muzzle_x,muzzle_y,muzzle_z,velocity_x,velocity_y,velocity_z,")
                .Append(ships)
                .Append(",outcome,t_end,end_x,end_y,end_z,end_local_x,end_local_y,end_local_z,nearest_m,nearest_local_x,nearest_local_y,nearest_local_z,nearest_age,through_box,"
                    + "splash_x,splash_y,splash_z\n");
            _volleys.Append("t,battery,").Append(ships).Append('\n');
            _frames.Append("t,dt,").Append(ships).Append('\n');
        }

        /// <summary>Seconds since the log began, summed from <see cref="Step"/>.</summary>
        public float Time { get; private set; }

        /// <summary>How many of the brig's balls ended on a hull.</summary>
        public int BrigHullHits { get; private set; }

        /// <summary>How many balls the brig fired.</summary>
        public int BrigBalls { get; private set; }

        public string Balls => _balls.ToString();

        public string Volleys => _volleys.ToString();

        public string Frames => _frames.ToString();

        /// <summary>The ends no flying ball's arc came within <see cref="NoMatchMetres"/> of; empty when every end matched.</summary>
        public string Unmatched => _unmatched.ToString();

        /// <summary>After a frame of <paramref name="dt"/>: ages the flying balls and follows their passes by the sloop's hull.</summary>
        public void Step(float dt)
        {
            _lastDt = dt;
            Time += dt;
            Transform hull = _sloopGuns.Hull;
            foreach (Ball ball in _flying)
            {
                float from = ball.Age;
                ball.Age += dt;
                if (ball.Firer != Brig || hull == null || !_sloopGuns.Afloat)
                {
                    continue;
                }
                for (int s = 0; s <= SamplesPerStep; s++)
                {
                    float age = Mathf.Lerp(from, ball.Age, (float)s / SamplesPerStep);
                    Vector3 local = hull.InverseTransformPoint(ball.At(age));
                    float distance = (local - new Vector3(0f, _sloop.Type.Freeboard * 0.5f, 0f)).magnitude;
                    if (distance < ball.Nearest)
                    {
                        ball.Nearest = distance;
                        ball.NearestLocal = local;
                        ball.NearestAge = age;
                    }
                    ball.ThroughBox |= Mathf.Abs(local.x) <= _sloop.Type.HalfBeam && Mathf.Abs(local.z) <= _sloop.Type.HalfLength
                        && local.y >= -_sloop.Type.Draft && local.y <= _sloop.Type.Freeboard;
                }
            }
            CloseDrowned(dt);
            if (Time >= _windowFrom && Time <= _windowTo)
            {
                _frames.Append(Format("{0:F4},{1:F5},{2}\n", Time, dt, State()));
            }
        }

        /// <summary>Writes the balls still flying, as such.</summary>
        public void Finish()
        {
            foreach (Ball ball in _flying)
            {
                if (ball.Splashed)
                {
                    WriteSplashed(ball);
                }
                else
                {
                    Write(ball, "flying", Vector3.zero, Time);
                }
            }
            _flying.Clear();
        }

        /// <summary>Closes as "water" the splashed balls whose arcs have gone the reach under water in this step.</summary>
        private void CloseDrowned(float dt)
        {
            for (int i = _flying.Count - 1; i >= 0; i--)
            {
                Ball ball = _flying[i];
                if (!ball.Splashed)
                {
                    continue;
                }
                float from = Mathf.Max(ball.SplashAge, ball.Age - dt);
                Vector3 last = ball.At(from);
                for (int s = 1; s <= SamplesPerStep && from < ball.Age; s++)
                {
                    Vector3 here = ball.At(Mathf.Lerp(from, ball.Age, (float)s / SamplesPerStep));
                    ball.Underwater += (here - last).magnitude;
                    last = here;
                }
                if (ball.Underwater >= UnderwaterReach)
                {
                    _flying.RemoveAt(i);
                    WriteSplashed(ball);
                }
            }
        }

        private void WriteSplashed(Ball ball) => Write(ball, "water", ball.Splash, ball.SplashTime, ball.SplashLocal);

        private void Splashed(Vector3 point)
        {
            Ball ball = Match("water", point, false, out float age);
            if (ball == null)
            {
                return;
            }
            Transform hull = _sloopGuns.Hull;
            ball.Splashed = true;
            ball.Splash = point;
            ball.SplashLocal = hull != null ? hull.InverseTransformPoint(point) : Vector3.zero;
            ball.SplashTime = Time;
            ball.SplashAge = age;
        }

        private void OnLaunched(Vector3 muzzle, Vector3 direction)
        {
            float toBrig = Broadside.Flat(muzzle - _brig.transform.position).magnitude;
            float toSloop = Broadside.Flat(muzzle - _sloop.transform.position).magnitude;
            bool brigs = toBrig < toSloop;
            Transform firer = brigs ? _brig.transform : _sloop.transform;
            var ball = new Ball
            {
                Id = _count++,
                Firer = brigs ? Brig : Sloop,
                Battery = Vector3.Dot(muzzle - firer.position, firer.right) >= 0f ? "starboard" : "port",
                Launch = Time,
                Muzzle = muzzle,
                Velocity = direction * _muzzleSpeed,
                AtLaunch = State(),
            };
            if (brigs)
            {
                BrigBalls++;
            }
            _flying.Add(ball);
        }

        /// <summary>
        /// The flying ball whose arc passes nearest <paramref name="point"/> this frame, and its age there; null, with the end
        /// noted as unmatched, when none comes within <see cref="NoMatchMetres"/>. A splash matches only balls not yet splashed.
        /// </summary>
        private Ball Match(string outcome, Vector3 point, bool anyBall, out float matchedAge)
        {
            int best = -1;
            float bestDistance = float.MaxValue;
            matchedAge = 0f;
            for (int i = 0; i < _flying.Count; i++)
            {
                Ball ball = _flying[i];
                if (!anyBall && ball.Splashed)
                {
                    continue;
                }
                // Its age now is its logged age plus up to this frame's step; a launch this frame may have been stepped already.
                float from = Mathf.Max(0f, ball.Age - _lastDt);
                float to = ball.Age + 2f * _lastDt;
                for (int s = 0; s <= 3 * SamplesPerStep; s++)
                {
                    float age = Mathf.Lerp(from, to, (float)s / (3 * SamplesPerStep));
                    float distance = (ball.At(age) - point).magnitude;
                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        best = i;
                        matchedAge = age;
                    }
                }
            }
            if (best < 0 || bestDistance > NoMatchMetres)
            {
                _unmatched.Append(Format("{0:F4} {1} at ({2:F2}, {3:F2}, {4:F2}), nearest arc {5:F2} m; ", Time, outcome, point.x, point.y, point.z, bestDistance));
                return null;
            }
            return _flying[best];
        }

        private void End(string outcome, Vector3 point)
        {
            Ball ended = Match(outcome, point, true, out _);
            if (ended == null)
            {
                return;
            }
            _flying.Remove(ended);
            if (ended.Firer == Brig && outcome == "hull")
            {
                BrigHullHits++;
            }
            Write(ended, outcome, point, Time);
        }

        private void Write(Ball ball, string outcome, Vector3 point, float time)
        {
            Transform hull = _sloopGuns.Hull;
            Write(ball, outcome, point, time, hull != null && outcome != "flying" ? hull.InverseTransformPoint(point) : Vector3.zero);
        }

        private void Write(Ball ball, string outcome, Vector3 point, float time, Vector3 local)
        {
            _balls.Append(Format("{0},{1},{2},{3:F4},{4:F4},{5:F4},{6:F4},{7:F4},{8:F4},{9:F4},{10},",
                ball.Id, ball.Firer, ball.Battery, ball.Launch, ball.Muzzle.x, ball.Muzzle.y, ball.Muzzle.z,
                ball.Velocity.x, ball.Velocity.y, ball.Velocity.z, ball.AtLaunch));
            _balls.Append(Format("{0},{1:F4},{2:F3},{3:F3},{4:F3},{5:F3},{6:F3},{7:F3},{8:F3},{9:F3},{10:F3},{11:F3},{12:F4},{13},{14:F3},{15:F3},{16:F3}\n",
                outcome, time, point.x, point.y, point.z, local.x, local.y, local.z,
                ball.Nearest == float.MaxValue ? -1f : ball.Nearest, ball.NearestLocal.x, ball.NearestLocal.y, ball.NearestLocal.z,
                ball.NearestAge, ball.ThroughBox ? 1 : 0,
                ball.Splashed ? ball.Splash.x : 0f, ball.Splashed ? ball.Splash.y : 0f, ball.Splashed ? ball.Splash.z : 0f));
        }

        /// <summary>Both ships now, in the header's order.</summary>
        private string State()
        {
            Transform brig = _brig.transform;
            Transform sloop = _sloop.transform;
            Transform brigHull = _brigGuns.Hull;
            Transform sloopHull = _sloopGuns.Hull;
            float water = _water != null ? _water.HeightAt(sloop.position) : 0f;
            return Format(
                "{0:F4},{1:F4},{2:F4},{3:F3},{4:F4},{5:F4},{6:F3},{7:F3},{8:F4},{9},{10:F4},{11:F3},{12:F3},{13:F4},{14:F4},{15},{16},"
                + "{17:F4},{18:F4},{19:F4},{20:F3},{21:F4},{22:F4},{23:F4},{24},{25:F4},{26:F3},{27:F3},{28:F4},{29:F4},{30:F4}",
                brig.position.x, brig.position.y, brig.position.z, brig.eulerAngles.y, _brig.Speed, _brig.Steering,
                _helm.Throttle, _helm.Steering, _brigGuns.Health, _brigMasts != null ? _brigMasts.Lost : 0,
                brigHull.position.y, Signed(brigHull.localEulerAngles.x), Signed(brigHull.localEulerAngles.z),
                _brigGuns.ReloadLeft(Battery.Starboard), _brigGuns.ReloadLeft(Battery.Port),
                _brigGuns.IsFiring(Battery.Starboard) ? 1 : 0, _brigGuns.IsFiring(Battery.Port) ? 1 : 0,
                sloop.position.x, sloop.position.y, sloop.position.z, sloop.eulerAngles.y, _sloop.Speed, _sloop.Steering,
                _sloopGuns.Health, _sloopMasts != null ? _sloopMasts.Lost : 0,
                sloopHull.position.y, Signed(sloopHull.localEulerAngles.x), Signed(sloopHull.localEulerAngles.z),
                _sloopGuns.Velocity.x, _sloopGuns.Velocity.z, water);
        }

        private static float Signed(float degrees) => Mathf.DeltaAngle(0f, degrees);

        private static string Format(string format, params object[] args) => string.Format(CultureInfo.InvariantCulture, format, args);
    }
}
