"""The simulator's state, a struct of arrays: one row per ship, per battery, per ball.

Shapes are fixed: `n` ships per scenario, 4 batteries per ship (Battery.cs), `N_BALLS` balls.
Positions are Unity's: x to the right, y up, z ahead at yaw 0; yaw in radians, clockwise
seen from above (Unity's sign), so the bow points along (sin yaw, cos yaw) in (x, z).
"""

from __future__ import annotations

from typing import NamedTuple

import jax.numpy as jnp

from .types import BEARINGS_DEG, FORT

DT = 1.0 / 30.0
PHYSICS_PER_DECISION = 3
N_BALLS = 64
N_BATTERIES = len(BEARINGS_DEG)
# The fort slots of an environment: the export's patches hold 1 to 4 forts.
N_FORTS = 4
# Every fort fights on the pirates' side, which is the brig's, side 0, in every scenario.
FORT_SIDE = 0


class Ships(NamedTuple):
    """One row per ship."""

    x: jnp.ndarray
    z: jnp.ndarray
    yaw: jnp.ndarray
    speed: jnp.ndarray
    steering: jnp.ndarray  # the smoothed steering, ShipController._smoothedSteering
    health: jnp.ndarray
    masts_lost: jnp.ndarray
    sinking: jnp.ndarray
    sink_progress: jnp.ndarray  # 0 to 1 over the type's sink seconds
    alive: jnp.ndarray  # false once sunk: the game turns the ship off
    type: jnp.ndarray
    side: jnp.ndarray
    look_timer: jnp.ndarray  # Broadside._lookTimer


class Batteries(NamedTuple):
    """One row per ship and battery: (ships, 4)."""

    timer: jnp.ndarray
    firing: jnp.ndarray
    next_step: jnp.ndarray
    target: jnp.ndarray  # a ship index, -1 for none


class Balls(NamedTuple):
    """The pool of balls in flight, one row per slot."""

    start: jnp.ndarray  # (N_BALLS, 3)
    velocity: jnp.ndarray  # (N_BALLS, 3)
    last: jnp.ndarray  # (N_BALLS, 3), where the ball was a step ago
    age: jnp.ndarray
    firer: jnp.ndarray
    battery: jnp.ndarray  # the firer's battery it was fired from
    damage: jnp.ndarray  # the firer's ball damage
    live: jnp.ndarray


class Forts(NamedTuple):
    """One row per fort slot; a slot with no fort (`present` false) does nothing and is nothing's target."""

    x: jnp.ndarray
    z: jnp.ndarray
    yaw: jnp.ndarray  # its facing (+Z), clockwise from north, radians
    present: jnp.ndarray
    health: jnp.ndarray  # 1 whole, 0 silenced
    look_timer: jnp.ndarray  # Fort._lookTimer
    gap_timer: jnp.ndarray  # Fort._gapTimer: until the next gun may fire
    next_gun: jnp.ndarray  # Fort._nextGun
    reload: jnp.ndarray  # (N_FORTS, guns): each gun's reload left
    target: jnp.ndarray  # a ship index, -1 for none


class SimState(NamedTuple):
    """Everything one environment carries from step to step."""

    ships: Ships
    batteries: Batteries
    balls: Balls
    forts: Forts
    shots: jnp.ndarray  # per ship: balls launched
    hits: jnp.ndarray  # per ship: balls of its that struck another hull
    battery_hits: jnp.ndarray  # (ships, 4): those hits by the battery that fired them
    dropped: jnp.ndarray  # shots dropped because the pool was full
    groundings: jnp.ndarray  # per ship: the steps it ran aground (each a blow, harmful or not)
    ground_damage: jnp.ndarray  # per ship: the health lost to those blows
    time: jnp.ndarray  # seconds simulated


