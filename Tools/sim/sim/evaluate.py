"""
Whole episodes of PirateEnv's duel under a fixed policy, and the baselines a learner is judged against.

A policy is `act(key, obs, state) -> actions (envs, 2)`, for a batch of environments.
Every policy runs over the same starts and the same random stream of the simulator (aim,
scatter, masts), so the numbers differ only by the helm.
"""

from __future__ import annotations

import jax
import jax.numpy as jnp

from .env import EnvState, PirateEnv, mirror_observation
from .guns import wrap
from .helms import HARD_OVER_DEG
from .ppo import ACTIONS, mirror_action
from .state import afloat, right
from .types import PORT, STARBOARD

# The station-keeper's place: abeam of the enemy at this distance, on the side the learner is on.
STATION_M = 60.0
# Its throttle falls from full at this distance from its place, to MIN_THROTTLE.
SLOW_M = 30.0
MIN_THROTTLE = 0.2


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
    Steer for the point STATION_M abeam of the enemy, on the learner's side of it, at full
    throttle until SLOW_M from it; the rudder as CircleHelm's, hard over at HARD_OVER_DEG off.
    Following that point the learner ends up sailing beside the enemy, with it on the beam.
    """
    del key, obs
    ships = state.sim.ships
    ex, ez = ships.x[:, enemy], ships.z[:, enemy]
    rx, rz = right(ships.yaw[:, enemy])
    side = jnp.where((ships.x[:, me] - ex) * rx + (ships.z[:, me] - ez) * rz >= 0.0, 1.0, -1.0)
    to_x = ex + side * STATION_M * rx - ships.x[:, me]
    to_z = ez + side * STATION_M * rz - ships.z[:, me]
    off = jnp.degrees(wrap(jnp.arctan2(to_x, to_z) - ships.yaw[:, me]))
    throttle = jnp.clip(jnp.hypot(to_x, to_z) / SLOW_M, MIN_THROTTLE, 1.0)
    return jnp.stack([throttle, jnp.clip(off / HARD_OVER_DEG, -1.0, 1.0)], axis=1)


def evaluate(env: PirateEnv, act, key, n_envs: int, me: int = 0, enemy: int = 1, symmetry=None):
    """
    One episode in each of `n_envs` environments, to its end; `key` fixes the starts and the
    simulator's stream, the policy gets its own key.
    Returns per episode: the return, whether each ship sank, the health each lost, the share of
    decisions the hulls overlapped, the decisions it lasted, the learner's hits from each broadside,
    and how the enemy sailed (straight on, or round to starboard or port).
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
            {"return": zeros, "overlap": zeros, "decisions": zeros}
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
        "enemy_to_starboard": state.circle.to_starboard[:, enemy],
    }


def enemy_kinds(results):
    """Masks of the episodes by how the enemy sailed: a circle to starboard, to port, or straight on."""
    straight = results["enemy_straight"]
    starboard = results["enemy_to_starboard"]
    return {
        "starboard circle": ~straight & starboard,
        "port circle": ~straight & ~starboard,
        "straight": straight,
    }


def _expand(mask, x):
    """`mask` (envs,) shaped to broadcast against `x` (envs, ...)."""
    return mask.reshape(mask.shape + (1,) * (x.ndim - 1))


def summary(results, mask=None):
    """
    Means over the episodes, or over those of `mask`; the overlap share is over all decisions
    together, and each broadside's share of hits over all the learner's hits together, and the symmetry gaps
    (when evaluated with `symmetry`) over all decisions together, a key per action component.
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
    } | symmetry_gap
