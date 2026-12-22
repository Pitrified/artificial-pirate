"""
Whole episodes of PirateEnv's duel under a fixed policy, and the baselines a learner is judged against.

A policy is `act(key, obs, state) -> actions (envs, 2)`, for a batch of environments.
Every policy runs over the same starts and the same random stream of the simulator (aim,
scatter, masts), so the numbers differ only by the helm.
"""

from __future__ import annotations

import jax
import jax.numpy as jnp

from . import forts, helms
from .env import EnvState, PirateEnv, mirror_observation
from .ppo import ACTIONS, mirror_action
from .state import afloat, fort_can_fight
from .types import PORT, STARBOARD


def random_actions(key, obs, state: EnvState):
    """Uniform in [-1, 1], a new draw every decision."""
    del state
    return jax.random.uniform(key, (obs.shape[0], 2), minval=-1.0, maxval=1.0)


def hold_still(key, obs, state: EnvState):
    """Throttle 0, rudder 0: the learner stays where it starts."""
    del key, state
    return jnp.zeros((obs.shape[0], 2))


def station_keeper(key, obs, state: EnvState, me: int = 0, enemy: int = 1):
    """
    The learner `me` keeps station abeam of `enemy`: helms.station, the helm a scenario's sloop can sail too.
    """
    del key, obs
    throttle, steering = jax.vmap(lambda ships: helms.station(ships, enemy))(state.sim.ships)
    return jnp.stack([throttle[:, me], steering[:, me]], axis=1)


def evaluate(env: PirateEnv, act, key, n_envs: int, me: int = 0, enemy: int = 1, symmetry=None):
    """
    One episode in each of `n_envs` environments, to its end; `key` fixes the starts and the
    simulator's stream, the policy gets its own key.
    Returns per episode: the return, whether each ship sank, the health each lost, the share of
    decisions the hulls overlapped, the decisions it lasted, the learner's hits from each broadside,
    how the enemy sailed (straight on, keeping station, or round to starboard or port) and on which
    patch (NO_PATCH: the open sea); each ship's groundings and the health it lost to them; the share of
    decisions the enemy was within the range and arc of a fort that can fight; and the closest the
    two ships' origins came.
    With `symmetry`, a deterministic policy `obs -> actions`, also the sum over each episode's decisions of
    its symmetry gap per action component: |policy(mirror(obs)) - mirror(policy(obs))| at the observations seen.
    """
    agent = env.agents[0]
    step = jax.vmap(env.step_env)

    def body(carry, keys):
        state, obs, running, totals = carry
        k_step, k_act = keys
        actions = act(k_act, obs, state)
        new_obs, new_state, rewards, dones, infos = step(jax.random.split(k_step, n_envs), state, {agent: actions})
        new_totals = {
            "return": totals["return"] + jnp.where(running, rewards[agent], 0.0),
            "overlap": totals["overlap"] + (running & infos["overlap"]),
            "decisions": totals["decisions"] + running,
            "fort_steps": totals["fort_steps"] + (running & jax.vmap(under_fort, (0, None))(new_state.sim, enemy)),
            "closest": jnp.minimum(
                totals["closest"],
                jnp.where(running, jax.vmap(apart, (0, None, None))(new_state.sim.ships, me, enemy), jnp.inf),
            ),
        }
        if symmetry is not None:
            gap = jnp.abs(symmetry(mirror_observation(obs)) - mirror_action(symmetry(obs)))
            new_totals["gap"] = totals["gap"] + jnp.where(running[:, None], gap, 0.0)
        # A finished episode's state is held, so its healths are the ones it ended on.
        state = jax.tree.map(lambda n, o: jnp.where(_expand(running, n), n, o), new_state, state)
        return (state, new_obs[agent], running & ~dones["__all__"], new_totals), None

    @jax.jit
    def run(key):
        k_reset, k_steps, k_policy = jax.random.split(key, 3)
        obs, state = jax.vmap(env.reset)(jax.random.split(k_reset, n_envs))
        zeros = jnp.zeros(n_envs)
        carry = (
            state,
            obs[agent],
            jnp.ones(n_envs, dtype=bool),
            {"return": zeros, "overlap": zeros, "decisions": zeros, "fort_steps": zeros}
            | {"closest": jnp.full(n_envs, jnp.inf)}
            | ({} if symmetry is None else {"gap": jnp.zeros((n_envs, len(ACTIONS)))}),
        )
        keys = (jax.random.split(k_steps, env.max_steps), jax.random.split(k_policy, env.max_steps))
        (state, _, _, totals), _ = jax.lax.scan(body, carry, keys)
        return state, totals

    state, totals = run(key)
    ships = state.sim.ships
    gap = {} if symmetry is None else {"gap_sum": totals["gap"]}
    return gap | {
        "return": totals["return"],
        "enemy_sunk": ~afloat(ships)[:, enemy],
        "own_sunk": ~afloat(ships)[:, me],
        "dealt": 1.0 - ships.health[:, enemy],
        "taken": 1.0 - ships.health[:, me],
        "overlap": totals["overlap"] / totals["decisions"],
        "decisions": totals["decisions"],
        "hits": state.sim.hits[:, me],
        "starboard_hits": state.sim.battery_hits[:, me, STARBOARD],
        "port_hits": state.sim.battery_hits[:, me, PORT],
        "enemy_straight": state.circle.straight[:, enemy],
        "enemy_station": state.circle.station[:, enemy],
        "enemy_to_starboard": state.circle.to_starboard[:, enemy],
        "patch": state.patch,
        "own_groundings": state.sim.groundings[:, me],
        "enemy_groundings": state.sim.groundings[:, enemy],
        "own_ground_damage": state.sim.ground_damage[:, me],
        "enemy_ground_damage": state.sim.ground_damage[:, enemy],
        "fort_share": totals["fort_steps"] / totals["decisions"],
        "closest": totals["closest"],
    }


