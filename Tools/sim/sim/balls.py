"""Cannonballs: a fixed pool of balls on their analytic arcs, each step's segment against the hulls.

A hull is its box in the ship's space: half length, half beam, from the draft below the
waterline to the freeboard above, as the prefabs' BoxColliders. The sea is flat at y = 0;
there is no ground.
"""

from __future__ import annotations

import jax.numpy as jnp

from .state import N_BALLS, Balls, Ships
from .types import GUNNERY, TYPES

# Cannonballs._maxSeconds, as Game.unity sets it.
MAX_SECONDS = 6.0
# Below this a segment's component is taken as this, so the slab test never divides by 0.
TINY = 1e-12


def launch(balls: Balls, fire, muzzles, velocities, firer, battery, damage):
    """
    Cannonballs.Launch for every shot of the step, flattened in ship, battery, gun order:
    each takes the next free slot; when none is free the shot is dropped.
    Returns the balls, the shots that flew, and how many were dropped.
    """
    free = ~balls.live
    free_slots = jnp.nonzero(free, size=N_BALLS, fill_value=N_BALLS)[0]
    rank = jnp.cumsum(fire) - 1
    flies = fire & (rank < jnp.sum(free))
    slot = jnp.where(flies, free_slots[jnp.clip(rank, 0, N_BALLS - 1)], N_BALLS)
    balls = Balls(
        start=balls.start.at[slot].set(muzzles, mode="drop"),
        velocity=balls.velocity.at[slot].set(velocities, mode="drop"),
        last=balls.last.at[slot].set(muzzles, mode="drop"),
        age=balls.age.at[slot].set(0.0, mode="drop"),
        firer=balls.firer.at[slot].set(firer, mode="drop"),
        battery=balls.battery.at[slot].set(battery, mode="drop"),
        damage=balls.damage.at[slot].set(damage, mode="drop"),
        live=balls.live.at[slot].set(True, mode="drop"),
    )
    return balls, flies, jnp.sum(fire & ~flies)


def slab(origin, delta, low, high):
    """The segment's entry and exit along one axis of a box, as fractions of the segment."""
    safe = jnp.where(delta >= 0.0, jnp.maximum(delta, TINY), jnp.minimum(delta, -TINY))
    t1 = (low - origin) / safe
    t2 = (high - origin) / safe
    return jnp.minimum(t1, t2), jnp.maximum(t1, t2)


def fly(balls: Balls, ships: Ships, dt):
    """
    Cannonballs.Step for every live ball: the new point on the arc, then the first hull the
    segment from the last point enters (not the firer's own; a segment that starts inside a hull
    does not hit it, as a raycast), then the water, then the age.
    Returns the balls and the ship each ball struck (-1 for none).
    """
    live = balls.live
    age = jnp.where(live, balls.age + dt, balls.age)
    a = age[:, None]
    gravity = jnp.asarray([0.0, -GUNNERY.gravity, 0.0], dtype=jnp.float32)
    now = balls.start + balls.velocity * a + 0.5 * a * a * gravity
    delta = now - balls.last

    # Both ends in each ship's space: (balls, ships).
    c = jnp.cos(ships.yaw)[None, :]
    s = jnp.sin(ships.yaw)[None, :]
    ox = balls.last[:, 0:1] - ships.x[None, :]
    oz = balls.last[:, 2:3] - ships.z[None, :]
    origin_x = ox * c - oz * s
    origin_z = ox * s + oz * c
    origin_y = jnp.broadcast_to(balls.last[:, 1:2], origin_x.shape)
    delta_x = delta[:, 0:1] * c - delta[:, 2:3] * s
    delta_z = delta[:, 0:1] * s + delta[:, 2:3] * c
    delta_y = jnp.broadcast_to(delta[:, 1:2], delta_x.shape)

    t = ships.type
    enter_x, exit_x = slab(origin_x, delta_x, -TYPES.half_beam[t], TYPES.half_beam[t])
    enter_y, exit_y = slab(origin_y, delta_y, -TYPES.draft[t], TYPES.freeboard[t])
    enter_z, exit_z = slab(origin_z, delta_z, -TYPES.half_length[t], TYPES.half_length[t])
    enter = jnp.maximum(jnp.maximum(enter_x, enter_y), enter_z)
    leave = jnp.minimum(jnp.minimum(exit_x, exit_y), exit_z)
    own = balls.firer[:, None] == jnp.arange(ships.x.shape[0])[None, :]
    hit = (enter <= leave) & (enter >= 0.0) & (enter <= 1.0) & ships.alive[None, :] & ~own & live[:, None]
    struck = jnp.where(jnp.any(hit, axis=1), jnp.argmin(jnp.where(hit, enter, jnp.inf), axis=1), -1)

    hull = struck >= 0
    water = live & ~hull & (now[:, 1] <= 0.0)
    old = live & ~hull & ~water & (age > MAX_SECONDS)
    balls = balls._replace(
        age=age,
        last=jnp.where(live[:, None], now, balls.last),
        live=live & ~hull & ~water & ~old,
    )
    return balls, struck.astype(jnp.int32)


def raw_damage(balls: Balls, ships: Ships, struck):
    """The health each strike would take: the firer's ball damage over the struck hull's strength (Broadside.TakeBall)."""
    strength = TYPES.hull_strength[ships.type[jnp.maximum(struck, 0)]]
    return jnp.where(struck >= 0, balls.damage / strength, 0.0)
