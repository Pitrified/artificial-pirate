"""Throughput of the simulator: environment steps (decisions) per second for batches of the duel.

Run from this folder with `uv run python bench.py`.
Each environment is the duel of env.DUEL (two ships); the learner's actions are random.
One environment step is PHYSICS_PER_DECISION physics steps.
With jit, DECISIONS steps run in one compiled lax.scan over a vmap of the batch, timed after a
first call that compiles; without jit, a few steps of one environment run op by op.
"""

from __future__ import annotations

import time

import jax
import jax.numpy as jnp

from sim.env import PirateEnv
from sim.state import PHYSICS_PER_DECISION

DECISIONS = 200
BATCHES = (1, 256, 4096)
UNJITTED_STEPS = 3


def rollout(env: PirateEnv, n_envs: int):
    """A compiled function running DECISIONS steps of `n_envs` environments with random actions."""
    step = jax.vmap(env.step)

    def body(carry, key):
        states = carry
        key_act, key_step = jax.random.split(key)
        actions = {
            name: jax.random.uniform(k, (n_envs, 2), minval=-1.0, maxval=1.0)
            for name, k in zip(env.agents, jax.random.split(key_act, len(env.agents)))
        }
        _, states, _, dones, _ = step(jax.random.split(key_step, n_envs), states, actions)
        return states, dones["__all__"].sum()

    @jax.jit
    def run(key, states):
        states, done = jax.lax.scan(body, states, jax.random.split(key, DECISIONS))
        return states, done.sum()

    return run


def main():
    env = PirateEnv()
    print(f"device: {jax.devices()[0]}")
    for n_envs in BATCHES:
        _, states = jax.vmap(env.reset)(jax.random.split(jax.random.key(0), n_envs))
        run = rollout(env, n_envs)
        start = time.perf_counter()
        states, _ = run(jax.random.key(1), states)
        jax.block_until_ready(states)
        compile_seconds = time.perf_counter() - start
        start = time.perf_counter()
        states, episodes = run(jax.random.key(2), states)
        jax.block_until_ready(states)
        seconds = time.perf_counter() - start
        steps = n_envs * DECISIONS / seconds
        print(
            f"jit  {n_envs:5d} envs: {steps:12,.0f} env steps/s, {steps * PHYSICS_PER_DECISION:12,.0f} physics steps/s"
            f" ({DECISIONS} steps in {seconds:.3f} s; first call {compile_seconds:.1f} s; {int(episodes)} episodes ended)"
        )

    _, state = env.reset(jax.random.key(0))
    actions = {name: jnp.asarray([1.0, 0.5]) for name in env.agents}
    with jax.disable_jit():
        start = time.perf_counter()
        for k in jax.random.split(jax.random.key(3), UNJITTED_STEPS):
            _, state, _, _, _ = env.step(k, state, actions)
        jax.block_until_ready(state)
        seconds = time.perf_counter() - start
    print(f"no jit   1 env : {UNJITTED_STEPS / seconds:12,.1f} env steps/s ({UNJITTED_STEPS} steps in {seconds:.2f} s)")


if __name__ == "__main__":
    main()
