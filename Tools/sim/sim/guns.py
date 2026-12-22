"""Broadside.Tick: the look for a target, the volley's steps, and each shot's aim, lead and scatter.

All four batteries of Battery.cs are kept; a type with no guns in one (the sloop's and the
brig's bow and stern) never targets with it.
Every gun's shot is computed each step and masked by whether it fires.
With forts (on terrain) the targets are the ships, then the fort slots: a target index from the
number of ships on is a fort, aimed at as Fort.AimPoint does and not moving.
"""

from __future__ import annotations

import jax
import jax.numpy as jnp

from .movement import velocity
from .state import DT, FORT_SIDE, N_FORTS, Batteries, Forts, Ships, afloat, fort_can_fight, forward, right
from .types import BEARINGS_DEG, FORT, GUNNERY, TYPES

# Broadside.LeadIterations: the still-target solve runs this many times plus one.
LEAD_ITERATIONS = 2
# Below Mathf.Epsilon the game refuses to solve; float32 on the GPU flushes that denormal to 0,
# so a small distance stands in for it.
MIN_DISTANCE = 1e-6

BEARINGS = jnp.radians(jnp.asarray(BEARINGS_DEG, dtype=jnp.float32))
ARCS = jnp.radians(
    jnp.asarray([GUNNERY.arc_deg, GUNNERY.arc_deg, GUNNERY.chase_arc_deg, GUNNERY.chase_arc_deg], dtype=jnp.float32)
)


class VolleyGapTooShort(ValueError):
    """The volley gap is not longer than the physics step, so a step could fire two guns of a row."""


# Broadside.Step loops while the timer is out; with the gap longer than a step it fires at
# most one step of the volley per physics step, which is what the code below does.
if GUNNERY.volley_gap <= DT:
    raise VolleyGapTooShort(f"volley gap {GUNNERY.volley_gap} s is not longer than the step {DT} s")


def wrap(angle):
    """An angle in radians brought into [-pi, pi)."""
    return (angle + jnp.pi) % (2.0 * jnp.pi) - jnp.pi


def ranges_and_arcs(ships: Ships, forts: Forts | None = None):
    """
    The flat distance from each ship's origin to each target's, (ships, targets), and whether each
    target is within range and within each battery's arc, (ships, 4, targets): Broadside.InArc.
    The targets are the ships, then the fort slots when `forts` is given (measured to the fort's root).
    """
    tx, tz = ships.x, ships.z
    if forts is not None:
        tx, tz = jnp.concatenate([tx, forts.x]), jnp.concatenate([tz, forts.z])
    dx = tx[None, :] - ships.x[:, None]
    dz = tz[None, :] - ships.z[:, None]
    distance = jnp.sqrt(dx * dx + dz * dz)
    heading = jnp.arctan2(dx, dz)
    bearing = ships.yaw[:, None] + BEARINGS[None, :]
    off = jnp.abs(wrap(heading[:, None, :] - bearing[:, :, None]))
    in_arc = (distance[:, None, :] <= GUNNERY.range) & (off <= ARCS[None, :, None])
    return distance, in_arc


def look(ships: Ships, distance, in_arc, forts: Forts | None = None):
    """
    Broadside.Look: each battery's nearest target of another side that can fight, within its range and arc, or -1.
    A ship on the forts' side does not target a fort.
    """
    enemy = (ships.side[:, None] != ships.side[None, :]) & afloat(ships)[None, :]
    if forts is not None:
        hostile = (ships.side != FORT_SIDE)[:, None] & fort_can_fight(forts)[None, :]
        enemy = jnp.concatenate([enemy, hostile], axis=1)
    has_guns = TYPES.volley_steps[ships.type] > 0
    candidate = in_arc & enemy[:, None, :] & has_guns[:, :, None]
    nearest = jnp.argmin(jnp.where(candidate, distance[:, None, :], jnp.inf), axis=-1)
    return jnp.where(jnp.any(candidate, axis=-1), nearest, -1).astype(jnp.int32)


def solve_still(fx, fy, fz, tx, ty, tz):
    """Broadside.SolveStill: the low-arc velocity from a point onto a still one, its flight time, and whether it reaches."""
    speed = GUNNERY.muzzle_speed
    g = GUNNERY.gravity
    flat_x = tx - fx
    flat_z = tz - fz
    d = jnp.sqrt(flat_x * flat_x + flat_z * flat_z)
    h = ty - fy
    v2 = speed * speed
    root = v2 * v2 - g * (g * d * d + 2.0 * h * v2)
    ok = (d >= MIN_DISTANCE) & (root >= 0.0)
    d = jnp.maximum(d, MIN_DISTANCE)
    angle = jnp.arctan((v2 - jnp.sqrt(jnp.maximum(root, 0.0))) / (g * d))
    cos = jnp.cos(angle)
    time = d / (speed * cos)
    vx = flat_x / d * (speed * cos)
    vz = flat_z / d * (speed * cos)
    vy = speed * jnp.sin(angle)
    return (vx, vy, vz), time, ok


