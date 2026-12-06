"""The asset reader, and CircleHelm."""

import jax.numpy as jnp
import pytest

from sim.helms import Circle, circle
from sim.state import make_state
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
