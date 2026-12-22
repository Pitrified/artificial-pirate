"""The physics step, and an environment in the JaxMARL style around it.

`physics_step` is one step of 1/30 s: helm input, movement, grounding, sinking, guns, forts, balls, damage.
`PirateEnv.step` runs it 3 times per decision, with the learners' actions held and the helmed
ships steered by CircleHelm every physics step, as the game ticks its helms every frame.
`PirateEnv.reset` draws random starts, and how each helmed ship sails, from its Scenario; on a
scenario with terrain it draws a patch of the game's ground, starts every ship on water and stands
the patch's forts, which fire at the ships of another side than the brig's.
Each learner sees itself, the nearest enemy, the land round it and the nearest fort of its side
in its own frame (OBSERVATION lists the numbers in order), and is rewarded for the health it
takes off enemies less the health it loses, with a bonus for each sinking.
"""

from __future__ import annotations

from typing import NamedTuple

import jax
import jax.numpy as jnp

from . import balls as balls_mod
from . import damage, forts, guns, movement
from . import terrain as terrain_mod
from .helms import Circle, circle, sail
from .state import (
    DT,
    FORT_SIDE,
    PHYSICS_PER_DECISION,
    Forts,
    Ships,
    SimState,
    afloat,
    fort_can_fight,
    forward,
    make_state,
    right,
)
from .terrain import LAND_RAYS, NO_PATCH, Terrain
from .types import BRIG, FORT, GUNNERY, PORT, SLOOP, STARBOARD, TYPES


def physics_step(key, state: SimState, throttle, steering, dt=DT, terrain: Terrain | None = None, patch=NO_PATCH):
    """
    One physics step of every ship and ball, with each ship's throttle and steering; on `patch` of
    `terrain` the ships run aground, the forts of the state fight and the ground ends balls (no
    terrain: none of these).
    The grounding's mast draws take `fold_in(key, 2)` and the forts' aim and scatter `fold_in(key, 3)`,
    so the steps without terrain keep their stream.
    """
    key_guns, key_masts = jax.random.split(key)
    n = state.ships.x.shape[0]
    on_terrain = terrain is not None
    ships = movement.move(state.ships, throttle, steering, dt)
    aground = jnp.zeros(n, dtype=bool)
    ground_damage = state.ground_damage
    if on_terrain:
        moved_health = ships.health
        ships, aground = terrain_mod.ground(jax.random.fold_in(key, 2), state.ships, ships, terrain, patch)
        ground_damage = ground_damage + (moved_health - ships.health)
    ships = damage.tick(ships, dt)
    fort_state = state.forts if on_terrain else None
    ships, batteries, fire, muzzles, velocities = guns.tick(key_guns, ships, state.batteries, dt, fort_state)

    firer = jnp.broadcast_to(jnp.arange(n, dtype=jnp.int32)[:, None, None], fire.shape).ravel()
    battery = jnp.broadcast_to(jnp.arange(fire.shape[1], dtype=jnp.int32)[None, :, None], fire.shape).ravel()
    ball_damage = TYPES.ball_damage[ships.type][firer]
    fire, muzzles, velocities = fire.ravel(), muzzles.reshape(-1, 3), velocities.reshape(-1, 3)
    ship_shots = fire.shape[0]
    if on_terrain:
        fort_state, fort_fire, fort_muzzles, fort_velocities = forts.tick(
            jax.random.fold_in(key, 3), fort_state, ships, dt
        )
        slot = n + jnp.arange(fort_fire.shape[0], dtype=jnp.int32)
        fire = jnp.concatenate([fire, fort_fire])
        muzzles = jnp.concatenate([muzzles, fort_muzzles])
        velocities = jnp.concatenate([velocities, fort_velocities])
        firer = jnp.concatenate([firer, slot])
        battery = jnp.concatenate([battery, jnp.full_like(slot, -1)])
        ball_damage = jnp.concatenate([ball_damage, jnp.full(fort_fire.shape, FORT.ball_damage)])
    balls, flies, dropped = balls_mod.launch(state.balls, fire, muzzles, velocities, firer, battery, ball_damage)
    balls, struck = balls_mod.fly(balls, ships, dt, fort_state, terrain, patch)
    raw = balls_mod.raw_damage(balls, ships, struck, fort_state)
    ships = damage.apply_hits(key_masts, ships, struck, raw)
    if on_terrain:
        fort_state = forts.take_hits(fort_state, struck, balls.damage, n)

    # A ship's hits are the balls of its that struck a ship; a ball that struck a fort, or a fort's, is not counted.
    scorer = jnp.where((struck >= 0) & (struck < n), balls.firer, n)
    return SimState(
        ships=ships,
        batteries=batteries,
        balls=balls,
        forts=state.forts if fort_state is None else fort_state,
        shots=state.shots + jnp.sum(flies[:ship_shots].reshape(n, -1), axis=1, dtype=jnp.int32),
        hits=state.hits.at[scorer].add(1, mode="drop"),
        battery_hits=state.battery_hits.at[scorer, balls.battery].add(1, mode="drop"),
        dropped=state.dropped + dropped.astype(jnp.int32),
        groundings=state.groundings + aground.astype(jnp.int32),
        ground_damage=ground_damage,
        time=state.time + dt,
    )


