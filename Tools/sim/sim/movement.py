"""ShipController.Tick: speed, smoothed steering, a move along the bow, then the yaw.

No hull contact: ships pass through each other. Grounding, HullContact.RunAground, is in terrain.py.
"""

from __future__ import annotations

import jax.numpy as jnp

from .state import Ships, forward
from .types import TYPES


def move_towards(current, target, max_delta):
    """Mathf.MoveTowards."""
    return jnp.where(jnp.abs(target - current) <= max_delta, target, current + jnp.sign(target - current) * max_delta)


def speed_factor(ships: Ships):
    """ShipDamage.SpeedFactor: max(floor, Lerp(floor, 1, health) - (1 - floor) * lost mast share)."""
    floor = TYPES.damaged_speed_floor[ships.type]
    masts = TYPES.masts[ships.type]
    lost_share = jnp.where(masts > 0, ships.masts_lost / jnp.maximum(masts, 1), 0.0)
    return jnp.maximum(floor, floor + (1.0 - floor) * ships.health - (1.0 - floor) * lost_share)


def move(ships: Ships, throttle, steering, dt) -> Ships:
    """One step of every ship that is still on; throttle and steering per ship, each clamped to [-1, 1]."""
    t = ships.type
    throttle = jnp.where(ships.sinking, 0.0, jnp.clip(jnp.nan_to_num(throttle), -1.0, 1.0))
    steering = jnp.where(ships.sinking, 0.0, jnp.clip(jnp.nan_to_num(steering), -1.0, 1.0))

    max_speed = TYPES.max_speed[t] * speed_factor(ships)
    target = jnp.where(throttle >= 0.0, max_speed * throttle, max_speed * TYPES.reverse_factor[t] * throttle)
    speed = move_towards(ships.speed, target, TYPES.acceleration[t] * dt)

    # Mathf.Lerp clamps its t to [0, 1].
    smoothed = ships.steering + (steering - ships.steering) * jnp.clip(TYPES.steering_lerp[t] * dt, 0.0, 1.0)

    fx, fz = forward(ships.yaw)
    x = ships.x + fx * speed * dt
    z = ships.z + fz * speed * dt
    yaw = ships.yaw + jnp.radians(TYPES.yaw_rate_deg[t]) * smoothed * dt

    on = ships.alive
    return ships._replace(
        x=jnp.where(on, x, ships.x),
        z=jnp.where(on, z, ships.z),
        yaw=jnp.where(on, yaw, ships.yaw),
        speed=jnp.where(on, speed, ships.speed),
        steering=jnp.where(on, smoothed, ships.steering),
    )


def velocity(ships: Ships):
    """
    The ship's velocity on the water, (x, z).
    The game takes it as a finite difference of the position over the last frame
    (Broadside.Velocity); with no contact that is the speed along the bow, to within one step's turn.
    """
    fx, fz = forward(ships.yaw)
    return fx * ships.speed, fz * ships.speed
