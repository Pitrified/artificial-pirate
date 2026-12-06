"""Cannonballs: the hull test, the firer's own hull, the pool."""

import jax
import jax.numpy as jnp

from sim import balls
from sim.state import N_BALLS, make_state
from sim.types import BRIG, SLOOP, STARBOARD


def fly_through(firer):
    """A ball from 10 m to port of a brig at the origin, flat at 60 m/s to starboard through its hull."""
    state = make_state([BRIG, SLOOP], [0, 1], [0.0, 500.0], [0.0, 0.0], [0.0, 0.0])
    pool, _, _ = balls.launch(
        state.balls,
        jnp.asarray([True]),
        jnp.asarray([[-10.0, 1.0, 0.0]]),
        jnp.asarray([[60.0, 0.0, 0.0]]),
        jnp.asarray([firer], dtype=jnp.int32),
        jnp.asarray([STARBOARD], dtype=jnp.int32),
        jnp.asarray([0.06]),
    )
    # Steps of 2 m: it reaches the brig's side (x = -4.9) in the third step, at y = 0.95, inside
    # the box; with no hull struck, it falls the 1 m to the water by 0.45 s, step 14.
    struck_any = []
    for _ in range(20):
        pool, struck = balls.fly(pool, state.ships, 1.0 / 30.0)
        struck_any.append(int(struck[0]))
    return struck_any


def test_ball_does_not_hit_its_own_firer():
    assert all(s == -1 for s in fly_through(firer=0))


def test_ball_hits_another_ships_hull():
    struck = fly_through(firer=1)
    assert 0 in struck
    assert struck.index(0) == 2


def test_full_pool_drops_the_shot():
    state = make_state([BRIG], [0], [0.0], [0.0], [0.0])
    n = N_BALLS + 6
    pool, flies, dropped = balls.launch(
        state.balls,
        jnp.ones(n, dtype=bool),
        jnp.zeros((n, 3)),
        jnp.ones((n, 3)),
        jnp.zeros(n, dtype=jnp.int32),
        jnp.zeros(n, dtype=jnp.int32),
        jnp.full(n, 0.06),
    )
    assert int(pool.live.sum()) == N_BALLS
    assert int(flies.sum()) == N_BALLS
    assert int(dropped) == 6
    assert jax.device_get(flies[-6:]).tolist() == [False] * 6
