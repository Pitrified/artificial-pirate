"""
CircleHelm.Tick: sail a circle, heading for a point some way ahead along it; or sail straight on.
And the station-keeper: steer for the point abeam of another ship and hold it, which the game has no helm for.
"""

from __future__ import annotations

from typing import NamedTuple

import jax.numpy as jnp

from .guns import wrap
from .state import Ships, right

# CircleHelm's look-ahead and hard-over angles (degrees): the field defaults in CircleHelm.cs,
# which the pirates' CircleHelm in Game.unity keeps.
LOOK_AHEAD_DEG = 20.0
HARD_OVER_DEG = 30.0

# The station-keeper's place: abeam of the ship it keeps station on at this distance, on the side it is on.
STATION_M = 60.0
# Its throttle falls from full at this distance from its place, to MIN_THROTTLE.
SLOW_M = 30.0
MIN_THROTTLE = 0.2


class Circle(NamedTuple):
    """
    Each ship's circle, one row per ship: centre (x, z), radius, clockwise from above, throttle;
    whether it sails straight on instead, the rudder amidships and the throttle held;
    and whether it keeps station abeam of another ship instead (`sail`), starting on the circle all the same.
    """

    centre_x: jnp.ndarray
    centre_z: jnp.ndarray
    radius: jnp.ndarray
    to_starboard: jnp.ndarray
    throttle: jnp.ndarray
    straight: jnp.ndarray
    station: jnp.ndarray


def circle(ships: Ships, helm: Circle):
    """The throttle and steering CircleHelm sets on each ship; steering 0 for a ship that sails straight."""
    from_x = ships.x - helm.centre_x
    from_z = ships.z - helm.centre_z
    around = jnp.arctan2(from_z, from_x)
    ahead = around + jnp.where(helm.to_starboard, -1.0, 1.0) * jnp.radians(LOOK_AHEAD_DEG)
    to_x = helm.centre_x + jnp.cos(ahead) * helm.radius - ships.x
    to_z = helm.centre_z + jnp.sin(ahead) * helm.radius - ships.z
    # Vector3.SignedAngle(forward, toAim, up): the heading atan2(x, z) of the aim less the yaw.
    off = jnp.degrees(wrap(jnp.arctan2(to_x, to_z) - ships.yaw))
    return helm.throttle, jnp.where(helm.straight, 0.0, jnp.clip(off / HARD_OVER_DEG, -1.0, 1.0))


def station(ships: Ships, enemy):
    """
    The throttle and steering that take each ship to the point STATION_M abeam of ship `enemy`, on the
    side of it the ship is on, at full throttle until SLOW_M from that point; the rudder as
    CircleHelm's, hard over at HARD_OVER_DEG off.
    Following that point a ship ends up sailing beside `enemy`, which is on its beam.
    """
    ex, ez = ships.x[enemy], ships.z[enemy]
    rx, rz = right(ships.yaw[enemy])
    side = jnp.where((ships.x - ex) * rx + (ships.z - ez) * rz >= 0.0, 1.0, -1.0)
    to_x = ex + side * STATION_M * rx - ships.x
    to_z = ez + side * STATION_M * rz - ships.z
    off = jnp.degrees(wrap(jnp.arctan2(to_x, to_z) - ships.yaw))
    throttle = jnp.clip(jnp.hypot(to_x, to_z) / SLOW_M, MIN_THROTTLE, 1.0)
    return throttle, jnp.clip(off / HARD_OVER_DEG, -1.0, 1.0)


def sail(ships: Ships, helm: Circle, enemy):
    """The throttle and steering of each ship: its circle's (or straight on), or the station on `enemy` where `station`."""
    circle_throttle, circle_steering = circle(ships, helm)
    station_throttle, station_steering = station(ships, enemy)
    return (
        jnp.where(helm.station, station_throttle, circle_throttle),
        jnp.where(helm.station, station_steering, circle_steering),
    )
