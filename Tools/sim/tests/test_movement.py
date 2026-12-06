"""ShipController.Tick, worked out by hand at dt = 1/30 s."""

import jax
import jax.numpy as jnp
import pytest

from sim.env import run_physics
from sim.state import make_state
from sim.types import BRIG, SLOOP

run = jax.jit(run_physics, static_argnums=4)


def alone(ship_type, yaw_deg=0.0):
    return make_state([ship_type], [0], [0.0], [0.0], [yaw_deg])


@pytest.mark.parametrize(
    ("ship_type", "half_way", "full"),
    [
        # Sloop: MoveTowards by Acceleration * dt = 4/30 m/s a step; 8 m/s after 8 / (4/30) = 60 steps = 2 s.
        (SLOOP, (30, 4.0), (60, 8.0)),
        # Brig: 2/30 m/s a step; 7 m/s after 7 / (2/30) = 105 steps = 3.5 s.
        (BRIG, (30, 2.0), (105, 7.0)),
    ],
)
def test_full_throttle_from_rest(ship_type, half_way, full):
    key = jax.random.key(0)
    state, _ = run(key, alone(ship_type), jnp.ones(1), jnp.zeros(1), half_way[0])
    assert float(state.ships.speed[0]) == pytest.approx(half_way[1], abs=1e-4)
    state, _ = run(key, alone(ship_type), jnp.ones(1), jnp.zeros(1), full[0] - 1)
    assert float(state.ships.speed[0]) < full[1] - 0.01
    state, _ = run(key, alone(ship_type), jnp.ones(1), jnp.zeros(1), full[0])
    assert float(state.ships.speed[0]) == pytest.approx(full[1], abs=1e-4)
    state, _ = run(key, alone(ship_type), jnp.ones(1), jnp.zeros(1), full[0] + 30)
    assert float(state.ships.speed[0]) == pytest.approx(full[1], abs=1e-4)


@pytest.mark.parametrize("throttle", [0.0, 1.0])
@pytest.mark.parametrize(("ship_type", "rate_deg"), [(BRIG, 20.0), (SLOOP, 30.0)])
def test_full_rudder_turn_rate(ship_type, rate_deg, throttle):
    # Smoothed steering after n steps of full rudder: s_n = 1 - (1 - 6/30)^n = 1 - 0.8^n.
    # After 90 steps 0.8^90 is about 2e-9, so the next 30 steps (1 s) turn YawRateDeg * 1 s,
    # at any speed: the turn does not depend on it.
    key = jax.random.key(0)
    settled, _ = run(key, alone(ship_type), jnp.full(1, throttle), jnp.ones(1), 90)
    later, _ = run(key, settled, jnp.full(1, throttle), jnp.ones(1), 30)
    turned = float(jnp.degrees(later.ships.yaw[0] - settled.ships.yaw[0]))
    assert turned == pytest.approx(rate_deg, abs=1e-3)
    if throttle == 0.0:
        assert float(later.ships.x[0]) == 0.0
        assert float(later.ships.z[0]) == 0.0


def test_masts_lost_lower_top_speed():
    # SpeedFactor = max(0.6, Lerp(0.6, 1, health) - 0.4 * lost share): a whole brig with 1 of
    # its 2 masts down makes 1 - 0.4 * 0.5 = 0.8 of 7 m/s = 5.6 m/s.
    state = alone(BRIG)
    state = state._replace(ships=state.ships._replace(masts_lost=jnp.ones(1, dtype=jnp.int32)))
    state, _ = run(jax.random.key(0), state, jnp.ones(1), jnp.zeros(1), 150)
    assert float(state.ships.speed[0]) == pytest.approx(5.6, abs=1e-4)
