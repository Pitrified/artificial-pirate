"""The physics step, and an environment in the JaxMARL style around it.

`physics_step` is one step of 1/30 s: helm input, movement, sinking, guns, balls, damage.
`PirateEnv.step` runs it 3 times per decision, with the learners' actions held and the helmed
ships steered by CircleHelm every physics step, as the game ticks its helms every frame.
`PirateEnv.reset` draws random starts, and how each helmed ship sails, from its Scenario.
Each learner sees itself and the nearest enemy in its own frame (OBSERVATION lists the numbers
in order), and is rewarded for the health it takes off enemies less the health it loses, with a
bonus for each sinking.
"""

from __future__ import annotations

from typing import NamedTuple

import jax
import jax.numpy as jnp

from . import balls as balls_mod
from . import damage, guns, movement
from .helms import Circle, circle
from .state import DT, PHYSICS_PER_DECISION, Ships, SimState, afloat, forward, make_state, right
from .types import BRIG, GUNNERY, PORT, SLOOP, STARBOARD, TYPES


def physics_step(key, state: SimState, throttle, steering, dt=DT) -> SimState:
    """One physics step of every ship and ball, with each ship's throttle and steering."""
    key_guns, key_masts = jax.random.split(key)
    ships = movement.move(state.ships, throttle, steering, dt)
    ships = damage.tick(ships, dt)
    ships, batteries, fire, muzzles, velocities = guns.tick(key_guns, ships, state.batteries, dt)

    n = ships.x.shape[0]
    firer = jnp.broadcast_to(jnp.arange(n, dtype=jnp.int32)[:, None, None], fire.shape).ravel()
    battery = jnp.broadcast_to(jnp.arange(fire.shape[1], dtype=jnp.int32)[None, :, None], fire.shape).ravel()
    ball_damage = TYPES.ball_damage[ships.type][firer]
    balls, flies, dropped = balls_mod.launch(
        state.balls, fire.ravel(), muzzles.reshape(-1, 3), velocities.reshape(-1, 3), firer, battery, ball_damage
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
        battery_hits=state.battery_hits.at[scorer, balls.battery].add(1, mode="drop"),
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
    """
    The ships of an environment and how the helmed ones sail; the others learn.
    Each helmed ship draws at reset: a circle of a radius in `radius_m`, a throttle in `throttle`,
    turning to starboard with the chance `starboard_share`, else to port; and with the chance
    `straight_share` it sails straight on instead, from the same place and heading.
    """

    types: tuple
    sides: tuple
    helmed: tuple
    radius_m: tuple
    throttle: tuple
    starboard_share: float
    straight_share: float


# The first fight, brig_helm_v1's: a learning brig against a sloop on
# CircleHelm, at the game's throttle and turning to starboard (CircleHelm.cs defaults, kept in Game.unity).
DUEL = Scenario(
    types=(BRIG, SLOOP),
    sides=(0, 1),
    helmed=(False, True),
    radius_m=(45.0, 90.0),
    throttle=(0.5, 0.5),
    starboard_share=1.0,
    straight_share=0.0,
)

# The same fight against varied sloops (brig_helm_v2): either way round, wider and tighter
# circles, slower and faster, and some sailing straight.
VARIED_DUEL = DUEL._replace(radius_m=(30.0, 120.0), throttle=(0.3, 1.0), starboard_share=0.5, straight_share=0.3)

# The starts: each helmed ship on its own circle, its centre within CENTRE_M of the origin on
# each axis, at a random place on it and heading along it; each learner at a distance in
# DISTANCE_M from the first helmed ship, on a random bearing and heading.
CENTRE_M = 100.0
DISTANCE_M = (100.0, 200.0)

# The reward for each ship that starts to sink: + for an enemy, - for the learner itself.
SINK_BONUS = 1.0
# Added to the distance of an enemy that is not afloat, so the nearest afloat one is seen first.
NOT_AFLOAT_M = 1e6

# A learner's observation, in order; each is divided by its scale (observation_scales).
# Angles are in the learner's frame, clockwise from above as Unity's yaw: a bearing with a
# positive sine is to starboard.
OBSERVATION = (
    "speed",  # own speed, m/s / own type's max speed
    "steering",  # own smoothed steering, -1 to 1
    "health",  # own health, 0 to 1
    "starboard_reload",  # starboard battery's reload left, s / reload seconds; 0 when ready
    "starboard_firing",  # 1 while the starboard battery fires a volley
    "port_reload",
    "port_firing",
    "enemy_range",  # flat distance between origins, m / gun range
    "enemy_bearing_sin",  # the enemy's bearing off our bow
    "enemy_bearing_cos",
    "enemy_heading_sin",  # the enemy's yaw less ours
    "enemy_heading_cos",
    "enemy_speed",  # m/s / the enemy type's max speed
    "enemy_health",
)


# The observation of the mirror image of the situation (x and yaw negated, the batteries swapped):
# the sines of the angles and the steering change sign, and each starboard value trades places with its port one.
_NEGATED = ("steering", "enemy_bearing_sin", "enemy_heading_sin")
_SWAPPED = (("starboard_reload", "port_reload"), ("starboard_firing", "port_firing"))
_MIRROR_INDEX = list(range(len(OBSERVATION)))
for _starboard, _port in _SWAPPED:
    _i, _j = OBSERVATION.index(_starboard), OBSERVATION.index(_port)
    _MIRROR_INDEX[_i], _MIRROR_INDEX[_j] = _j, _i
_MIRROR_SIGN = tuple(-1.0 if name in _NEGATED else 1.0 for name in OBSERVATION)


class NoHelmedShip(ValueError):
    """The scenario has no helmed ship to place the learners around."""


class EnvState(NamedTuple):
    """An environment's state: the simulator's, and each ship's helm (its circle, or straight on), drawn at reset."""

    sim: SimState
    circle: Circle


def observation_scales(own_type, enemy_type):
    """Each observation's divisor, in OBSERVATION order, for a learner of `own_type` against `enemy_type`."""
    one = 1.0
    reload = GUNNERY.reload_seconds
    scales = [TYPES.max_speed[own_type], one, one, reload, one, reload, one, GUNNERY.range]
    scales += [one, one, one, one, TYPES.max_speed[enemy_type], one]
    return jnp.stack([jnp.asarray(s, dtype=jnp.float32) for s in scales])


def mirror_observation(obs):
    """The observation of the left-right mirror image of the same situation; `obs` is (..., len(OBSERVATION))."""
    return obs[..., jnp.asarray(_MIRROR_INDEX)] * jnp.asarray(_MIRROR_SIGN, dtype=obs.dtype)


def nearest_enemy(ships: Ships, i: int):
    """The index of the nearest ship of another side to ship `i`, afloat ones first."""
    dx = ships.x - ships.x[i]
    dz = ships.z - ships.z[i]
    distance = jnp.sqrt(dx * dx + dz * dz) + jnp.where(afloat(ships), 0.0, NOT_AFLOAT_M)
    return jnp.argmin(jnp.where(ships.side != ships.side[i], distance, jnp.inf))


def observe_ship(state: SimState, i: int):
    """Ship `i`'s observation: itself and the nearest enemy, in OBSERVATION order, scaled."""
    ships = state.ships
    j = nearest_enemy(ships, i)
    dx = ships.x[j] - ships.x[i]
    dz = ships.z[j] - ships.z[i]
    bearing = jnp.arctan2(dx, dz) - ships.yaw[i]
    heading = ships.yaw[j] - ships.yaw[i]
    reload = jnp.maximum(state.batteries.timer[i], 0.0)
    firing = state.batteries.firing[i].astype(jnp.float32)
    raw = jnp.stack(
        [
            ships.speed[i],
            ships.steering[i],
            ships.health[i],
            reload[STARBOARD],
            firing[STARBOARD],
            reload[PORT],
            firing[PORT],
            jnp.sqrt(dx * dx + dz * dz),
            jnp.sin(bearing),
            jnp.cos(bearing),
            jnp.sin(heading),
            jnp.cos(heading),
            ships.speed[j],
            ships.health[j],
        ]
    )
    return raw / observation_scales(ships.type[i], ships.type[j])


def hulls_overlap(ships: Ships):
    """
    (ships, ships): whether two hulls' boxes overlap on the water (half length by half beam).
    The separating axis test on the two boxes' four edge directions, exact for two rectangles.
    A ship never overlaps itself, nor a ship that is gone.
    """
    fx, fz = forward(ships.yaw)
    rx, rz = right(ships.yaw)
    hl = TYPES.half_length[ships.type]
    hb = TYPES.half_beam[ships.type]
    dx = ships.x[None, :] - ships.x[:, None]
    dz = ships.z[None, :] - ships.z[:, None]

    def reach(ux, uz, a):
        """The half width of the box of ship(s) `a` (an index expression) along the axis (ux, uz)."""
        return hl[a] * jnp.abs(fx[a] * ux + fz[a] * uz) + hb[a] * jnp.abs(rx[a] * ux + rz[a] * uz)

    rows, cols = (slice(None), None), (None, slice(None))
    separated = jnp.zeros(dx.shape, dtype=bool)
    for ux, uz in ((fx[rows], fz[rows]), (rx[rows], rz[rows]), (fx[cols], fz[cols]), (rx[cols], rz[cols])):
        separated = separated | (jnp.abs(dx * ux + dz * uz) > reach(ux, uz, rows) + reach(ux, uz, cols))
    n = ships.x.shape[0]
    both = ships.alive[:, None] & ships.alive[None, :] & ~jnp.eye(n, dtype=bool)
    return ~separated & both


class PirateEnv:
    """
    A multi-agent environment with JaxMARL's interface: `reset(key) -> (obs, state)` and
    `step(key, state, actions) -> (obs, state, rewards, dones, infos)`, dicts by agent name,
    `dones["__all__"]` for the episode, and a reset in place when it ends.
    An agent's action is (throttle, steering), each in [-1, 1].
    `infos["overlap"]` is whether any two hulls overlap after the step (ships pass through each other here).
    """

    def __init__(self, scenario: Scenario = DUEL, max_steps: int = 1200):
        if True not in scenario.helmed:
            raise NoHelmedShip(f"scenario {scenario} helms no ship")
        self.scenario = scenario
        self.max_steps = max_steps
        self.agents = [f"ship_{i}" for i, helmed in enumerate(scenario.helmed) if not helmed]
        self.agent_ships = [i for i, helmed in enumerate(scenario.helmed) if not helmed]
        self.helmed = jnp.asarray(scenario.helmed, dtype=bool)
        self.anchor = scenario.helmed.index(True)

    def reset(self, key):
        """
        Random starts: each helmed ship on its circle, heading along it (one that sails straight
        starts there too); each learner around the first helmed ship.
        """
        s = self.scenario
        n = len(s.types)
        k_centre, k_radius, k_around, k_distance, k_bearing, k_heading = jax.random.split(key, 6)
        # The helm's other draws from a key of their own, so DUEL's starts are the ones v1 was trained and judged on.
        k_starboard, k_straight, k_throttle = jax.random.split(jax.random.fold_in(key, 1), 3)
        centre = jax.random.uniform(k_centre, (n, 2), minval=-CENTRE_M, maxval=CENTRE_M)
        radius = jax.random.uniform(k_radius, (n,), minval=s.radius_m[0], maxval=s.radius_m[1])
        # The place on the circle as the angle atan2(z, x) CircleHelm uses; sailing to starboard
        # (clockwise from above) that angle falls and the bow is at yaw pi - around, else -around.
        around = jax.random.uniform(k_around, (n,), maxval=2.0 * jnp.pi)
        to_starboard = jax.random.bernoulli(k_starboard, s.starboard_share, (n,))
        straight = jax.random.bernoulli(k_straight, s.straight_share, (n,))
        throttle = jax.random.uniform(k_throttle, (n,), minval=s.throttle[0], maxval=s.throttle[1])
        circle_x = centre[:, 0] + radius * jnp.cos(around)
        circle_z = centre[:, 1] + radius * jnp.sin(around)
        circle_yaw = jnp.where(to_starboard, jnp.pi - around, -around)

        distance = jax.random.uniform(k_distance, (n,), minval=DISTANCE_M[0], maxval=DISTANCE_M[1])
        bearing = jax.random.uniform(k_bearing, (n,), maxval=2.0 * jnp.pi)
        heading = jax.random.uniform(k_heading, (n,), maxval=2.0 * jnp.pi)
        free_x = circle_x[self.anchor] + jnp.sin(bearing) * distance
        free_z = circle_z[self.anchor] + jnp.cos(bearing) * distance

        sim = make_state(
            s.types,
            s.sides,
            jnp.where(self.helmed, circle_x, free_x),
            jnp.where(self.helmed, circle_z, free_z),
            jnp.degrees(jnp.where(self.helmed, circle_yaw, heading)),
        )
        helm = Circle(
            centre_x=centre[:, 0],
            centre_z=centre[:, 1],
            radius=radius,
            to_starboard=to_starboard,
            throttle=throttle,
            straight=straight,
        )
        return self.observe(sim), EnvState(sim=sim, circle=helm)

    def observe(self, state: SimState):
        """Each agent's observation, OBSERVATION in order."""
        return {name: observe_ship(state, i) for name, i in zip(self.agents, self.agent_ships)}

    def rewards(self, before: Ships, after: Ships):
        """
        Each agent's reward for a step: the health its enemies lost less its own, plus SINK_BONUS
        for each enemy that started to sink and less SINK_BONUS when it did.
        """
        sank = afloat(before) & ~afloat(after)
        harm = before.health - after.health + SINK_BONUS * sank.astype(jnp.float32)
        return {
            name: jnp.sum(jnp.where(after.side != after.side[i], harm, 0.0)) - harm[i]
            for name, i in zip(self.agents, self.agent_ships)
        }

    def step_env(self, key, state: EnvState, actions):
        """One decision: the physics run PHYSICS_PER_DECISION times with the actions held."""
        n = len(self.scenario.types)
        throttle = jnp.zeros(n, dtype=jnp.float32)
        steering = jnp.zeros(n, dtype=jnp.float32)
        for name, i in zip(self.agents, self.agent_ships):
            throttle = throttle.at[i].set(actions[name][0])
            steering = steering.at[i].set(actions[name][1])
        sim = state.sim
        for k in jax.random.split(key, PHYSICS_PER_DECISION):
            helm_throttle, helm_steering = circle(sim.ships, state.circle)
            sim = physics_step(
                k,
                sim,
                jnp.where(self.helmed, helm_throttle, throttle),
                jnp.where(self.helmed, helm_steering, steering),
            )

        fighting = afloat(sim.ships)
        sides_left = jnp.stack(
            [jnp.any(fighting & (sim.ships.side == side)) for side in sorted(set(self.scenario.sides))]
        )
        over_time = sim.time >= (self.max_steps * PHYSICS_PER_DECISION - 0.5) * DT
        done = ~jnp.all(sides_left) | over_time
        dones = {name: done for name in self.agents} | {"__all__": done}
        rewards = self.rewards(state.sim.ships, sim.ships)
        infos = {"dropped": sim.dropped, "overlap": jnp.any(hulls_overlap(sim.ships))}
        return self.observe(sim), EnvState(sim=sim, circle=state.circle), rewards, dones, infos

    def step(self, key, state: EnvState, actions):
        """step_env, then a reset where the episode ended, as JaxMARL's MultiAgentEnv.step."""
        key_step, key_reset = jax.random.split(key)
        obs, state, rewards, dones, infos = self.step_env(key_step, state, actions)
        obs_reset, state_reset = self.reset(key_reset)
        done = dones["__all__"]
        state = jax.tree.map(lambda r, s: jnp.where(done, r, s), state_reset, state)
        obs = jax.tree.map(lambda r, o: jnp.where(done, r, o), obs_reset, obs)
        return obs, state, rewards, dones, infos
