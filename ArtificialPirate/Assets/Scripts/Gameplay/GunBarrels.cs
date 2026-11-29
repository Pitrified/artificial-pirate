namespace Game.Gameplay
{
    using System;
    using UnityEngine;

    /// <summary>
    /// Barrels that aim, shared by a ship's <see cref="Broadside"/> and a <see cref="Fort"/>: each turns
    /// about its own origin (its trunnions) toward a direction or back to rest, runs in when it fires
    /// and out again. A barrel at rest points from its origin to its mouth.
    /// </summary>
    internal sealed class GunBarrels
    {
        private readonly Transform[] _barrels;
        private readonly Vector3[] _mouths;
        private readonly Vector3[] _rests;
        private readonly Vector3[] _restPositions;
        private readonly float[] _runIn;

        /// <summary>Barrels to aim, each kept at rest with <see cref="Keep"/>; none when <paramref name="barrels"/> is empty.</summary>
        public GunBarrels(Transform[] barrels)
        {
            _barrels = barrels ?? Array.Empty<Transform>();
            int count = _barrels.Length;
            _mouths = new Vector3[count];
            _rests = new Vector3[count];
            _restPositions = new Vector3[count];
            _runIn = new float[count];
        }

        /// <summary>How many barrels there are.</summary>
        public int Count => _barrels.Length;

        /// <summary>Keeps barrel <paramref name="i"/>'s place at rest, its mouth at <paramref name="worldMouth"/>; while it is unturned.</summary>
        public void Keep(int i, Vector3 worldMouth)
        {
            Transform barrel = _barrels[i];
            _mouths[i] = barrel.InverseTransformPoint(worldMouth);
            _rests[i] = (barrel.localRotation * _mouths[i]).normalized;
            _restPositions[i] = barrel.localPosition;
        }

        /// <summary>The way barrel <paramref name="i"/> points at rest, in the world.</summary>
        public Vector3 Rest(int i) => _barrels[i].parent.TransformDirection(_rests[i]);

        /// <summary>Barrel <paramref name="i"/>'s mouth now, in the world.</summary>
        public Vector3 Mouth(int i) => _barrels[i].TransformPoint(_mouths[i]);

        /// <summary>Runs barrel <paramref name="i"/> in by <paramref name="recoil"/> metres, as it fires.</summary>
        public void Recoil(int i, float recoil)
        {
            _runIn[i] = recoil;
        }

        /// <summary>
        /// Turns barrel <paramref name="i"/> at <paramref name="turnDeg"/> a second toward
        /// <paramref name="worldDirection"/> when <paramref name="aimed"/>, else back to rest, and runs it
        /// out at <paramref name="runOut"/> metres a second, over <paramref name="dt"/> seconds.
        /// </summary>
        public void Turn(int i, bool aimed, Vector3 worldDirection, float turnDeg, float runOut, float dt)
        {
            Transform barrel = _barrels[i];
            Vector3 aim = aimed ? barrel.parent.InverseTransformDirection(worldDirection) : _rests[i];
            Quaternion wanted = Quaternion.FromToRotation(_rests[i], aim);
            barrel.localRotation = Quaternion.RotateTowards(barrel.localRotation, wanted, turnDeg * dt);
            _runIn[i] = Mathf.MoveTowards(_runIn[i], 0f, runOut * dt);
            barrel.localPosition = _restPositions[i] - barrel.localRotation * _rests[i] * _runIn[i];
        }
    }
}