def solve(fx, fy, fz, tx, ty, tz, tvx, tvz):
    """Broadside.Solve: the still solve on a lead point moved by the target's velocity over the flight time, three times."""
    lead_x, lead_z = tx, tz
    ok = True
    for _ in range(LEAD_ITERATIONS + 1):
        v, time, ok_i = solve_still(fx, fy, fz, lead_x, ty, lead_z)
        ok = ok & ok_i
        lead_x = tx + tvx * time
        lead_z = tz + tvz * time
    return v, ok


def within_arc(vx, vz, bearing, arc):
    """Broadside.WithinArc: the flat heading held within `arc` of `bearing`, its flat length kept."""
    flat = jnp.sqrt(vx * vx + vz * vz)
    off = jnp.clip(wrap(jnp.arctan2(vx, vz) - bearing), -arc, arc)
    heading = bearing + off
    return jnp.sin(heading) * flat, jnp.cos(heading) * flat


def scatter(v, stray, across, u_pitch, u_yaw):
    """
    Broadside.Scatter: turned up to `stray` either way about `across` (the hull's right), then
    about the vertical; uniform draws in [0, 1).
    The rotation's handedness is the right-handed one, Unity's is left-handed: the draws are
    symmetric about 0, so the spread is the same.
    """
    vx, vy, vz = v
    kx, kz = across
    pitch = (2.0 * u_pitch - 1.0) * stray
    c, s = jnp.cos(pitch), jnp.sin(pitch)
    # Rodrigues about the unit axis (kx, 0, kz).
    cross_x, cross_y, cross_z = -kz * vy, kz * vx - kx * vz, kx * vy
    dot = kx * vx + kz * vz
    px = vx * c + cross_x * s + kx * dot * (1.0 - c)
    py = vy * c + cross_y * s
    pz = vz * c + cross_z * s + kz * dot * (1.0 - c)
    yaw = (2.0 * u_yaw - 1.0) * stray
    cy, sy = jnp.cos(yaw), jnp.sin(yaw)
    # A turn by +yaw raises the heading atan2(x, z), as Quaternion.AngleAxis about up does.
    return px * cy + pz * sy, py, -px * sy + pz * cy


def ship_aim(ships: Ships, j, u_along):
    """
    The aim point on ship(s) `j`: on the centreline at half the freeboard, `u_along` (a draw in [0, 1))
    spread over GUNNERY.aim_along_length of the half length; and the ship's velocity, the lead's.
    Returns x, y, z, vx, vz.
    """
    t = ships.type[j]
    tfx, tfz = forward(ships.yaw[j])
    along = (2.0 * u_along - 1.0) * GUNNERY.aim_along_length * TYPES.half_length[t]
    ax = ships.x[j] + tfx * along
    az = ships.z[j] + tfz * along
    ay = jnp.broadcast_to(TYPES.freeboard[t] * 0.5, ax.shape)
    tvx, tvz = velocity(ships)
    return ax, ay, az, tvx[j], tvz[j]


def fort_aim(forts: Forts, f, u_along):
    """
    Fort.AimPoint on fort(s) `f`: across the box's width at the aim height, `u_along` spread over
    GUNNERY.aim_along_length of the half width off the box's middle, which stands inland of the root.
    Returns x, y, z.
    """
    along = (2.0 * u_along - 1.0) * GUNNERY.aim_along_length
    lateral = FORT.box_centre[0] + along * FORT.box_size[0] * 0.5
    depth = FORT.box_centre[2]
    rx, rz = right(forts.yaw[f])
    fx, fz = forward(forts.yaw[f])
    return (
        forts.x[f] + rx * lateral + fx * depth,
        jnp.broadcast_to(FORT.aim_height, along.shape),
        forts.z[f] + rz * lateral + fz * depth,
    )


