"""Throughput of the simulator: environment steps (decisions) per second for batches of the duel.

Run from this folder with `uv run python bench.py`.
Each environment is the varied duel (env.VARIED_DUEL, two ships), on the open sea and on the
game's ground (env.TERRAIN_DUEL: grounding, starts on water, the land rays, the patch's forts firing at
the sloop and in the brig's observation); the learner's actions are random.
The terrain is the export's (sim.terrain.FOLDER), or without one SYNTHETIC_PATCHES patches of random
islands of the export's size with FORTS forts each, which cost the same.
One environment step is PHYSICS_PER_DECISION physics steps.
With jit, DECISIONS steps run in one compiled lax.scan over a vmap of the batch, timed after a
first call that compiles; without jit, a few steps of one environment run op by op.
"""

from __future__ import annotations

import time

import jax
import jax.numpy as jnp
import numpy as np

from sim import terrain
from sim.env import TERRAIN_DUEL, VARIED_DUEL, PirateEnv
from sim.state import PHYSICS_PER_DECISION

DECISIONS = 200
BATCHES = (1, 256, 4096)
UNJITTED_STEPS = 3
# The stand-in for a missing export: patches of the export's grid (2000 m at 4 m), each with ISLANDS islands.
SYNTHETIC_PATCHES = 32
SAMPLES = 501
SPACING = 4.0
SEABED = -20.0
ISLANDS = 12
FORTS = 4


def synthetic_terrain() -> terrain.Terrain:
    """SYNTHETIC_PATCHES patches of round islands at random places, of the export's size, each with FORTS forts."""
    rng = np.random.default_rng(0)
    side = np.arange(SAMPLES, dtype=np.float32) * SPACING - SPACING * (SAMPLES - 1) / 2.0
    x, z = np.meshgrid(side, side)
    heights = np.empty((SYNTHETIC_PATCHES, SAMPLES, SAMPLES), dtype=np.float32)
    for p in range(SYNTHETIC_PATCHES):
        rise = np.zeros_like(x)
        for cx, cz, size in zip(
            rng.uniform(-900, 900, ISLANDS), rng.uniform(-900, 900, ISLANDS), rng.uniform(40, 150, ISLANDS)
        ):
            rise += np.exp(-((x - cx) ** 2 + (z - cz) ** 2) / size**2)
        heights[p] = SEABED + 30.0 * rise
    piers = np.zeros(heights.shape, dtype=bool)
    forts = [
        np.stack([rng.uniform(-900, 900, FORTS), rng.uniform(-900, 900, FORTS), rng.uniform(-180, 180, FORTS)], axis=1)
        for _ in range(SYNTHETIC_PATCHES)
    ]
    return terrain.make_terrain(heights, piers, np.zeros((SYNTHETIC_PATCHES, 2)), SPACING, SEABED, forts)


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


def bench(env: PirateEnv):
    """Prints the throughput of `env` at each of BATCHES, compiled."""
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


def main():
    print(f"device: {jax.devices()[0]}")
    print("varied duel, open sea")
    env = PirateEnv(VARIED_DUEL)
    bench(env)
    try:
        ground, source = terrain.load(), f"the export in {terrain.FOLDER}"
    except terrain.TerrainNotFound:
        ground, source = synthetic_terrain(), f"{SYNTHETIC_PATCHES} synthetic patches (no export found)"
    print(
        f"varied duel on terrain: {source}, {ground.heights.shape[0]} patches of {ground.heights.shape[-1]} samples,"
        f" {int(ground.fort_mask.sum())} forts"
    )
    bench(PirateEnv(TERRAIN_DUEL, terrain=ground))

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
