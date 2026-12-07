namespace Game.Gameplay
{
    using UnityEngine;

    /// <summary>
    /// What guns fight: a ship (<see cref="Broadside"/>) or a <see cref="Fort"/>. A battery looks for
    /// one of another side that can still fight, aims at it, and fires balls that it takes the damage
    /// of; the balls it fires carry its own ball damage. See docs/systems/combat.md.
    /// </summary>
    public interface IGunTarget
    {
        /// <summary>The side it fights on.</summary>
        ShipSide Side { get; }

        /// <summary>Whether it can still fight and be fought: a ship afloat, a fort not silenced.</summary>
        bool CanFight { get; }

        /// <summary>What is left of it, from 1 (whole) to 0.</summary>
        float Health { get; }

        /// <summary>Its root: where it is, for range and arc, and what a ball it fires passes through.</summary>
        Transform Root { get; }

        /// <summary>Its velocity, in m/s, which a shot at it leads.</summary>
        Vector3 Velocity { get; }

        /// <summary>The point the barrels aim at, in the world.</summary>
        Vector3 Centre { get; }

        /// <summary>
        /// A point to aim a ball at, <paramref name="along"/> of its half length (or half width) off its centre, -1 to 1,
        /// for a ball fired from <paramref name="gun"/> that arrives <paramref name="arrival"/> seconds from now.
        /// A ship aims at the middle of the hull that shows above the water at its side toward the gun, the water
        /// read at the arrival; a fort ignores the gun and the arrival.
        /// </summary>
        Vector3 AimPoint(float along, Vector3 gun, float arrival);

        /// <summary>The point a health bar stands over, in the world.</summary>
        Vector3 BarPoint { get; }

        /// <summary>The health one of its balls takes off a target of strength 1.</summary>
        float BallDamage { get; }

        /// <summary>Takes a ball's <paramref name="damage"/> (its firer's ball damage) at <paramref name="point"/>, divided by its own strength.</summary>
        void TakeBall(Vector3 point, float damage);
    }
}