def tick(key, ships: Ships, batteries: Batteries, dt, forts: Forts | None = None):
    """
    One step of every ship's batteries; with `forts`, the fort slots are targets after the ships.

    Returns the ships (their look timers), the batteries, and the shots of this step:
    a mask (ships, 4, guns) of the guns that fire, their muzzles and their velocities (ships, 4, guns, 3).
    """
    own_afloat = afloat(ships)
    distance, in_arc = ranges_and_arcs(ships, forts)

    look_timer = ships.look_timer - dt
    looking = look_timer <= 0.0
    look_timer = jnp.where(looking, GUNNERY.look_seconds, look_timer)
    target = jnp.where(looking[:, None], look(ships, distance, in_arc, forts), batteries.target)

    # Broadside.Step.
    timer = batteries.timer - dt
    start = ~batteries.firing & (timer <= 0.0) & (target >= 0)
    firing = batteries.firing | start
    next_step = jnp.where(start, 0, batteries.next_step)
    timer = jnp.where(start, 0.0, timer)
    due = firing & (timer <= 0.0)
    safe_target = jnp.maximum(target, 0)
    target_in_arc = jnp.take_along_axis(in_arc, safe_target[:, :, None], axis=2)[:, :, 0]
    can_fight = afloat(ships) if forts is None else jnp.concatenate([afloat(ships), fort_can_fight(forts)])
    target_ok = (target >= 0) & can_fight[safe_target] & target_in_arc
    fire_now = due & target_ok
    step_fired = next_step
    next_step = jnp.where(fire_now, next_step + 1, next_step)
    timer = jnp.where(fire_now, timer + GUNNERY.volley_gap, timer)
    end = (due & ~target_ok) | (fire_now & (next_step >= TYPES.volley_steps[ships.type]))
    firing = firing & ~end
    timer = jnp.where(end, GUNNERY.reload_seconds, timer)

    # A ship that is not afloat clears its targets and volleys and keeps its timers.
    keep = own_afloat[:, None]
    batteries = Batteries(
        timer=jnp.where(keep, timer, batteries.timer),
        firing=jnp.where(keep, firing, False),
        next_step=jnp.where(keep, next_step, batteries.next_step),
        target=jnp.where(keep, target, -1),
    )
    ships = ships._replace(look_timer=jnp.where(own_afloat, look_timer, ships.look_timer))

    # Broadside.FireStep: gun `step` of each row.
    t = ships.type
    fire = (fire_now & keep)[:, :, None] & TYPES.gun_mask[t] & (TYPES.gun_step[t] == step_fired[:, :, None])

    # Broadside.Fire, for every gun: the muzzle in the world.
    local = TYPES.guns[t]
    rx, rz = right(ships.yaw)
    fx, fz = forward(ships.yaw)

    def ex(a):
        """(ships,) to (ships, 1, 1)."""
        return a[:, None, None]

    mx = ex(ships.x) + ex(rx) * local[..., 0] + ex(fx) * local[..., 2]
    my = local[..., 1]
    mz = ex(ships.z) + ex(rz) * local[..., 0] + ex(fz) * local[..., 2]

    # The aim point and the lead's velocity: a ship's, or a fort's box, which does not move.
    n = ships.x.shape[0]
    u = jax.random.uniform(key, (*fire.shape, 3))
    ship = jnp.minimum(safe_target, n - 1)[:, :, None]
    ax, ay, az, tvx, tvz = ship_aim(ships, ship, u[..., 0])
    if forts is not None:
        at_fort = (safe_target >= n)[:, :, None]
        fort = jnp.clip(safe_target - n, 0, N_FORTS - 1)[:, :, None]
        fx_, fy_, fz_ = fort_aim(forts, fort, u[..., 0])
        ax, ay, az = jnp.where(at_fort, fx_, ax), jnp.where(at_fort, fy_, ay), jnp.where(at_fort, fz_, az)
        tvx, tvz = jnp.where(at_fort, 0.0, tvx), jnp.where(at_fort, 0.0, tvz)
    v, ok = solve(mx, my, mz, ax, ay, az, tvx, tvz)

    bearing = (ships.yaw[:, None] + BEARINGS[None, :])[:, :, None]
    arc = ARCS[None, :, None]
    vx, vz = within_arc(v[0], v[2], bearing, arc)
    stray = jnp.radians(GUNNERY.spread_deg) * jnp.clip(
        jnp.sqrt((ax - mx) ** 2 + (az - mz) ** 2) / GUNNERY.range, 0.0, 1.0
    )
    vx, vy, vz = scatter((vx, v[1], vz), stray, (ex(rx), ex(rz)), u[..., 1], u[..., 2])

    muzzles = jnp.stack([mx, my, mz], axis=-1)
    velocities = jnp.stack([vx, vy, vz], axis=-1)
    return ships, batteries, fire & ok, muzzles, velocities
