"""Fort.Tick: the look for a target, the next gun that bears, and each shot's aim and scatter; the forts of a patch.

A fort is a battery on the brig's side (state.FORT_SIDE) that does not move: every LookSeconds it
picks the nearest afloat ship of another side within its range and its arc about its facing, and
while it has one fires, every gun gap, its next loaded gun whose own arc holds the target, left to
right, each gun reloading on its own. One gun at most fires in a step (the gap is longer than it).
Its balls fly through balls.py with a firer index past the ships (the ships' count plus the fort's
slot); they strike a ship, and pass through the fort's own box. Fort.TakeBall is `take_hits`.
The barrels' turn toward the target, their recoil, and the smoke of a silenced fort are only visual:
every ball leaves from the mouth at rest.
"""

from __future__ import annotations

import jax
import jax.numpy as jnp

from .guns import scatter, ship_aim, solve, within_arc, wrap
from .state import DT, FORT_SIDE, N_FORTS, Forts, Ships, afloat, fort_can_fight, forward, make_forts, right
from .terrain import Terrain
from .types import FORT, GUNNERY

# Where the lines through the guns' mouths meet in the fort's space: the centre of the front's arc,
# the builder's radius (Tools/asset_builders/builders/fort.py, `_gun_line`) inland of the root.
# A barrel at rest points from there out through its embrasure, so a gun bears about that line.
REST_CENTRE_Z = -15.6

# Each gun's bearing at rest off the fort's facing, radians, clockwise: -75, -45, -15, 15, 45, 75 degrees.
REST_BEARINGS = jnp.arctan2(FORT.guns[:, 0], FORT.guns[:, 2] - REST_CENTRE_Z)
GUN_COUNT = FORT.guns.shape[0]
ARC = jnp.radians(FORT.arc_deg)
GUN_ARC = jnp.radians(FORT.gun_arc_deg)


class TooManyForts(ValueError):
    """A patch holds more forts than the N_FORTS slots of an environment."""


class GunGapTooShort(ValueError):
    """The gun gap is not longer than the physics step, so a step could fire two guns of a fort."""


# Fort.Tick fires at most one gun per call; with the gap longer than a step that is what the code below does.
if FORT.gun_gap <= DT:
    raise GunGapTooShort(f"gun gap {FORT.gun_gap} s is not longer than the step {DT} s")


def from_patch(terrain: Terrain, patch) -> Forts:
    """The forts of `patch` in the slots, whole and loaded, as the game's patch lists them; none on the open sea."""
    most = terrain.forts.shape[1]
    if most > N_FORTS:
        raise TooManyForts(f"a patch holds {most} forts, an environment has {N_FORTS} slots")
    p = jnp.maximum(patch, 0)
    pad = ((0, N_FORTS - most), (0, 0))
    placed = jnp.pad(terrain.forts[p], pad)
    present = jnp.pad(terrain.fort_mask[p], pad[0]) & (patch >= 0)
    return make_forts()._replace(x=placed[:, 0], z=placed[:, 1], yaw=jnp.radians(placed[:, 2]), present=present)


def mouths(forts: Forts):
    """Each gun's mouth in the world, x, y, z, each (forts, guns): the fort stands at y 0."""
    fx, fz = forward(forts.yaw)
    rx, rz = right(forts.yaw)
    gun = FORT.guns
    mx = forts.x[:, None] + rx[:, None] * gun[:, 0] + fx[:, None] * gun[:, 2]
    mz = forts.z[:, None] + rz[:, None] * gun[:, 0] + fz[:, None] * gun[:, 2]
    return mx, jnp.broadcast_to(gun[:, 1], mx.shape), mz


def ranges_and_arcs(forts: Forts, ships: Ships):
    """
    The flat distance from each fort's root to each ship's origin, (forts, ships), and whether the ship
    is within the fort's range and within its arc about its facing: Fort.InArc.
    """
    dx = ships.x[None, :] - forts.x[:, None]
    dz = ships.z[None, :] - forts.z[:, None]
    distance = jnp.sqrt(dx * dx + dz * dz)
    off = jnp.abs(wrap(jnp.arctan2(dx, dz) - forts.yaw[:, None]))
    return distance, (distance <= FORT.range) & (off <= ARC)


