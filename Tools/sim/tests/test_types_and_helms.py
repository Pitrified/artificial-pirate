"""The asset reader, CircleHelm, and the station-keeper."""

import jax
import jax.numpy as jnp
import numpy as np
import pytest

from sim.env import STATION_DUEL, PirateEnv
from sim.helms import MIN_THROTTLE, SLOW_M, STATION_M, Circle, circle, sail, station
from sim.state import afloat, forward, make_state, right
from sim.types import BRIG, PORT, SLOOP, STARBOARD, TYPES


def test_reader_finds_guns_rows_and_masts():
    # SO_Ship_Sloop lists 6 starboard muzzles, SO_Ship_Brig 9, each one row stern to bow;
    # PF_Ship_Sloop's ShipMasts has 1 mast, PF_Ship_Brig's 2.
    assert TYPES.volley_steps[SLOOP].tolist() == [6, 6, 0, 0]
    assert TYPES.volley_steps[BRIG].tolist() == [9, 9, 0, 0]
    assert TYPES.masts.tolist() == [1, 2]
    # Port mirrors starboard in x.
    assert jnp.allclose(TYPES.guns[BRIG, PORT, :, 0], -TYPES.guns[BRIG, STARBOARD, :, 0])
    assert jnp.allclose(TYPES.guns[BRIG, PORT, :, 2], TYPES.guns[BRIG, STARBOARD, :, 2])


def test_circle_helm_on_its_circle():
    # On a 45 m circle round the origin at (45, 0), heading along it clockwise (yaw 180, to -z):
    # the aim 20 degrees ahead is (45 cos 20, -45 sin 20); the chord to it is 10 degrees off the
    # tangent, to starboard, so the helm is 10 / 30 = 1/3 over.
    ships = make_state([SLOOP], [1], [45.0], [0.0], [180.0]).ships
    helm = Circle(
        centre_x=jnp.zeros(1),
        centre_z=jnp.zeros(1),
        radius=jnp.full(1, 45.0),
        to_starboard=jnp.ones(1, dtype=bool),
        throttle=jnp.full(1, 0.5),
        straight=jnp.zeros(1, dtype=bool),
        station=jnp.zeros(1, dtype=bool),
    )
    throttle, steering = circle(ships, helm)
    assert float(throttle[0]) == 0.5
    assert float(steering[0]) == pytest.approx(1.0 / 3.0, abs=1e-4)
    # Round to port from the same place, heading along it the other way (yaw 0, to +z): the aim
    # is 10 degrees to port.
    ships = ships._replace(yaw=jnp.zeros(1))
    _, steering = circle(ships, helm._replace(to_starboard=jnp.zeros(1, dtype=bool)))
    assert float(steering[0]) == pytest.approx(-1.0 / 3.0, abs=1e-4)
    # Straight on: the rudder amidships wherever the circle is, the throttle held.
    throttle, steering = circle(ships, helm._replace(straight=jnp.ones(1, dtype=bool), throttle=jnp.full(1, 0.8)))
    assert float(throttle[0]) == pytest.approx(0.8)
    assert float(steering[0]) == 0.0


def test_station_helm_steers_for_the_point_abeam_on_the_ships_own_side():
    # The brig at the origin heading north: its starboard is +x, so the stations are (60, 0) and (-60, 0).
    # A sloop 200 m to starboard, heading north, has the aim 140 m to port, 90 degrees off:
    # hard over to port, full throttle.
    ships = make_state([BRIG, SLOOP, SLOOP], [0, 1, 1], [0.0, 200.0, -200.0], [0.0, 0.0, 0.0], [0.0, 0.0, 0.0]).ships
    throttle, steering = station(ships, 0)
    assert float(throttle[1]) == 1.0
    assert float(steering[1]) == -1.0
    # The one to port of the brig takes the port station, which is 140 m to starboard of it.
    assert float(throttle[2]) == 1.0
    assert float(steering[2]) == 1.0
    # On its station, slowed to the floor; 15 m short of it (dead ahead), half throttle and the rudder amidships.
    at = ships._replace(x=jnp.asarray([0.0, STATION_M, STATION_M]), z=jnp.asarray([0.0, 0.0, -15.0]))
    throttle, steering = station(at, 0)
    assert float(throttle[1]) == pytest.approx(MIN_THROTTLE)
    assert float(throttle[2]) == pytest.approx(15.0 / SLOW_M)
    assert float(steering[2]) == 0.0
    # The aim 10 degrees off the bow, to starboard: 10 / 30 of the rudder, as CircleHelm's.
    off = ships._replace(
        x=jnp.asarray([0.0, STATION_M - 10.0 * np.tan(np.radians(10.0)), 0.0]), z=jnp.asarray([0.0, -10.0, 0.0])
    )
    _, steering = station(off, 0)
    assert float(steering[1]) == pytest.approx(10.0 / 30.0, abs=1e-4)


