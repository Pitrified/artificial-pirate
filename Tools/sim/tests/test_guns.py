"""Broadside: targeting, the volley's rhythm, the reload, and the hit rate, worked out by hand."""

import math

import jax
import jax.numpy as jnp
import numpy as np
import pytest

from sim.env import run_physics
from sim.state import make_state
from sim.types import BRIG, PORT, SLOOP, STARBOARD

run = jax.jit(run_physics, static_argnums=4)


def brig_and_sloop(bearing_deg, distance):
    """
    A still brig at the origin, bow to +z, and a sloop `distance` m away at `bearing_deg` off
    the brig's bow, its own bow pointed at the brig: the brig is dead ahead of the sloop,
    outside its broadside arcs, and the sloop has no chasers, so only the brig fires.
    """
    b = math.radians(bearing_deg)
    x, z = distance * math.sin(b), distance * math.cos(b)
    return make_state([BRIG, SLOOP], [0, 1], [0.0, x], [0.0, z], [0.0, bearing_deg + 180.0])


def brig_shot_steps(state, steps):
    _, (shots, _) = run(jax.random.key(0), state, jnp.zeros(2), jnp.zeros(2), steps)
    per_step = np.diff(np.concatenate([[0], np.asarray(shots[:, 0])]))
    return per_step


def test_volley_then_reload():
    # The first step looks (the look timer starts at 0), finds the sloop and starts the volley:
    # gun 0 fires at step 0 and the timer is set to 0.12 s. The timer then falls by 1/30 a step
    # and a gun fires whenever it is out, so gun k fires at the first step at or after k * 0.12 s:
    # ceil(3.6 k) = 0, 4, 8, 11, 15, 18, 22, 26, 29 (the 18 can land on 19 by rounding).
    # Nine guns in one row: nine steps, the last at step 29 (0.97 s), then the timer is set to 5 s,
    # out after 150 more steps: the next volley at step 179 (or 180 by rounding).
    per_step = brig_shot_steps(brig_and_sloop(90.0, 40.0), 185)
    fired = np.nonzero(per_step)[0]
    assert per_step.max() == 1
    assert fired[:9].tolist()[:5] == [0, 4, 8, 11, 15]
    assert fired[5] in (18, 19)
    assert fired[6:9].tolist() == [22, 26, 29]
    assert fired[9] in (179, 180)
    assert per_step[30:179].sum() == 0


@pytest.mark.parametrize(
    ("bearing_deg", "distance", "fires"),
    [
        (115.0, 50.0, False),  # 25 degrees aft of the beam: 5 outside the 20 degree arc
        (65.0, 50.0, False),  # 25 degrees forward of the beam
        (105.0, 50.0, True),  # 15 degrees aft: inside
        (90.0, 91.0, False),  # abeam, past the 90 m range
        (90.0, 89.0, True),  # abeam, inside it
        (270.0, 50.0, True),  # to port
    ],
)
def test_arc_and_range(bearing_deg, distance, fires):
    per_step = brig_shot_steps(brig_and_sloop(bearing_deg, distance), 60)
    assert (per_step.sum() > 0) == fires


def test_hits_counted_by_battery():
    # A sloop 30 m off the brig's port beam, its bow at the brig: only the brig's port side bears,
    # and at 30 m all its volley strikes (test_hit_rate_near_and_far); each hit is counted on port.
    final, _ = run(jax.random.key(0), brig_and_sloop(-90.0, 30.0), jnp.zeros(2), jnp.zeros(2), 75)
    assert int(final.hits[0]) >= 8
    assert int(final.battery_hits[0, PORT]) == int(final.hits[0])
    assert int(final.battery_hits[0, STARBOARD]) == 0
    assert int(final.battery_hits[1].sum()) == int(final.hits[1]) == 0


def volley_hit_rate(distance, target_speed, target_steering, seeds=64):
    """One brig volley at a brig abeam, starting on a parallel course, over many seeds: hits over shots."""
    state = make_state([BRIG, BRIG], [0, 1], [0.0, distance], [0.0, 0.0], [0.0, 0.0])
    state = state._replace(ships=state.ships._replace(speed=jnp.asarray([0.0, target_speed])))
    throttle = jnp.asarray([0.0, target_speed / 7.0])

    def one(key):
        # 75 steps: the volley's 0.97 s and the last ball's flight (85 m at about 60 m/s: 1.5 s).
        final, _ = run_physics(key, state, throttle, jnp.asarray([0.0, target_steering]), 75)
        return final.shots[0], final.hits[0]

    shots, hits = jax.jit(jax.vmap(one))(jax.random.split(jax.random.key(3), seeds))
    return int(hits.sum()) / int(shots.sum()), int(shots.sum())


def test_hit_rate_near_and_far():
    # At 30 m the scatter is at most 2.5 * 30 / 90 = 0.83 degrees (0.4 m at the target), and the
    # aim is spread over 0.6 of the brig's 16.85 m half length, so every ball should strike the hull.
    near, near_shots = volley_hit_rate(30.0, 0.0, 0.0)
    # At 85 m the scatter is up to 2.5 * 85 / 90 = 2.4 degrees (3.5 m at the target). Against a
    # brig holding a straight course at 7 m/s the lead is exact and the 3.5 m stays inside its
    # 16.85 m half length, so nearly all still strike (the pitch scatter turns the ball about the
    # firer's right axis, along which a broadside ball flies, so it hardly moves it); against one turning at 20 degrees a second
    # the straight-line lead is off by the curve of its 1.5 s of flight, so fewer.
    straight, straight_shots = volley_hit_rate(85.0, 7.0, 0.0)
    turning, turning_shots = volley_hit_rate(85.0, 7.0, 1.0)
    print(
        f"hit rate: 30 m still {near:.3f} of {near_shots}; 85 m at 7 m/s straight {straight:.3f} of {straight_shots},"
        f" turning {turning:.3f} of {turning_shots}"
    )
    assert near >= 0.95
    assert straight >= 0.9
    assert turning < near
