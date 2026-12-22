namespace Game.Tests.PlayMode
{
    using System.Globalization;
    using System.Text;
    using UnityEngine;
    using Game.Gameplay;
    using Game.Gameplay.World;

    /// <summary>
    /// What a fight of <see cref="LearnedHelmCaptureTests"/> did, the learned brig against the sloops: hits dealt
    /// and taken, volleys, time with a target in each battery's arc and on a sloop's beam, how near it came,
    /// sinkings, each ship's groundings, and a CSV line per second.
    /// A grounding is a blow from <see cref="HullContact.Struck"/> with share 1 whose point is over ground shallower
    /// than the ship's draft or on a pier (a ram on another ship never has share 1); aground frames less than
    /// <see cref="GroundingGapSeconds"/> apart make one grounding. Hits dealt and taken count every
    /// <see cref="ShipDamage.Damaged"/>, so they include the harmful blows (faster than the type's harmless speed)
    /// of groundings and rams, which are also counted on their own.
    /// </summary>
    internal sealed class FightLog
    {
        private const int Batteries = 4;
        // Closer than this between origins, the brig is as good as inside a sloop.
        private const float InsideMetres = 25f;
        // Aground frames closer together than this are one grounding.
        private const float GroundingGapSeconds = 1f;
        private const int Brig = 0;

        private readonly ShipController _brig;
        private readonly Broadside _brigGuns;
        private readonly LearnedHelm _helm;
        private readonly ShipController[] _sloops;
        private readonly Broadside[] _sloopGuns;
        private readonly StringBuilder _csv = new StringBuilder();
        private readonly int[] _volleys = new int[Batteries];
        private readonly float[] _inArc = new float[Batteries];
        private readonly float[] _sloopsSunkAt;
        private float _brigSunkAt = -1f;
        private float _onASloopsBeam;
        private float _eitherBeam;
        private float _inside;
        private float _nearest = float.MaxValue;
        private int _dealt;
        private int _taken;
        // Per ship, the brig first, then the sloops.
        private readonly WorldGenerator _ground;
        private readonly ShipController[] _ships;
        private readonly bool[] _struckGround;
        private readonly int[] _groundings;
        private readonly float[] _aground;
        private readonly float[] _lastAground;
        private readonly int[] _blows;
        private readonly int[] _rams;

        public FightLog(ShipController brig, LearnedHelm helm, ShipController[] sloops, WorldGenerator ground = null)
        {
            _brig = brig;
            _brigGuns = brig.GetComponent<Broadside>();
            _helm = helm;
            _sloops = sloops;
            _sloopGuns = System.Array.ConvertAll(sloops, s => s.GetComponent<Broadside>());
            _sloopsSunkAt = new float[sloops.Length];
            _brigGuns.VolleyFired += battery => _volleys[(int)battery]++;
            ShipDamage brigDamage = brig.GetComponent<ShipDamage>();
            brigDamage.Damaged += (point, amount) => _taken++;
            brigDamage.SinkingStarted += () => _brigSunkAt = Time;
            for (int i = 0; i < sloops.Length; i++)
            {
                int index = i;
                _sloopsSunkAt[i] = -1f;
                ShipDamage damage = sloops[i].GetComponent<ShipDamage>();
                damage.Damaged += (point, amount) => _dealt++;
                damage.SinkingStarted += () => _sloopsSunkAt[index] = Time;
            }
            _ground = ground;
            _ships = new ShipController[sloops.Length + 1];
            _ships[Brig] = brig;
            System.Array.Copy(sloops, 0, _ships, Brig + 1, sloops.Length);
            _struckGround = new bool[_ships.Length];
            _groundings = new int[_ships.Length];
            _aground = new float[_ships.Length];
            _lastAground = new float[_ships.Length];
            _blows = new int[_ships.Length];
            _rams = new int[_ships.Length];
            for (int k = 0; k < _ships.Length; k++)
            {
                int index = k;
                _ships[k].GetComponent<HullContact>().Struck += (point, speed, share) => OnStruck(index, point, speed, share);
            }
            _csv.Append("t,brig_x,brig_z,brig_yaw,brig_health,throttle,steering,enemy,range,bearing_deg,starboard_target,port_target,starboard_firing,port_firing,dealt,taken,brig_aground_s");
            for (int i = 0; i < sloops.Length; i++)
            {
                _csv.Append($",sloop{i}_x,sloop{i}_z,sloop{i}_health,sloop{i}_has_brig_in_arc,sloop{i}_aground_s");
            }
            _csv.Append('\n');
        }

        public float Time { get; private set; }

        public bool SawEnemy { get; private set; }

        public string Csv => _csv.ToString();

        /// <summary>Every sloop or the brig has started to sink.</summary>
        public bool Over => !_brigGuns.Afloat || System.Array.TrueForAll(_sloopGuns, g => !g.Afloat);

        public void Step(float dt)
        {
            Time += dt;
            SawEnemy |= _helm.Enemy != null;
            for (int k = 0; k < _ships.Length; k++)
            {
                if (!_struckGround[k])
                {
                    continue;
                }
                _struckGround[k] = false;
                if (_groundings[k] == 0 || Time - _lastAground[k] >= GroundingGapSeconds)
                {
                    _groundings[k]++;
                }
                _aground[k] += dt;
                _lastAground[k] = Time;
            }
            for (int b = 0; b < Batteries; b++)
            {
                if (_brigGuns.TargetOf((Battery)b) != null)
                {
                    _inArc[b] += dt;
                }
            }
            if (_brigGuns.TargetOf(Battery.Starboard) != null || _brigGuns.TargetOf(Battery.Port) != null)
            {
                _eitherBeam += dt;
            }
            bool onABeam = false;
            for (int i = 0; i < _sloops.Length; i++)
            {
                if (!_sloops[i].isActiveAndEnabled)
                {
                    continue;
                }
                onABeam |= BrigInArc(i);
                float range = Broadside.Flat(_sloops[i].transform.position - _brig.transform.position).magnitude;
                if (_sloopGuns[i].Afloat)
                {
                    _nearest = Mathf.Min(_nearest, range);
                    if (range < InsideMetres)
                    {
                        _inside += dt;
                    }
                }
            }
            if (onABeam)
            {
                _onASloopsBeam += dt;
            }
        }

        private void OnStruck(int ship, Vector3 point, float speed, float share)
        {
            SO_ShipType type = _ships[ship].Type;
            if (speed > type.HarmlessSpeed)
            {
                _blows[ship]++;
            }
            if (share >= 1f && _ground != null && (_ground.HeightAt(point.x, point.z) > -type.Draft || _ground.PierAt(point.x, point.z)))
            {
                _struckGround[ship] = true;
            }
            else
            {
                _rams[ship]++;
            }
        }

        private bool BrigInArc(int sloop) =>
            ReferenceEquals(_sloopGuns[sloop].TargetOf(Battery.Starboard), _brigGuns) || ReferenceEquals(_sloopGuns[sloop].TargetOf(Battery.Port), _brigGuns);

        public void Line()
        {
            Transform brig = _brig.transform;
            Broadside enemy = _helm.Enemy;
            float range = -1f;
            float bearing = 0f;
            if (enemy != null)
            {
                Vector3 to = Broadside.Flat(enemy.transform.position - brig.position);
                range = to.magnitude;
                bearing = Mathf.DeltaAngle(brig.eulerAngles.y, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
            }
            CultureInfo inv = CultureInfo.InvariantCulture;
            _csv.Append(string.Format(inv, "{0:F1},{1:F1},{2:F1},{3:F0},{4:F3},{5:F2},{6:F2},{7},{8:F1},{9:F0},{10},{11},{12},{13},{14},{15},{16:F1}",
                Time, brig.position.x, brig.position.z, brig.eulerAngles.y, _brigGuns.Health, _helm.Throttle, _helm.Steering,
                enemy != null ? enemy.name : "none", range, bearing,
                _brigGuns.TargetOf(Battery.Starboard) != null ? 1 : 0, _brigGuns.TargetOf(Battery.Port) != null ? 1 : 0,
                _brigGuns.IsFiring(Battery.Starboard) ? 1 : 0, _brigGuns.IsFiring(Battery.Port) ? 1 : 0, _dealt, _taken, _aground[Brig]));
            for (int i = 0; i < _sloops.Length; i++)
            {
                Vector3 p = _sloops[i].transform.position;
                _csv.Append(string.Format(inv, ",{0:F1},{1:F1},{2:F3},{3},{4:F1}", p.x, p.z, _sloopGuns[i].Health, BrigInArc(i) ? 1 : 0, _aground[Brig + 1 + i]));
            }
            _csv.Append('\n');
        }

        /// <summary>The middle of the brig and the sloops still in the scene, for the camera.</summary>
        public Vector3 Focus()
        {
            Vector3 sum = _brig.transform.position;
            int count = 1;
            foreach (ShipController sloop in _sloops)
            {
                if (sloop.isActiveAndEnabled)
                {
                    sum += sloop.transform.position;
                    count++;
                }
            }
            return Broadside.Flat(sum / count);
        }

        public string Summary()
        {
            var text = new StringBuilder();
            text.AppendFormat(CultureInfo.InvariantCulture,
                "{0:F1} s; brig health {1:F3}, sank at {2:F1}; hits dealt {3}, taken {4}; volleys starboard {5}, port {6}, bow {7}, stern {8}; "
                + "target in arc starboard {9:F1} s, port {10:F1} s, either beam {11:F1} s, bow {12:F1} s, stern {13:F1} s; "
                + "brig on a sloop's beam {14:F1} s; nearest {15:F1} m, within {16} m {17:F1} s",
                Time, _brigGuns.Health, _brigSunkAt, _dealt, _taken, _volleys[0], _volleys[1], _volleys[2], _volleys[3],
                _inArc[0], _inArc[1], _eitherBeam, _inArc[2], _inArc[3], _onASloopsBeam, _nearest, InsideMetres, _inside);
            text.AppendFormat(CultureInfo.InvariantCulture, "; brig groundings {0}, aground {1:F1} s, blows {2}, rams {3}",
                _groundings[Brig], _aground[Brig], _blows[Brig], _rams[Brig]);
            for (int i = 0; i < _sloops.Length; i++)
            {
                int k = Brig + 1 + i;
                text.AppendFormat(CultureInfo.InvariantCulture, "; sloop{0} health {1:F3}, sank at {2:F1}, groundings {3}, aground {4:F1} s, blows {5}, rams {6}",
                    i, _sloopGuns[i].Health, _sloopsSunkAt[i], _groundings[k], _aground[k], _blows[k], _rams[k]);
            }
            return text.ToString();
        }
    }
}
