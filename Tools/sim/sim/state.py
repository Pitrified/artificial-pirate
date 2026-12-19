"""The simulator's state, a struct of arrays: one row per ship, per battery, per ball.

Shapes are fixed: `n` ships per scenario, 4 batteries per ship (Battery.cs), `N_BALLS` balls.
Positions are Unity's: x to the right, y up, z ahead at yaw 0; yaw in radians, clockwise
seen from above (Unity's sign), so the bow points along (sin yaw, cos yaw) in (x, z).
"""

from __future__ import annotations

from typing import NamedTuple

import jax.numpy as jnp

from .types import BEARINGS_DEG

DT = 1.0 / 30.0
PHYSICS_PER_DECISION = 3
N_BALLS = 64
N_BATTERIES = len(BEARINGS_DEG)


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


class SimState(NamedTuple):
    """Everything one environment carries from step to step."""

    ships: Ships
    batteries: Batteries
    balls: Balls
    shots: jnp.ndarray  # per ship: balls launched
    hits: jnp.ndarray  # per ship: balls of its that struck another hull
    battery_hits: jnp.ndarray  # (ships, 4): those hits by the battery that fired them
    dropped: jnp.ndarray  # shots dropped because the pool was full
    groundings: jnp.ndarray  # per ship: the steps it ran aground (each a blow, harmful or not)
    time: jnp.ndarray  # seconds simulated


def make_state(types, sides, x, z, yaw_deg) -> SimState:
    """A fresh state: ships at rest, whole, loaded, at the given places; no ball flying."""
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
        shots=jnp.zeros(n, dtype=jnp.int32),
        hits=jnp.zeros(n, dtype=jnp.int32),
        battery_hits=jnp.zeros((n, N_BATTERIES), dtype=jnp.int32),
        dropped=jnp.zeros((), dtype=jnp.int32),
        groundings=jnp.zeros(n, dtype=jnp.int32),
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