def run_physics(key, state: SimState, throttle, steering, steps: int, terrain: Terrain | None = None, patch=NO_PATCH):
    """`steps` physics steps with the inputs held; returns the last state and the per-step shot and hit counts."""

    def body(carry, k):
        carry = physics_step(k, carry, throttle, steering, terrain=terrain, patch=patch)
        return carry, (carry.shots, carry.hits)

    return jax.lax.scan(body, state, jax.random.split(key, steps))


class Scenario(NamedTuple):
    """
    The ships of an environment and how the helmed ones sail; the others learn.
    Each helmed ship draws at reset: a circle of a radius in `radius_m`, a throttle in `throttle`,
    turning to starboard with the chance `starboard_share`, else to port; and with the chance
    `straight_share` it sails straight on instead, from the same place and heading;
    and with the chance `station_share` it keeps station abeam of the first learner instead (helms.station),
    from the same place and heading too. The two shares are of all the draws: the others circle.
    Each circle's centre is within `centre_m` of the patch's centre on each axis (of the origin on
    the open sea). With `terrain` each environment draws a patch of the game's ground at reset,
    or with the chance `open_sea_share` plays on the open sea (patch NO_PATCH) of the same terrain.
    With the chance `fort_share` an episode on a patch with forts starts in front of one of them instead:
    each helmed ship's circle centred FORT_START_M from the fort, within its arc (Fort.InArc).
    """

    types: tuple
    sides: tuple
    helmed: tuple
    radius_m: tuple
    throttle: tuple
    starboard_share: float
    straight_share: float
    terrain: bool
    centre_m: float
    station_share: float = 0.0
    open_sea_share: float = 0.0
    fort_share: float = 0.0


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
    terrain=False,
    centre_m=100.0,
)

# The same fight against varied sloops (brig_helm_v2): either way round, wider and tighter
# circles, slower and faster, and some sailing straight.
VARIED_DUEL = DUEL._replace(radius_m=(30.0, 120.0), throttle=(0.3, 1.0), starboard_share=0.5, straight_share=0.3)

# The varied duel among the game's islands: the circles' centres spread wider, so the starts reach the land.
TERRAIN_DUEL = VARIED_DUEL._replace(terrain=True, centre_m=400.0)

# The sloops of brig_helm_v3's training: circles 0.4, straight on 0.2, keeping station abeam of the brig 0.4.
MIXED_DUEL = VARIED_DUEL._replace(straight_share=0.2, station_share=0.4)

# The station-keeper alone, in open sea: the sloop that comes for the brig.
STATION_DUEL = VARIED_DUEL._replace(straight_share=0.0, station_share=1.0)

# brig_helm_v3's training: those sloops among the game's islands, on any patch of the export (half of
# them the origin patches, half the others), and on the open sea of the same terrain 0.2 of the time;
# a quarter of the episodes on a patch with forts start in front of one, so the brig fights near forts.
TERRAIN_MIXED_DUEL = MIXED_DUEL._replace(terrain=True, centre_m=400.0, open_sea_share=0.2, fort_share=0.25)