def tick(key, forts: Forts, ships: Ships, dt):
    """
    Fort.Tick for every fort slot, after the ships have moved.

    Returns the forts (timers, reloads, targets) and the shots of this step: whether each fort fires,
    and its muzzle and velocity (forts, 3).
    """
    active = fort_can_fight(forts)
    reload = jnp.maximum(forts.reload - dt, 0.0)
    gap = jnp.maximum(forts.gap_timer - dt, 0.0)

    # Fort.Look: the nearest afloat ship of another side within the range and the arc about the facing.
    distance, in_arc = ranges_and_arcs(forts, ships)
    foes = (ships.side != FORT_SIDE) & afloat(ships)
    candidate = in_arc & foes[None, :]
    nearest = jnp.argmin(jnp.where(candidate, distance, jnp.inf), axis=-1)
    found = jnp.where(jnp.any(candidate, axis=-1), nearest, -1).astype(jnp.int32)

    look_timer = jnp.where(active, forts.look_timer - dt, forts.look_timer)
    looking = active & (look_timer <= 0.0)
    look_timer = jnp.where(looking, GUNNERY.look_seconds, look_timer)
    target = jnp.where(looking, found, forts.target)
    safe = jnp.maximum(target, 0)
    held = (target >= 0) & foes[safe] & jnp.take_along_axis(in_arc, safe[:, None], axis=1)[:, 0]
    target = jnp.where(active & held, target, -1).astype(jnp.int32)

    # Fort.FireNext: from the gun after the last one fired, the first that is loaded and whose own arc holds the target.
    mx, my, mz = mouths(forts)
    tx, tz = ships.x[safe], ships.z[safe]
    to_target = jnp.arctan2(tx[:, None] - mx, tz[:, None] - mz)
    rest = forts.yaw[:, None] + REST_BEARINGS[None, :]
    bears = jnp.abs(wrap(to_target - rest)) <= GUN_ARC
    order = (forts.next_gun[:, None] + jnp.arange(GUN_COUNT)[None, :]) % GUN_COUNT
    ready = jnp.take_along_axis((reload <= 0.0) & bears, order, axis=1)
    gun = jnp.take_along_axis(order, jnp.argmax(ready, axis=1)[:, None], axis=1)[:, 0]
    shoot = (target >= 0) & (gap <= 0.0) & jnp.any(ready, axis=1)
    fired = shoot[:, None] & (jnp.arange(GUN_COUNT)[None, :] == gun[:, None])
    reload = jnp.where(fired, FORT.reload_seconds, reload)
    next_gun = jnp.where(shoot, (gun + 1) % GUN_COUNT, forts.next_gun)
    gap = jnp.where(shoot, FORT.gun_gap, gap)

    # Fort.Fire, for the gun that fires: aimed at the ship's aim point, led, held within the gun's arc, scattered.
    def at(a):
        return jnp.take_along_axis(a, gun[:, None], axis=1)[:, 0]

    muzzle_x, muzzle_y, muzzle_z = at(mx), at(my), at(mz)
    u = jax.random.uniform(key, (N_FORTS, 3))
    ax, ay, az, tvx, tvz = ship_aim(ships, safe, u[:, 0])
    v, ok = solve(muzzle_x, muzzle_y, muzzle_z, ax, ay, az, tvx, tvz)
    vx, vz = within_arc(v[0], v[2], forts.yaw + REST_BEARINGS[gun], GUN_ARC)
    stray = jnp.radians(GUNNERY.spread_deg) * jnp.clip(jnp.hypot(ax - muzzle_x, az - muzzle_z) / FORT.range, 0.0, 1.0)
    # Across the shot, so the scatter's second turn lifts or drops it whichever way the gun bears.
    flat = jnp.maximum(jnp.hypot(vx, vz), 1e-6)
    vx, vy, vz = scatter((vx, v[1], vz), stray, (vz / flat, -vx / flat), u[:, 1], u[:, 2])

    forts = forts._replace(look_timer=look_timer, gap_timer=gap, next_gun=next_gun, reload=reload, target=target)
    return forts, shoot & ok, jnp.stack([muzzle_x, muzzle_y, muzzle_z], axis=-1), jnp.stack([vx, vy, vz], axis=-1)


def take_hits(forts: Forts, struck, damage, ships: int) -> Forts:
    """
    Fort.TakeBall for every ball of the step: a ball that struck target `ships + f` takes its damage over
    the fort's strength off fort f's health, down to 0, where the fort is silenced.
    `struck` is each ball's target (-1 for none; the ships first), `damage` the ball's own, `ships` their count.
    """
    on_fort = struck[None, :] == ships + jnp.arange(N_FORTS)[:, None]
    taken = jnp.sum(jnp.where(on_fort, damage[None, :] / FORT.strength, 0.0), axis=1)
    return forts._replace(health=jnp.maximum(forts.health - taken, 0.0))