def test_sail_takes_the_station_only_where_the_helm_says():
    ships = make_state([BRIG, SLOOP, SLOOP], [0, 1, 1], [0.0, 200.0, 200.0], [0.0, 0.0, 0.0], [0.0, 0.0, 0.0]).ships
    helm = Circle(
        centre_x=jnp.full(3, 200.0),
        centre_z=jnp.full(3, 50.0),
        radius=jnp.full(3, 50.0),
        to_starboard=jnp.ones(3, dtype=bool),
        throttle=jnp.full(3, 0.5),
        straight=jnp.zeros(3, dtype=bool),
        station=jnp.asarray([False, True, False]),
    )
    throttle, steering = sail(ships, helm, 0)
    circle_throttle, circle_steering = circle(ships, helm)
    station_throttle, station_steering = station(ships, 0)
    assert float(throttle[1]) == float(station_throttle[1]) and float(steering[1]) == float(station_steering[1])
    assert float(throttle[2]) == float(circle_throttle[2]) and float(steering[2]) == float(circle_steering[2])
    assert float(throttle[2]) == 0.5 and float(throttle[1]) == 1.0


def test_a_sloop_on_the_station_helm_closes_to_the_brig_and_holds_abeam_of_it():
    # The brig holds still, the sloop starts 100 to 200 m off on its own circle and heads for the point 60 m abeam:
    # after 30 s it is there, on the side it started on, about level with the brig, and stays.
    # The guns are held loaded-out (a reload timer that never runs down) so the sloop is not sunk on the way.
    env = PirateEnv(STATION_DUEL, max_steps=1200)
    n = 32
    _, state = jax.vmap(env.reset)(jax.random.split(jax.random.key(3), n))
    assert bool(jnp.all(state.circle.station[:, 1]))
    silent = state.sim.batteries._replace(timer=jnp.full_like(state.sim.batteries.timer, 1e9))
    state = state._replace(sim=state.sim._replace(batteries=silent))
    ships = state.sim.ships
    rx, rz = right(ships.yaw[:, 0])
    side_at_start = np.sign(np.asarray((ships.x[:, 1] - ships.x[:, 0]) * rx + (ships.z[:, 1] - ships.z[:, 0]) * rz))
    step = jax.jit(jax.vmap(env.step_env))
    hold = {"ship_0": jnp.zeros((n, 2))}

    def abeam_and_ahead(state):
        ships = state.sim.ships
        dx, dz = ships.x[:, 1] - ships.x[:, 0], ships.z[:, 1] - ships.z[:, 0]
        (rx, rz), (fx, fz) = right(ships.yaw[:, 0]), forward(ships.yaw[:, 0])
        return np.asarray(dx * rx + dz * rz), np.asarray(dx * fx + dz * fz)

    for k in range(400):
        _, state, _, _, _ = step(jax.random.split(jax.random.key(k), n), state, hold)
        if k == 299:
            held = abeam_and_ahead(state)
    abeam, ahead = abeam_and_ahead(state)
    assert bool(jnp.all(afloat(state.sim.ships)[:, 1]))
    # About 60 m abeam on the start's side, level with the brig to within a few metres.
    np.testing.assert_array_equal(np.sign(abeam), side_at_start)
    assert np.all(np.abs(np.abs(abeam) - STATION_M) < 10.0)
    assert np.all(np.abs(ahead) < 10.0)
    # It is not still travelling: the last 10 s moved it a few metres at most.
    assert np.all(np.abs(abeam - held[0]) < 6.0) and np.all(np.abs(ahead - held[1]) < 6.0)