# The starts: each helmed ship on its own circle, its centre within the scenario's centre_m of
# the patch's centre on each axis, at a random place on it and heading along it; each learner at
# a distance in DISTANCE_M from the first helmed ship, on a random bearing and heading.
DISTANCE_M = (100.0, 200.0)
# On terrain, START_CANDIDATES starts are drawn and the first on water kept: each helmed ship's
# place and CIRCLE_CHECKS points round its circle, each learner's origin and hull corners, all
# deeper than the ship's draft plus START_DEPTH_M and off the piers.
START_CANDIDATES = 16
CIRCLE_CHECKS = 16
START_DEPTH_M = 2.0
# A start in front of a fort: the helmed ships' circles centred this far (m) from the fort's root, each
# start candidate on its own distance and bearing within the fort's arc, with no further spread.
FORT_START_M = (60.0, 150.0)

# The reward for each ship that starts to sink: + for an enemy, - for the learner itself.
SINK_BONUS = 1.0
# Added to the distance of an enemy that is not afloat, so the nearest afloat one is seen first.
NOT_AFLOAT_M = 1e6

# A learner sees the nearest fort of its side that can fight within this distance (m) of its origin.
FORT_SEE_M = 240.0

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
    # The land rays, the first along the bow, then every 45 degrees clockwise: the distance to
    # the first ground shallower than the own draft, or a pier, over terrain.LAND_RAY_M; 1 when clear.
    *(f"land_{k}" for k in range(LAND_RAYS)),
    # The nearest fort of the learner's side that can fight within FORT_SEE_M, to its root.
    "fort_range",  # m / FORT_SEE_M; 1 when there is none
    "fort_bearing_sin",  # its bearing off our bow, as the enemy's; 0 when there is none
    "fort_bearing_cos",
    "fort_seen",  # 1 when there is one, else 0
)


