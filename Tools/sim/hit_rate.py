"""Hit rate against range: a sense check of the guns, written as a PNG.

Run from this folder with `uv run python hit_rate.py [OUT.png]`.

A still brig fires one starboard volley at a sloop placed at a random range (10 to 90 m) and
a random bearing within its arc, on a random heading. The sloop is held still, sails straight
at full speed, or sails at full speed with a random rudder held (turning). Each environment
runs 75 physics steps (2.5 s): the volley's 0.97 s and the last ball's flight.
The hit rate per bin of the starting range is the brig's hulls struck over its shots.
"""

from __future__ import annotations

import sys
from pathlib import Path

import jax
import jax.numpy as jnp
import matplotlib
import numpy as np

matplotlib.use("Agg")
import matplotlib.pyplot as plt

from sim.env import run_physics
from sim.state import make_state
from sim.types import BRIG, GUNNERY, SLOOP

ENVS = 4096
STEPS = 75
BINS = np.arange(10.0, 91.0, 10.0)
OUT = Path("/tmp/claude-1000/s/610195619258/scratchpad/sim/hit_rate.png")
# Categorical slots 1 to 3 of the dataviz skill's reference palette, light mode.
COLOURS = ("#257de0", "#f47230", "#00b894")
CASES = ("still", "straight", "turning")


def one(key, case: str):
    """One volley at a sloop placed at random; the shots, the hits and the starting range."""
    k_range, k_bearing, k_heading, k_rudder, k_run = jax.random.split(key, 5)
    distance = jax.random.uniform(k_range, minval=BINS[0], maxval=BINS[-1])
    bearing = jnp.radians(90.0 + jax.random.uniform(k_bearing, minval=-GUNNERY.arc_deg, maxval=GUNNERY.arc_deg))
    heading = jax.random.uniform(k_heading, minval=0.0, maxval=360.0)
    state = make_state(
        [BRIG, SLOOP],
        [0, 1],
        jnp.stack([0.0, distance * jnp.sin(bearing)]),
        jnp.stack([0.0, distance * jnp.cos(bearing)]),
        jnp.stack([0.0, heading]),
    )
    moving = case != "still"
    if moving:
        state = state._replace(ships=state.ships._replace(speed=jnp.asarray([0.0, 8.0])))
    rudder = jax.random.uniform(k_rudder, minval=-1.0, maxval=1.0) if case == "turning" else 0.0
    throttle = jnp.asarray([0.0, 1.0 if moving else 0.0])
    steering = jnp.stack([0.0, rudder])
    final, _ = run_physics(k_run, state, throttle, steering, STEPS)
    return final.shots[0], final.hits[0], distance


def main():
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else OUT
    out.parent.mkdir(parents=True, exist_ok=True)
    centres = (BINS[:-1] + BINS[1:]) / 2.0
    rates = {}
    print(f"{'range (m)':>10}" + "".join(f"{case:>22}" for case in CASES))
    table = {}
    for i, case in enumerate(CASES):
        keys = jax.random.split(jax.random.key(i), ENVS)
        shots, hits, distance = jax.jit(jax.vmap(lambda k, c=case: one(k, c)))(keys)
        shots, hits, distance = np.asarray(shots), np.asarray(hits), np.asarray(distance)
        which = np.digitize(distance, BINS) - 1
        bin_shots = np.bincount(which, weights=shots, minlength=len(centres))[: len(centres)]
        bin_hits = np.bincount(which, weights=hits, minlength=len(centres))[: len(centres)]
        rates[case] = bin_hits / np.maximum(bin_shots, 1)
        table[case] = (bin_hits, bin_shots)
    for b in range(len(centres)):
        row = f"{BINS[b]:4.0f}-{BINS[b + 1]:<4.0f} "
        for case in CASES:
            h, s = table[case][0][b], table[case][1][b]
            row += f"{rates[case][b]:>10.3f} ({int(h):5d}/{int(s):5d})"
        print(row)

    fig, ax = plt.subplots(figsize=(8, 4.5), dpi=120)
    width = 2.6
    for i, case in enumerate(CASES):
        ax.bar(
            centres + (i - 1) * (width + 0.25),
            rates[case],
            width=width,
            color=COLOURS[i],
            edgecolor="white",
            linewidth=1,
            label=f"sloop {case}",
        )
    ax.set_xticks(BINS)
    ax.set_xlabel("starting range, brig to sloop (m)")
    ax.set_ylabel("balls striking the hull / balls fired")
    ax.set_ylim(0.0, 1.05)
    ax.set_title(f"Hit rate against range: one brig volley, {ENVS} volleys per case (simulated)", loc="left")
    ax.grid(axis="y", color="#e6e6e6", linewidth=0.8)
    ax.set_axisbelow(True)
    for side in ("top", "right"):
        ax.spines[side].set_visible(False)
    ax.legend(frameon=False, ncol=3, loc="upper center", bbox_to_anchor=(0.5, -0.14))
    fig.tight_layout()
    fig.savefig(out)
    print(f"wrote {out}")


if __name__ == "__main__":
    main()
