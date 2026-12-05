"""The physics step, and an environment in the JaxMARL style around it.

`physics_step` is one step of 1/30 s: helm input, movement, sinking, guns, balls, damage.
`PirateEnv.step` runs it 3 times per decision, with the learners' actions held and the helmed
ships steered by CircleHelm every physics step, as the game ticks its helms every frame.
The observation and the reward are placeholders; phase 2 settles them.
"""

from __future__ import annotations

from typing import NamedTuple

import jax
import jax.numpy as jnp

from . import balls as balls_mod
from . import damage, guns, movement
from .helms import Circle, circle
from .state import DT, PHYSICS_PER_DECISION, SimState, afloat, make_state
from .types import BRIG, SLOOP, TYPES


def physics_step(key, state: SimState, throttle, steering, dt=DT) -> SimState:
    """One physics step of every ship and ball, with each ship's throttle and steering."""
    key_guns, key_masts = jax.random.split(key)
    ships = movement.move(state.ships, throttle, steering, dt)
    ships = damage.tick(ships, dt)
    ships, batteries, fire, muzzles, velocities = guns.tick(key_guns, ships, state.batteries, dt)

    n = ships.x.shape[0]
    firer = jnp.broadcast_to(jnp.arange(n, dtype=jnp.int32)[:, None, None], fire.shape).ravel()
    ball_damage = TYPES.ball_damage[ships.type][firer]
    balls, flies, dropped = balls_mod.launch(
        state.balls, fire.ravel(), muzzles.reshape(-1, 3), velocities.reshape(-1, 3), firer, ball_damage
    )
    balls, struck = balls_mod.fly(balls, ships, dt)
    raw = balls_mod.raw_damage(balls, ships, struck)
    ships = damage.apply_hits(key_masts, ships, struck, raw)

    scorer = jnp.where(struck >= 0, balls.firer, n)
    return SimState(
        ships=ships,
        batteries=batteries,
        balls=balls,
        shots=state.shots + jnp.sum(flies.reshape(n, -1), axis=1, dtype=jnp.int32),
        hits=state.hits.at[scorer].add(1, mode="drop"),
        dropped=state.dropped + dropped.astype(jnp.int32),
        time=state.time + dt,
    )


def run_physics(key, state: SimState, throttle, steering, steps: int):
    """`steps` physics steps with the inputs held; returns the last state and the per-step shot and hit counts."""

    def body(carry, k):
        carry = physics_step(k, carry, throttle, steering)
        return carry, (carry.shots, carry.hits)

    return jax.lax.scan(body, state, jax.random.split(key, steps))


class Scenario(NamedTuple):
    """The ships of an environment and where they start; a helmed ship sails its circle, the others learn."""

    types: tuple
    sides: tuple
    x: tuple
    z: tuple
    yaw_deg: tuple
    helmed: tuple
    circle: Circle


# Phase 2's first fight: a learning brig against a sloop on CircleHelm, the game's radius
# and throttle (CircleHelm.cs defaults, kept in Game.unity), the circle round the origin.
DUEL = Scenario(
    types=(BRIG, SLOOP),
    sides=(0, 1),
    x=(0.0, 45.0),
    z=(-60.0, 0.0),
    yaw_deg=(0.0, 180.0),
    helmed=(False, True),
    circle=Circle(
        centre_x=jnp.zeros(2, dtype=jnp.float32),
        centre_z=jnp.zeros(2, dtype=jnp.float32),
        radius=jnp.full(2, 45.0, dtype=jnp.float32),
        to_starboard=jnp.ones(2, dtype=bool),
        throttle=jnp.full(2, 0.5, dtype=jnp.float32),
    ),
)


class PirateEnv:
    """
    A multi-agent environment with JaxMARL's interface: `reset(key) -> (obs, state)` and
    `step(key, state, actions) -> (obs, state, rewards, dones, infos)`, dicts by agent name,
    `dones["__all__"]` for the episode, and a reset in place when it ends.
    An agent's action is (throttle, steering), each in [-1, 1].
    """

    def __init__(self, scenario: Scenario = DUEL, max_steps: int = 1200):
        self.scenario = scenario
        self.max_steps = max_steps
        self.agents = [f"ship_{i}" for i, helmed in enumerate(scenario.helmed) if not helmed]
        self.agent_ships = [i for i, helmed in enumerate(scenario.helmed) if not helmed]
        self.helmed = jnp.asarray(scenario.helmed, dtype=bool)

    def reset(self, key):
        """A fresh state at the scenario's places; the key is not used yet."""
        del key
        s = self.scenario
        state = make_state(s.types, s.sides, s.x, s.z, s.yaw_deg)
        return self.observe(state), state

    def observe(self, state: SimState):
        """Placeholder: each agent sees its own row, then every ship's position, heading, speed and health."""
        ships = state.ships
        rows = jnp.stack(
            [
                ships.x / 100.0,
                ships.z / 100.0,
                jnp.sin(ships.yaw),
                jnp.cos(ships.yaw),
                ships.speed / 10.0,
                ships.health,
            ],
            axis=1,
        )
        return {name: jnp.concatenate([rows[i], rows.ravel()]) for name, i in zip(self.agents, self.agent_ships)}

    def step_env(self, key, state: SimState, actions):
        """One decision: the physics run PHYSICS_PER_DECISION times with the actions held."""
        n = len(self.scenario.types)
        throttle = jnp.zeros(n, dtype=jnp.float32)
        steering = jnp.zeros(n, dtype=jnp.float32)
        for name, i in zip(self.agents, self.agent_ships):
            throttle = throttle.at[i].set(actions[name][0])
            steering = steering.at[i].set(actions[name][1])
        for k in jax.random.split(key, PHYSICS_PER_DECISION):
            helm_throttle, helm_steering = circle(state.ships, self.scenario.circle)
            state = physics_step(
                k,
                state,
                jnp.where(self.helmed, helm_throttle, throttle),
                jnp.where(self.helmed, helm_steering, steering),
            )

        fighting = afloat(state.ships)
        sides_left = jnp.stack(
            [jnp.any(fighting & (state.ships.side == side)) for side in sorted(set(self.scenario.sides))]
        )
        over_time = state.time >= (self.max_steps * PHYSICS_PER_DECISION - 0.5) * DT
        done = ~jnp.all(sides_left) | over_time
        dones = {name: done for name in self.agents} | {"__all__": done}
        rewards = {name: jnp.zeros((), dtype=jnp.float32) for name in self.agents}
        infos = {"dropped": state.dropped}
        return self.observe(state), state, rewards, dones, infos

    def step(self, key, state: SimState, actions):
        """step_env, then a reset where the episode ended, as JaxMARL's MultiAgentEnv.step."""
        key_step, key_reset = jax.random.split(key)
        obs, state, rewards, dones, infos = self.step_env(key_step, state, actions)
        obs_reset, state_reset = self.reset(key_reset)
        done = dones["__all__"]
        state = jax.tree.map(lambda r, s: jnp.where(done, r, s), state_reset, state)
        obs = jax.tree.map(lambda r, o: jnp.where(done, r, o), obs_reset, obs)
        return obs, state, rewards, dones, infos