def under_fort(sim, enemy: int):
    """Whether ship `enemy` is within the range and arc of a fort that can fight (one environment's state)."""
    _, in_reach = forts.ranges_and_arcs(sim.forts, sim.ships)
    return jnp.any(in_reach[:, enemy] & fort_can_fight(sim.forts))


def apart(ships, me: int, enemy: int):
    """The flat distance between two ships' origins, m."""
    return jnp.hypot(ships.x[me] - ships.x[enemy], ships.z[me] - ships.z[enemy])


def enemy_kinds(results):
    """Masks of the episodes by how the enemy sailed: a circle to starboard or port, straight on, or keeping station."""
    straight = results["enemy_straight"]
    station = results["enemy_station"]
    starboard = results["enemy_to_starboard"]
    circling = ~straight & ~station
    return {
        "starboard circle": circling & starboard,
        "port circle": circling & ~starboard,
        "straight": straight,
        "station-keeper": station,
    }


def ground_kinds(results):
    """Masks of the episodes by where they were sailed: on the open sea (NO_PATCH), or on a patch of the ground."""
    return {"open sea": results["patch"] < 0, "land": results["patch"] >= 0}


def _expand(mask, x):
    """`mask` (envs,) shaped to broadcast against `x` (envs, ...)."""
    return mask.reshape(mask.shape + (1,) * (x.ndim - 1))


def summary(results, mask=None):
    """
    Means over the episodes, or over those of `mask`; the overlap share is over all decisions
    together, and each broadside's share of hits over all the learner's hits together, and the symmetry gaps
    (when evaluated with `symmetry`) over all decisions together, a key per action component.
    The groundings and the health lost to them are per episode, for the learner (`own`) and the
    enemy, and the share of episodes with a grounding at all; `fort_share` is the share of all decisions the
    enemy was within a fort's range and arc, and `closest` the mean of each episode's closest approach, m.
    """
    if mask is None:
        mask = jnp.ones_like(results["return"], dtype=bool)
    results = jax.tree.map(lambda r: r[mask], results)
    hits = jnp.maximum(jnp.sum(results["hits"]), 1)
    symmetry_gap = {}
    if "gap_sum" in results:
        mean_gap = jnp.sum(results["gap_sum"], axis=0) / jnp.sum(results["decisions"])
        symmetry_gap = {f"{name}_gap": float(g) for name, g in zip(ACTIONS, mean_gap)}
    return {
        "episodes": int(mask.sum()),
        "return": float(jnp.mean(results["return"])),
        "enemy_sunk": float(jnp.mean(results["enemy_sunk"])),
        "own_sunk": float(jnp.mean(results["own_sunk"])),
        "dealt": float(jnp.mean(results["dealt"])),
        "taken": float(jnp.mean(results["taken"])),
        "overlap": float(jnp.sum(results["overlap"] * results["decisions"]) / jnp.sum(results["decisions"])),
        "decisions": float(jnp.mean(results["decisions"])),
        "starboard_share": float(jnp.sum(results["starboard_hits"]) / hits),
        "port_share": float(jnp.sum(results["port_hits"]) / hits),
        "own_groundings": float(jnp.mean(results["own_groundings"])),
        "enemy_groundings": float(jnp.mean(results["enemy_groundings"])),
        "own_grounded": float(jnp.mean(results["own_groundings"] > 0)),
        "enemy_grounded": float(jnp.mean(results["enemy_groundings"] > 0)),
        "own_ground_damage": float(jnp.mean(results["own_ground_damage"])),
        "enemy_ground_damage": float(jnp.mean(results["enemy_ground_damage"])),
        "fort_share": float(jnp.sum(results["fort_share"] * results["decisions"]) / jnp.sum(results["decisions"])),
        "closest": float(jnp.mean(results["closest"])),
    } | symmetry_gap
