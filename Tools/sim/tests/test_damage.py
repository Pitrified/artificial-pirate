"""ShipDamage.Hit and Tick, and ShipMasts' break draw, worked out by hand."""

import jax
import jax.numpy as jnp
import pytest

from sim import damage
from sim.env import run_physics
from sim.state import make_state
from sim.types import BRIG, SLOOP, TYPES

run = jax.jit(run_physics, static_argnums=4)
hit = jax.jit(damage.apply_hits)


def raw(firer, target):
    """Broadside.TakeBall: the firer's ball damage over the target's hull strength."""
    return float(TYPES.ball_damage[firer] / TYPES.hull_strength[target])


@pytest.mark.parametrize(
    ("firer", "target", "per_hit", "to_sink"),
    [
        # 0.06 / 1: after 16 hits 1 - 0.96 = 0.04 is left; the 17th takes min(0.06, 0.04) and sinks it.
        (BRIG, SLOOP, 0.06, 17),
        # 0.06 / 1.6 = 0.0375: after 26 hits 0.025 is left; the 27th sinks it.
        (SLOOP, BRIG, 0.0375, 27),
    ],
)
def test_hits_to_sink(firer, target, per_hit, to_sink):
    assert raw(firer, target) == pytest.approx(per_hit, rel=1e-6)
    ships = make_state([target], [1], [0.0], [0.0], [0.0]).ships
    struck = jnp.zeros(1, dtype=jnp.int32)
    amount = jnp.full(1, raw(firer, target))
    for k in range(to_sink - 1):
        ships = hit(jax.random.key(k), ships, struck, amount)
    assert not bool(ships.sinking[0])
    assert float(ships.health[0]) == pytest.approx(1.0 - (to_sink - 1) * per_hit, abs=1e-5)
    ships = hit(jax.random.key(to_sink), ships, struck, amount)
    assert bool(ships.sinking[0])
    assert float(ships.health[0]) == 0.0


def test_hits_in_one_step_are_taken_in_order():
    # 16 and 17 brig balls striking a sloop in the same step: the same as one after another.
    ships = make_state([SLOOP], [1], [0.0], [0.0], [0.0]).ships
    for count, sinks in ((16, False), (17, True)):
        struck = jnp.zeros(count, dtype=jnp.int32)
        amount = jnp.full(count, raw(BRIG, SLOOP))
        after = hit(jax.random.key(0), ships, struck, amount)
        assert bool(after.sinking[0]) == sinks
        assert float(after.health[0]) == pytest.approx(0.04 if count == 16 else 0.0, abs=1e-5)


def test_mast_break_chance():
    # A brig ball on a whole sloop: 0.06 taken, health 0.94 after.
    # Chance = Lerp(0.5, 0.05, 0.94) * min(1, 0.06 / 0.15) = (0.5 - 0.45 * 0.94) * 0.4 = 0.0308.
    ships = make_state([SLOOP], [1], [0.0], [0.0], [0.0]).ships
    struck = jnp.zeros(1, dtype=jnp.int32)
    amount = jnp.full(1, raw(BRIG, SLOOP))
    keys = jax.random.split(jax.random.key(7), 40000)
    lost = jax.vmap(lambda k: damage.apply_hits(k, ships, struck, amount).masts_lost[0])(keys)
    share = float(jnp.mean(lost))
    # Binomial standard error at 40000 draws is about 0.00086; four of them.
    assert share == pytest.approx(0.0308, abs=0.0035)


def test_sinking_ship_stops_answering_and_is_gone_after_8_s():
    # A sinking ship gets zero input: from 8 m/s it slows by 4/30 a step, stopped after 60 steps.
    # It goes under by (1/30) / 8 = 1/240 a step: still there after 236 steps (7.87 s), gone by 242 (8.07 s).
    state = make_state([SLOOP], [1], [0.0], [0.0], [0.0])
    ships = state.ships._replace(speed=jnp.full(1, 8.0), health=jnp.zeros(1), sinking=jnp.ones(1, dtype=bool))
    state = state._replace(ships=ships)
    key = jax.random.key(0)
    full = (jnp.ones(1), jnp.ones(1))
    after, _ = run(key, state, *full, 30)
    assert float(after.ships.speed[0]) == pytest.approx(4.0, abs=1e-4)
    assert float(after.ships.yaw[0]) == 0.0
    after, _ = run(key, state, *full, 60)
    assert float(after.ships.speed[0]) == pytest.approx(0.0, abs=1e-4)
    after, _ = run(key, state, *full, 236)
    assert bool(after.ships.alive[0])
    after, _ = run(key, state, *full, 242)
    assert not bool(after.ships.alive[0])
