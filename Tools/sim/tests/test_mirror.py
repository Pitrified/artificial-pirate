"""The left-right mirror: of an observation, of an action, and that the simulator's state mirrors with them."""

import jax
import jax.numpy as jnp
import numpy as np
import pytest

from sim import guns, movement
from sim.env import OBSERVATION, mirror_observation, observe_ship
from sim.ppo import ACTIONS, mirror_action
from sim.state import make_state
from sim.types import BRIG, PORT, SLOOP, STARBOARD


def random_state(key):
    """A brig and a sloop at random places, speeds, steerings, healths, reloads and volleys."""
    ks = jax.random.split(key, 10)
    state = make_state(
        [BRIG, SLOOP],
        [0, 1],
        jax.random.uniform(ks[0], (2,), minval=-150.0, maxval=150.0),
        jax.random.uniform(ks[1], (2,), minval=-150.0, maxval=150.0),
        jax.random.uniform(ks[2], (2,), minval=-180.0, maxval=180.0),
    )
    ships = state.ships._replace(
        speed=jax.random.uniform(ks[3], (2,), minval=-2.0, maxval=8.0),
        steering=jax.random.uniform(ks[4], (2,), minval=-1.0, maxval=1.0),
        health=jax.random.uniform(ks[5], (2,), minval=0.1, maxval=1.0),
    )
    batteries = state.batteries._replace(
        timer=jax.random.uniform(ks[6], (2, 4), minval=-1.0, maxval=5.0),
        firing=jax.random.bernoulli(ks[7], 0.3, (2, 4)),
        next_step=jax.random.randint(ks[8], (2, 4), 0, 6),
    )
    return state._replace(ships=ships, batteries=batteries)


def mirrored_state(state):
    """The same situation seen in a mirror: x and yaw and steering negated, the two broadsides' state swapped."""
    swap = jnp.asarray([PORT, STARBOARD, 2, 3])
    ships = state.ships._replace(x=-state.ships.x, yaw=-state.ships.yaw, steering=-state.ships.steering)
    batteries = jax.tree.map(lambda b: b[:, swap], state.batteries)
    return state._replace(ships=ships, batteries=batteries)


def test_mirror_observation_twice_is_the_identity():
    obs = jax.random.normal(jax.random.key(0), (5, 7, len(OBSERVATION)))
    np.testing.assert_array_equal(mirror_observation(mirror_observation(obs)), obs)
    assert mirror_observation(obs).shape == obs.shape
    single = obs[0, 0]
    np.testing.assert_array_equal(mirror_observation(single), mirror_observation(obs)[0, 0])


def test_mirror_observation_changes_what_it_should():
    obs = jnp.arange(1.0, len(OBSERVATION) + 1.0)
    mirrored = np.asarray(mirror_observation(obs))
    at = {name: i for i, name in enumerate(OBSERVATION)}
    for name in ("steering", "enemy_bearing_sin", "enemy_heading_sin"):
        assert mirrored[at[name]] == -obs[at[name]]
    for starboard, port in (("starboard_reload", "port_reload"), ("starboard_firing", "port_firing")):
        assert mirrored[at[starboard]] == obs[at[port]]
        assert mirrored[at[port]] == obs[at[starboard]]
    same = (
        set(OBSERVATION)
        - {"steering", "enemy_bearing_sin", "enemy_heading_sin"}
        - {
            "starboard_reload",
            "port_reload",
            "starboard_firing",
            "port_firing",
        }
    )
    for name in same:
        assert mirrored[at[name]] == obs[at[name]]


def test_mirror_action_negates_steering_only():
    u = jnp.asarray([[0.3, 0.8], [-0.5, -0.1]])
    mirrored = np.asarray(mirror_action(u))
    steering = ACTIONS.index("steering")
    throttle = ACTIONS.index("throttle")
    np.testing.assert_array_equal(mirrored[:, throttle], np.asarray(u[:, throttle]))
    np.testing.assert_array_equal(mirrored[:, steering], -np.asarray(u[:, steering]))
    # tanh is odd, so the same mirror serves the squashed action.
    np.testing.assert_allclose(mirror_action(jnp.tanh(u)), jnp.tanh(mirror_action(u)), atol=1e-7)


@pytest.mark.parametrize("seed", range(6))
def test_observation_of_the_mirrored_state_is_the_mirrored_observation(seed):
    state = random_state(jax.random.key(seed))
    for i in (0, 1):
        np.testing.assert_allclose(
            observe_ship(mirrored_state(state), i), mirror_observation(observe_ship(state, i)), atol=1e-5
        )


@pytest.mark.parametrize("seed", range(6))
def test_movement_mirrors(seed):
    # Positive steering raises the yaw: mirrored, the same turn the other way.
    state = random_state(jax.random.key(seed))
    throttle = jnp.asarray([0.7, -0.2])
    steering = jnp.asarray([0.9, -0.4])
    moved = movement.move(state.ships, throttle, steering, 1.0 / 30.0)
    moved_mirror = movement.move(mirrored_state(state).ships, throttle, -steering, 1.0 / 30.0)
    np.testing.assert_allclose(moved_mirror.x, -moved.x, atol=1e-4)
    np.testing.assert_allclose(moved_mirror.z, moved.z, atol=1e-4)
    np.testing.assert_allclose(moved_mirror.yaw, -moved.yaw, atol=1e-6)
    np.testing.assert_allclose(moved_mirror.speed, moved.speed, atol=1e-6)
    np.testing.assert_allclose(moved_mirror.steering, -moved.steering, atol=1e-6)


@pytest.mark.parametrize("seed", range(12))
def test_targeting_mirrors(seed):
    # Each battery looks at what the other looks at in the mirror: starboard and port trade places.
    state = random_state(jax.random.key(seed))
    # Close enough that some battery has the other ship in range.
    ships = state.ships._replace(x=state.ships.x * 0.1, z=state.ships.z * 0.1)

    def looks(ships):
        distance, in_arc = guns.ranges_and_arcs(ships)
        return guns.look(ships, distance, in_arc)

    mirror = state.ships._replace(x=-ships.x, z=ships.z, yaw=-ships.yaw, steering=-ships.steering)
    swap = jnp.asarray([PORT, STARBOARD, 2, 3])
    np.testing.assert_array_equal(looks(mirror), looks(ships)[:, swap])
