"""CircleHelm.Tick: sail a circle, heading for a point some way ahead along it; or sail straight on."""

from __future__ import annotations

from typing import NamedTuple

import jax.numpy as jnp

from .guns import wrap
from .state import Ships

# CircleHelm's look-ahead and hard-over angles (degrees): the field defaults in CircleHelm.cs,
# which the pirates' CircleHelm in Game.unity keeps.
LOOK_AHEAD_DEG = 20.0
HARD_OVER_DEG = 30.0


class Circle(NamedTuple):
    """
    Each ship's circle, one row per ship: centre (x, z), radius, clockwise from above, throttle;
    and whether it sails straight on instead, the rudder amidships and the throttle held.
    """

    centre_x: jnp.ndarray
    centre_z: jnp.ndarray
    radius: jnp.ndarray
    to_starboard: jnp.ndarray
    throttle: jnp.ndarray
    straight: jnp.ndarray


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
