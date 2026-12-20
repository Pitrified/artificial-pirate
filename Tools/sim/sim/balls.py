"""Cannonballs: a fixed pool of balls on their analytic arcs, each step's segment against the hulls.

A hull is its box in the ship's space: half length, half beam, from the draft below the
waterline to the freeboard above, as the prefabs' BoxColliders; a fort's is the box of PF_Fort,
in the fort's space. The sea is flat at y = 0; on terrain the ground ends a ball too, after the boxes.
A ball's firer is a ship's index, or the ships' count plus a fort's slot; its own box is not struck.
"""

from __future__ import annotations

import jax.numpy as jnp

from . import terrain as terrain_mod
from .state import N_BALLS, N_FORTS, Balls, Forts, Ships
from .types import FORT, GUNNERY, TYPES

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


def fly(balls: Balls, ships: Ships, dt, forts: Forts | None = None, terrain=None, patch=terrain_mod.NO_PATCH):
    """
    Cannonballs.Step for every live ball: the new point on the arc, then the first box the
    segment from the last point enters (a ship's hull, or a fort's box when `forts` is given and
    the fort is there; not the firer's own; a segment that starts inside a box does not hit it,
    as a raycast), then, on `patch` of `terrain`, the ground, then the water, then the age.
    Returns the balls and the target each ball struck (-1 for none): a ship's index, or the
    ships' count plus a fort's slot.
    """
    live = balls.live
    age = jnp.where(live, balls.age + dt, balls.age)
    a = age[:, None]
    gravity = jnp.asarray([0.0, -GUNNERY.gravity, 0.0], dtype=jnp.float32)
    now = balls.start + balls.velocity * a + 0.5 * a * a * gravity
    delta = now - balls.last

    # The boxes: low and high corners in their own space, where they stand, and whether they are solid.
    t = ships.type
    low = jnp.stack([-TYPES.half_beam[t], -TYPES.draft[t], -TYPES.half_length[t]], axis=-1)
    high = jnp.stack([TYPES.half_beam[t], TYPES.freeboard[t], TYPES.half_length[t]], axis=-1)
    box_x, box_z, box_yaw, solid = ships.x, ships.z, ships.yaw, ships.alive
    if forts is not None:
        fort_low = jnp.broadcast_to(FORT.box_centre - FORT.box_size / 2.0, (N_FORTS, 3))
        fort_high = jnp.broadcast_to(FORT.box_centre + FORT.box_size / 2.0, (N_FORTS, 3))
        low, high = jnp.concatenate([low, fort_low]), jnp.concatenate([high, fort_high])
        box_x, box_z = jnp.concatenate([box_x, forts.x]), jnp.concatenate([box_z, forts.z])
        box_yaw, solid = jnp.concatenate([box_yaw, forts.yaw]), jnp.concatenate([solid, forts.present])

    # Both ends in each box's space: (balls, boxes).
    c = jnp.cos(box_yaw)[None, :]
    s = jnp.sin(box_yaw)[None, :]
    ox = balls.last[:, 0:1] - box_x[None, :]
    oz = balls.last[:, 2:3] - box_z[None, :]
    origin_x = ox * c - oz * s
    origin_z = ox * s + oz * c
    origin_y = jnp.broadcast_to(balls.last[:, 1:2], origin_x.shape)
    delta_x = delta[:, 0:1] * c - delta[:, 2:3] * s
    delta_z = delta[:, 0:1] * s + delta[:, 2:3] * c
    delta_y = jnp.broadcast_to(delta[:, 1:2], delta_x.shape)

    enter_x, exit_x = slab(origin_x, delta_x, low[:, 0], high[:, 0])
    enter_y, exit_y = slab(origin_y, delta_y, low[:, 1], high[:, 1])
    enter_z, exit_z = slab(origin_z, delta_z, low[:, 2], high[:, 2])
    enter = jnp.maximum(jnp.maximum(enter_x, enter_y), enter_z)
    leave = jnp.minimum(jnp.minimum(exit_x, exit_y), exit_z)
    own = balls.firer[:, None] == jnp.arange(box_x.shape[0])[None, :]
    hit = (enter <= leave) & (enter >= 0.0) & (enter <= 1.0) & solid[None, :] & ~own & live[:, None]
    struck = jnp.where(jnp.any(hit, axis=1), jnp.argmin(jnp.where(hit, enter, jnp.inf), axis=1), -1)

    # Cannonballs.StrikeGround: over land (above the sea) and not above the ground's height.
    ended = struck >= 0
    if terrain is not None:
        height = terrain_mod.height_at(terrain, patch, now[:, 0], now[:, 2])
        ended = ended | (live & (height > 0.0) & (now[:, 1] <= height))
    water = live & ~ended & (now[:, 1] <= 0.0)
    old = live & ~ended & ~water & (age > MAX_SECONDS)
    balls = balls._replace(
        age=age,
        last=jnp.where(live[:, None], now, balls.last),
        live=live & ~ended & ~water & ~old,
    )
    return balls, struck.astype(jnp.int32)


def raw_damage(balls: Balls, ships: Ships, struck, forts: Forts | None = None):
    """
    The health each strike would take: the firer's ball damage over the struck target's strength
    (Broadside.TakeBall, Fort.TakeBall: a hull's strength, or the fort's).
    """
    strength = TYPES.hull_strength[ships.type]
    if forts is not None:
        strength = jnp.concatenate([strength, jnp.full(N_FORTS, FORT.strength, dtype=strength.dtype)])
    return jnp.where(struck >= 0, balls.damage / strength[jnp.maximum(struck, 0)], 0.0)