# The observation of the mirror image of the situation (x and yaw negated, the batteries swapped):
# the sines of the angles and the steering change sign, each starboard value trades places with its
# port one, and each land ray with its mirror image (ray k with ray LAND_RAYS - k; the bow's and the stern's stay).
_NEGATED = ("steering", "enemy_bearing_sin", "enemy_heading_sin", "fort_bearing_sin")
_SWAPPED = (("starboard_reload", "port_reload"), ("starboard_firing", "port_firing")) + tuple(
    (f"land_{k}", f"land_{LAND_RAYS - k}") for k in range(1, (LAND_RAYS + 1) // 2)
)
_MIRROR_INDEX = list(range(len(OBSERVATION)))
for _starboard, _port in _SWAPPED:
    _i, _j = OBSERVATION.index(_starboard), OBSERVATION.index(_port)
    _MIRROR_INDEX[_i], _MIRROR_INDEX[_j] = _j, _i
_MIRROR_SIGN = tuple(-1.0 if name in _NEGATED else 1.0 for name in OBSERVATION)


class NoHelmedShip(ValueError):
    """The scenario has no helmed ship to place the learners around."""


class SharesOverOne(ValueError):
    """The scenario's station and straight shares add up to more than 1."""


class EnvState(NamedTuple):
    """
    An environment's state: the simulator's, each ship's helm (its circle, or straight on), and
    the patch of ground (NO_PATCH on the open sea), drawn at reset.
    """

    sim: SimState
    circle: Circle
    patch: jnp.ndarray
    no_water_start: jnp.ndarray  # no start candidate was on water: the first was kept


def observation_scales(own_type, enemy_type):
    """Each observation's divisor, in OBSERVATION order, for a learner of `own_type` against `enemy_type`."""
    one = 1.0
    reload = GUNNERY.reload_seconds
    scales = [TYPES.max_speed[own_type], one, one, reload, one, reload, one, GUNNERY.range]
    scales += [one, one, one, one, TYPES.max_speed[enemy_type], one]
    scales += [one] * LAND_RAYS
    scales += [FORT_SEE_M, one, one, one]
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


def nearest_fort(ships: Ships, forts: Forts, i: int):
    """The slot of the nearest fort of ship `i`'s side that can fight within FORT_SEE_M, and whether there is one."""
    dx = forts.x - ships.x[i]
    dz = forts.z - ships.z[i]
    distance = jnp.sqrt(dx * dx + dz * dz)
    seen = fort_can_fight(forts) & (ships.side[i] == FORT_SIDE) & (distance <= FORT_SEE_M)
    return jnp.argmin(jnp.where(seen, distance, jnp.inf)), jnp.any(seen)


def observe_ship(state: SimState, i: int, terrain: Terrain | None = None, patch=NO_PATCH):
    """Ship `i`'s observation: itself, the nearest enemy, the land of `patch` and the nearest fort, scaled."""
    ships = state.ships
    j = nearest_enemy(ships, i)
    dx = ships.x[j] - ships.x[i]
    dz = ships.z[j] - ships.z[i]
    bearing = jnp.arctan2(dx, dz) - ships.yaw[i]
    heading = ships.yaw[j] - ships.yaw[i]
    reload = jnp.maximum(state.batteries.timer[i], 0.0)
    firing = state.batteries.firing[i].astype(jnp.float32)
    if terrain is None:
        land = jnp.ones(LAND_RAYS, dtype=jnp.float32)
    else:
        land = terrain_mod.land_rays(terrain, patch, ships.x[i], ships.z[i], ships.yaw[i], TYPES.draft[ships.type[i]])
    fight = jnp.stack(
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
    k, seen = nearest_fort(ships, state.forts, i)
    fx = state.forts.x[k] - ships.x[i]
    fz = state.forts.z[k] - ships.z[i]
    fort_bearing = jnp.arctan2(fx, fz) - ships.yaw[i]
    fort = jnp.where(
        seen,
        jnp.stack([jnp.sqrt(fx * fx + fz * fz), jnp.sin(fort_bearing), jnp.cos(fort_bearing), jnp.ones(())]),
        jnp.asarray([FORT_SEE_M, 0.0, 0.0, 0.0]),
    )
    raw = jnp.concatenate([fight, land, fort])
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
    `infos["overlap"]` is whether any two hulls overlap after the step (ships pass through each other here);
    `infos["no_water_start"]` whether the episode started where no candidate start was on water.
    A scenario with terrain sails on `terrain`, by default every patch of the export's folder.
    """

    def __init__(self, scenario: Scenario = DUEL, max_steps: int = 1200, terrain: Terrain | None = None):
        if True not in scenario.helmed:
            raise NoHelmedShip(f"scenario {scenario} helms no ship")
        if scenario.station_share + scenario.straight_share > 1.0:
            raise SharesOverOne(f"scenario {scenario}: station and straight shares add up to more than 1")
        self.scenario = scenario
        self.max_steps = max_steps
        self.terrain = None
        if scenario.terrain:
            self.terrain = terrain if terrain is not None else terrain_mod.load()
        self.agents = [f"ship_{i}" for i, helmed in enumerate(scenario.helmed) if not helmed]
        self.agent_ships = [i for i, helmed in enumerate(scenario.helmed) if not helmed]
        self.helmed = jnp.asarray(scenario.helmed, dtype=bool)
        self.anchor = scenario.helmed.index(True)

    def reset(self, key):
        """
        Random starts: each helmed ship on its circle, heading along it (one that sails straight
        starts there too); each learner around the first helmed ship.
        On terrain, a patch drawn and START_CANDIDATES starts round its centre, the first on water kept
        (the first of all when none is); these draws take `fold_in(key, 2)`, whether the episode is
        on the open sea instead `fold_in(key, 5)`, and whether it starts in front of a fort, and where, `fold_in(key, 6)`.
        The patch's forts stand in the state's slots.
        """
        if self.terrain is None:
            x, z, yaw_deg, helm = self.draw_start(key, jnp.zeros(2, dtype=jnp.float32), self.scenario.centre_m)
            patch = jnp.asarray(NO_PATCH, dtype=jnp.int32)
            no_water = jnp.asarray(False)
        else:
            k_patch, k_starts = jax.random.split(jax.random.fold_in(key, 2))
            drawn = jax.random.randint(k_patch, (), 0, self.terrain.heights.shape[0], dtype=jnp.int32)
            # The open-sea share, on a key of its own: no ground, no forts, the starts round the origin.
            open_sea = jax.random.bernoulli(jax.random.fold_in(key, 5), self.scenario.open_sea_share)
            patch = jnp.where(open_sea, NO_PATCH, drawn)
            centre = jnp.where(open_sea, 0.0, self.terrain.centre[drawn])
            centres, near_fort = self.fort_starts(jax.random.fold_in(key, 6), drawn)
            near_fort = near_fort & ~open_sea
            centres = jnp.where(near_fort, centres, centre)
            spread = jnp.where(near_fort, 0.0, self.scenario.centre_m)
            keys = jax.random.split(k_starts, START_CANDIDATES)
            starts = jax.vmap(self.draw_start, in_axes=(0, 0, None))(keys, centres, spread)
            fits = jax.vmap(self.on_water, in_axes=(0, 0, 0, 0, None))(*starts, patch)
            starts = jax.tree.map(lambda a: a[jnp.argmax(fits)], starts)
            x, z, yaw_deg, helm = starts
            no_water = ~jnp.any(fits)

        s = self.scenario
        sim = make_state(s.types, s.sides, x, z, yaw_deg)
        if self.terrain is not None:
            sim = sim._replace(forts=forts.from_patch(self.terrain, patch))
        return self.observe(sim, patch), EnvState(sim=sim, circle=helm, patch=patch, no_water_start=no_water)

    def fort_starts(self, key, patch):
        """
        Whether an episode on `patch` starts in front of a fort (the chance `fort_share`, when the patch
        has one), and START_CANDIDATES centres (x, z) for its starts: one fort of the patch drawn, each
        centre FORT_START_M from its root on a bearing within its arc.
        """
        k_share, k_fort, k_distance, k_off = jax.random.split(key, 4)
        mask = self.terrain.fort_mask[patch]
        near_fort = jax.random.bernoulli(k_share, self.scenario.fort_share) & jnp.any(mask)
        k = jax.random.categorical(k_fort, jnp.where(mask, 0.0, -jnp.inf))
        fort_x, fort_z, facing_deg = self.terrain.forts[patch, k]
        distance = jax.random.uniform(k_distance, (START_CANDIDATES,), minval=FORT_START_M[0], maxval=FORT_START_M[1])
        off = jax.random.uniform(k_off, (START_CANDIDATES,), minval=-forts.ARC, maxval=forts.ARC)
        fx, fz = forward(jnp.radians(facing_deg) + off)
        return jnp.stack([fort_x + fx * distance, fort_z + fz * distance], axis=1), near_fort

    def draw_start(self, key, centre, spread):
        """
        One random start round `centre` (x, z): each ship's place and yaw in degrees, and the helms.
        The helmed ships' circles are centred within `spread` (m) of it on each axis.
        """
        s = self.scenario
        n = len(s.types)
        k_centre, k_radius, k_around, k_distance, k_bearing, k_heading = jax.random.split(key, 6)
        # The helm's other draws from a key of their own, so DUEL's starts are the ones v1 was trained and judged on.
        k_starboard, k_straight, k_throttle = jax.random.split(jax.random.fold_in(key, 1), 3)
        k_station = jax.random.fold_in(key, 4)
        centre = centre + jax.random.uniform(k_centre, (n, 2), minval=-spread, maxval=spread)
        radius = jax.random.uniform(k_radius, (n,), minval=s.radius_m[0], maxval=s.radius_m[1])
        # The place on the circle as the angle atan2(z, x) CircleHelm uses; sailing to starboard
        # (clockwise from above) that angle falls and the bow is at yaw pi - around, else -around.
        around = jax.random.uniform(k_around, (n,), maxval=2.0 * jnp.pi)
        to_starboard = jax.random.bernoulli(k_starboard, s.starboard_share, (n,))
        station = jax.random.bernoulli(k_station, s.station_share, (n,))
        # The straight share is of all the draws; it is drawn among the ships that do not keep station.
        straight_of_rest = s.straight_share / (1.0 - s.station_share) if s.station_share < 1.0 else 0.0
        straight = jax.random.bernoulli(k_straight, straight_of_rest, (n,)) & ~station
        throttle = jax.random.uniform(k_throttle, (n,), minval=s.throttle[0], maxval=s.throttle[1])
        circle_x = centre[:, 0] + radius * jnp.cos(around)
        circle_z = centre[:, 1] + radius * jnp.sin(around)
        circle_yaw = jnp.where(to_starboard, jnp.pi - around, -around)

        distance = jax.random.uniform(k_distance, (n,), minval=DISTANCE_M[0], maxval=DISTANCE_M[1])
        bearing = jax.random.uniform(k_bearing, (n,), maxval=2.0 * jnp.pi)
        heading = jax.random.uniform(k_heading, (n,), maxval=2.0 * jnp.pi)
        free_x = circle_x[self.anchor] + jnp.sin(bearing) * distance
        free_z = circle_z[self.anchor] + jnp.cos(bearing) * distance

        x = jnp.where(self.helmed, circle_x, free_x)
        z = jnp.where(self.helmed, circle_z, free_z)
        yaw_deg = jnp.degrees(jnp.where(self.helmed, circle_yaw, heading))
        helm = Circle(
            centre_x=centre[:, 0],
            centre_z=centre[:, 1],
            radius=radius,
            to_starboard=to_starboard,
            throttle=throttle,
            straight=straight,
            station=station,
        )
        return x, z, yaw_deg, helm

    def on_water(self, x, z, yaw_deg, helm: Circle, patch):
        """
        Whether a start from draw_start is on water in `patch`: each helmed ship's place and
        CIRCLE_CHECKS points round its circle, each learner's origin and its hull's four corners,
        deeper than the ship's draft plus START_DEPTH_M and off the piers.
        """
        types = jnp.asarray(self.scenario.types, dtype=jnp.int32)
        depth = (TYPES.draft[types] + START_DEPTH_M)[:, None]
        around = jnp.arange(CIRCLE_CHECKS) * (2.0 * jnp.pi / CIRCLE_CHECKS)
        circle_x = jnp.concatenate([helm.centre_x[:, None] + helm.radius[:, None] * jnp.cos(around), x[:, None]], 1)
        circle_z = jnp.concatenate([helm.centre_z[:, None] + helm.radius[:, None] * jnp.sin(around), z[:, None]], 1)
        on_circle = jnp.all(terrain_mod.deeper_than(self.terrain, patch, circle_x, circle_z, depth), axis=1)

        yaw = jnp.radians(yaw_deg)
        fx, fz = forward(yaw)
        rx, rz = right(yaw)
        along = jnp.asarray([0.0, 1.0, 1.0, -1.0, -1.0]) * TYPES.half_length[types][:, None]
        across = jnp.asarray([0.0, 1.0, -1.0, 1.0, -1.0]) * TYPES.half_beam[types][:, None]
        hull_x = x[:, None] + along * fx[:, None] + across * rx[:, None]
        hull_z = z[:, None] + along * fz[:, None] + across * rz[:, None]
        on_hull = jnp.all(terrain_mod.deeper_than(self.terrain, patch, hull_x, hull_z, depth), axis=1)
        return jnp.all(jnp.where(self.helmed, on_circle, on_hull))

    def observe(self, state: SimState, patch):
        """Each agent's observation on `patch`, OBSERVATION in order."""
        return {name: observe_ship(state, i, self.terrain, patch) for name, i in zip(self.agents, self.agent_ships)}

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
            if self.scenario.station_share > 0.0:
                helm_throttle, helm_steering = sail(sim.ships, state.circle, self.agent_ships[0])
            else:
                helm_throttle, helm_steering = circle(sim.ships, state.circle)
            sim = physics_step(
                k,
                sim,
                jnp.where(self.helmed, helm_throttle, throttle),
                jnp.where(self.helmed, helm_steering, steering),
                terrain=self.terrain,
                patch=state.patch,
            )

        fighting = afloat(sim.ships)
        sides_left = jnp.stack(
            [jnp.any(fighting & (sim.ships.side == side)) for side in sorted(set(self.scenario.sides))]
        )
        over_time = sim.time >= (self.max_steps * PHYSICS_PER_DECISION - 0.5) * DT
        done = ~jnp.all(sides_left) | over_time
        dones = {name: done for name in self.agents} | {"__all__": done}
        rewards = self.rewards(state.sim.ships, sim.ships)
        infos = {
            "dropped": sim.dropped,
            "overlap": jnp.any(hulls_overlap(sim.ships)),
            "no_water_start": state.no_water_start,
        }
        return self.observe(sim, state.patch), state._replace(sim=sim), rewards, dones, infos

    def step(self, key, state: EnvState, actions):
        """step_env, then a reset where the episode ended, as JaxMARL's MultiAgentEnv.step."""
        key_step, key_reset = jax.random.split(key)
        obs, state, rewards, dones, infos = self.step_env(key_step, state, actions)
        obs_reset, state_reset = self.reset(key_reset)
        done = dones["__all__"]
        state = jax.tree.map(lambda r, s: jnp.where(done, r, s), state_reset, state)
        obs = jax.tree.map(lambda r, o: jnp.where(done, r, o), obs_reset, obs)
        return obs, state, rewards, dones, infos