def make_forts(x=(), z=(), yaw_deg=()) -> Forts:
    """Fort slots: the given forts whole and loaded, the rest of the N_FORTS slots empty."""
    count = len(x)
    pad = N_FORTS - count
    zeros = jnp.zeros(N_FORTS, dtype=jnp.float32)
    return Forts(
        x=jnp.pad(jnp.asarray(x, dtype=jnp.float32), (0, pad)),
        z=jnp.pad(jnp.asarray(z, dtype=jnp.float32), (0, pad)),
        yaw=jnp.pad(jnp.radians(jnp.asarray(yaw_deg, dtype=jnp.float32)), (0, pad)),
        present=jnp.arange(N_FORTS) < count,
        health=jnp.ones(N_FORTS, dtype=jnp.float32),
        look_timer=zeros,
        gap_timer=zeros,
        next_gun=jnp.zeros(N_FORTS, dtype=jnp.int32),
        reload=jnp.zeros((N_FORTS, FORT.guns.shape[0]), dtype=jnp.float32),
        target=jnp.full(N_FORTS, -1, dtype=jnp.int32),
    )


def make_state(types, sides, x, z, yaw_deg, forts: Forts | None = None) -> SimState:
    """A fresh state: ships at rest, whole, loaded, at the given places; no ball flying; no fort unless given."""
    types = jnp.asarray(types, dtype=jnp.int32)
    n = types.shape[0]
    zeros = jnp.zeros(n, dtype=jnp.float32)
    ships = Ships(
        x=jnp.asarray(x, dtype=jnp.float32),
        z=jnp.asarray(z, dtype=jnp.float32),
        yaw=jnp.radians(jnp.asarray(yaw_deg, dtype=jnp.float32)),
        speed=zeros,
        steering=zeros,
        health=jnp.ones(n, dtype=jnp.float32),
        masts_lost=jnp.zeros(n, dtype=jnp.int32),
        sinking=jnp.zeros(n, dtype=bool),
        sink_progress=zeros,
        alive=jnp.ones(n, dtype=bool),
        type=types,
        side=jnp.asarray(sides, dtype=jnp.int32),
        look_timer=zeros,
    )
    batteries = Batteries(
        timer=jnp.zeros((n, N_BATTERIES), dtype=jnp.float32),
        firing=jnp.zeros((n, N_BATTERIES), dtype=bool),
        next_step=jnp.zeros((n, N_BATTERIES), dtype=jnp.int32),
        target=jnp.full((n, N_BATTERIES), -1, dtype=jnp.int32),
    )
    balls = Balls(
        start=jnp.zeros((N_BALLS, 3), dtype=jnp.float32),
        velocity=jnp.zeros((N_BALLS, 3), dtype=jnp.float32),
        last=jnp.zeros((N_BALLS, 3), dtype=jnp.float32),
        age=jnp.zeros(N_BALLS, dtype=jnp.float32),
        firer=jnp.full(N_BALLS, -1, dtype=jnp.int32),
        battery=jnp.full(N_BALLS, -1, dtype=jnp.int32),
        damage=jnp.zeros(N_BALLS, dtype=jnp.float32),
        live=jnp.zeros(N_BALLS, dtype=bool),
    )
    return SimState(
        ships=ships,
        batteries=batteries,
        balls=balls,
        forts=make_forts() if forts is None else forts,
        shots=jnp.zeros(n, dtype=jnp.int32),
        hits=jnp.zeros(n, dtype=jnp.int32),
        battery_hits=jnp.zeros((n, N_BATTERIES), dtype=jnp.int32),
        dropped=jnp.zeros((), dtype=jnp.int32),
        groundings=jnp.zeros(n, dtype=jnp.int32),
        ground_damage=zeros,
        time=jnp.zeros((), dtype=jnp.float32),
    )


def forward(yaw):
    """The bow's direction on the water, (x, z)."""
    return jnp.sin(yaw), jnp.cos(yaw)


def right(yaw):
    """The starboard direction on the water, (x, z): the hull's local +x."""
    return jnp.cos(yaw), -jnp.sin(yaw)


def afloat(ships: Ships):
    """Broadside.Afloat: still on, and not sinking. Only such a ship fires or is a target."""
    return ships.alive & ~ships.sinking


def fort_can_fight(forts: Forts):
    """Fort.CanFight: there, and not silenced. Only such a fort fires or is a target."""
    return forts.present & (forts.health > 0.0)
