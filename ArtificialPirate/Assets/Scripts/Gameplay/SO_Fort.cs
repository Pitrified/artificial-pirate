namespace Game.Gameplay
{
    using System;
    using UnityEngine;

    /// <summary>
    /// A fort's numbers: how far and how wide the fort and each of its guns reach, their rhythm, its strength and its
    /// ball's damage, its guns' mouths, and where balls aim at it and its bar stands. The look, the
    /// ball's speed and its scatter are the gunnery's (<see cref="SO_Gunnery"/>). See docs/systems/combat.md.
    /// </summary>
    [CreateAssetMenu(menuName = "artificial-pirate/Fort", fileName = "SO_Fort")]
    public sealed class SO_Fort : ScriptableObject
    {
        [Tooltip("The farthest a target can be from the fort's front (m).")]
        [SerializeField] private float _range = 120f;

        [Tooltip("How far either side of the fort's facing (its +Z, out to sea) the guns bear (degrees).")]
        [SerializeField] private float _arcDeg = 90f;

        [Tooltip("How far either side of its own bearing at rest each gun bears (degrees): it fires and turns only within it, never across the fort.")]
        [SerializeField] private float _gunArcDeg = 45f;

        [Tooltip("Between one gun firing and the next (s).")]
        [SerializeField] private float _gunGap = 1.7f;

        [Tooltip("From a gun firing until it can fire again (s).")]
        [SerializeField] private float _reloadSeconds = 10f;

        [Tooltip("What a ball's damage is divided by on this fort.")]
        [SerializeField] private float _strength = 2.4f;

        [Tooltip("The health one of the fort's balls takes off a target of strength 1.")]
        [SerializeField] private float _ballDamage = 0.06f;

        [Tooltip("The guns' mouths in the fort's space, in the order of its barrels (FortGun0 first): the builder's `build.py fort --no-fbx` guns.")]
        [SerializeField] private Vector3[] _guns = Array.Empty<Vector3>();

        [Tooltip("How high on the fort balls are aimed (m above its origin, the waterline).")]
        [SerializeField] private float _aimHeight = 5f;

        [Tooltip("The height its health bar stands over (m above its origin): the top of the stonework.")]
        [SerializeField] private float _barHeight = 16f;

        /// <summary>The farthest a target can be, in metres.</summary>
        public float Range => _range;

        /// <summary>How far either side of the fort's facing the guns bear, in degrees.</summary>
        public float ArcDeg => _arcDeg;

        /// <summary>How far either side of its own bearing at rest each gun bears, in degrees.</summary>
        public float GunArcDeg => _gunArcDeg;

        /// <summary>Between one gun firing and the next, in seconds.</summary>
        public float GunGap => _gunGap;

        /// <summary>From a gun firing until it can fire again, in seconds.</summary>
        public float ReloadSeconds => _reloadSeconds;

        /// <summary>What a ball's damage is divided by on this fort.</summary>
        public float Strength => _strength;

        /// <summary>The health one of the fort's balls takes off a target of strength 1.</summary>
        public float BallDamage => _ballDamage;

        /// <summary>How many guns the fort has.</summary>
        public int GunCount => _guns.Length;

        /// <summary>Gun <paramref name="index"/>'s mouth in the fort's space.</summary>
        public Vector3 Gun(int index) => _guns[index];

        /// <summary>How high on the fort balls are aimed, in metres above its origin.</summary>
        public float AimHeight => _aimHeight;

        /// <summary>The height its health bar stands over, in metres above its origin.</summary>
        public float BarHeight => _barHeight;

        /// <summary>Sets every number (settings made in code: tests).</summary>
        internal void Set(float range, float arcDeg, float gunArcDeg, float gunGap, float reloadSeconds, float strength, float ballDamage, Vector3[] guns,
            float aimHeight, float barHeight)
        {
            _range = range;
            _arcDeg = arcDeg;
            _gunArcDeg = gunArcDeg;
            _gunGap = gunGap;
            _reloadSeconds = reloadSeconds;
            _strength = strength;
            _ballDamage = ballDamage;
            _guns = guns ?? Array.Empty<Vector3>();
            _aimHeight = aimHeight;
            _barHeight = barHeight;
        }
    }
}
