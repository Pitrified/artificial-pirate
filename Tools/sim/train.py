"""
PPO on the brig's helm against a sloop on CircleHelm, several seeds.

Run from this folder with `uv run python train.py [--steps N] [--seeds 0 1 2] [--scenario terrain] [--mirror]`.
Each seed trains for N environment steps (sim.ppo, one compiled function) on the scenario's
starts; then the baselines, the exported policies given with --compare and each seed's
deterministic policy play the same EVAL_ENVS starts of the evaluation scenarios (sim.evaluate:
the varied sloops in open sea, the terrain mix, the station-keeper alone, and the training scenario
if it is none of those), the learning curves go to a PNG, and the seed with the best evaluation
return on the training scenario is exported (sim.export).
With --mirror each update also trains on the left-right mirror image of its rollout, and the tables
give each learned policy's symmetry gap beside its broadside shares.
"""

from __future__ import annotations

import argparse
import json
import time
from pathlib import Path

import jax
import jax.numpy as jnp
import matplotlib
import numpy as np

matplotlib.use("Agg")
import matplotlib.pyplot as plt

from sim import evaluate as ev
from sim import export, ppo
from sim.env import DUEL, OBSERVATION, STATION_DUEL, TERRAIN_MIXED_DUEL, VARIED_DUEL, PirateEnv
from sim.types import BRIG, SLOOP

OUT = Path("/tmp/claude-1000/s/610195619258/scratchpad/sim")
WEIGHTS_DIR = Path(__file__).resolve().parent / "weights"
# The training scenarios by name: the sloop circling to starboard (v1's), the varied sloops (v2's),
# the terrain mix (v3's), and the station-keeper alone in open sea.
SCENARIOS = {"duel": DUEL, "varied": VARIED_DUEL, "terrain": TERRAIN_MIXED_DUEL, "station": STATION_DUEL}
# The scenarios every policy is evaluated on, whatever was trained on.
EVALUATED = ("varied", "terrain", "station")
EVAL_ENVS = 1024
EVAL_KEY = 1000
CHECKS = 100
# Updates averaged in the curve's smoothed line.
SMOOTH = 20
# Categorical slots 1 to 3 of the dataviz skill's reference palette, light mode, as hit_rate.py.
COLOURS = ("#257de0", "#f47230", "#00b894")


def trained_policy(params, inputs: int = len(OBSERVATION)):
    """
    The deterministic policy as an evaluation policy, on the first `inputs` numbers of the
    observation: an export from before the observation grew reads the ones it was trained on.
    """

    def act(key, obs, state):
        del key, state
        return ppo.deterministic(params, obs[..., :inputs])

    return act


def gap(r: dict, action: str) -> str:
    """A row's symmetry gap in one action component, or a dash for a policy that has none (the baselines)."""
    return f"{r[f'{action}_gap']:.3f}" if f"{action}_gap" in r else "-"


def deterministic_of(policy):
    """
    The deterministic policy on observations, for the symmetry gap, from `(params, inputs)` as
    trained_policy takes them; None for a baseline, which has no params.
    """
    if policy is None:
        return None
    params, inputs = policy
    return lambda obs: ppo.deterministic(params, obs[..., :inputs])


def table_rows(results: dict) -> list:
    """
    The evaluation table as markdown lines, a row per policy; the groundings are the steps a ship ran
    aground per episode, the ground loss the health it lost to them, the fort share the share of
    decisions the sloop was within a fort's range and arc, the closest approach in metres.
    """
    columns = (
        "policy",
        "return",
        "sloop sunk",
        "brig sunk",
        "dealt",
        "taken",
        "brig aground",
        "sloop aground",
        "brig ground loss",
        "sloop ground loss",
        "fort share",
        "closest m",
        "overlap",
        "starboard hits",
        "port hits",
        "throttle gap",
        "steering gap",
    )
    lines = [f"| {' | '.join(columns)} |", f"| {' | '.join('-' * len(c) for c in columns)} |"]
    for name, r in results.items():
        lines.append(
            f"| {name} | {r['return']:.3f} | {r['enemy_sunk']:.3f} | {r['own_sunk']:.3f} | {r['dealt']:.3f} "
            f"| {r['taken']:.3f} | {r['own_groundings']:.2f} | {r['enemy_groundings']:.2f} "
            f"| {r['own_ground_damage']:.3f} | {r['enemy_ground_damage']:.3f} | {r['fort_share']:.3f} "
            f"| {r['closest']:.1f} | {r['overlap']:.4f} | {r['starboard_share']:.3f} | {r['port_share']:.3f} "
            f"| {gap(r, 'throttle')} | {gap(r, 'steering')} |"
        )
    return lines


def check_observations(env: PirateEnv, params, key):
    """CHECKS observations met by the trained policy: one at a random decision of each of CHECKS environments."""
    agent = env.agents[0]
    k_reset, k_steps, k_pick = jax.random.split(key, 3)
    obs, state = jax.vmap(env.reset)(jax.random.split(k_reset, CHECKS))
    step = jax.vmap(env.step)

    def body(carry, k):
        obs, state = carry
        obs, state, _, _, _ = step(jax.random.split(k, CHECKS), state, {agent: ppo.deterministic(params, obs)})
        obs = obs[agent]
        return (obs, state), obs

    _, seen = jax.jit(lambda c, ks: jax.lax.scan(body, c, ks))((obs[agent], state), jax.random.split(k_steps, 600))
    picks = jax.random.randint(k_pick, (CHECKS,), 0, seen.shape[0])
    return seen[picks, jnp.arange(CHECKS)]


def plot(curves, steps_per_update, path: Path, baselines: dict, first_full: int):
    """
    Mean return of the episodes that ended in each update, against environment steps on a log
    scale, a line per seed; the baselines' evaluation returns as dashed lines.
    Before `first_full` steps (every environment's first full-length episode) only episodes that
    ended early have been counted, mostly quick sinkings: that stretch is shaded.
    """
    fig, ax = plt.subplots(figsize=(8, 4.5))
    ax.axvspan(steps_per_update, first_full, color="#999999", alpha=0.15, label="only early ends counted yet")
    for (seed, metrics), colour in zip(curves.items(), COLOURS):
        returns = np.asarray(metrics["return"])
        x = (np.arange(len(returns)) + 1) * steps_per_update
        ended = ~np.isnan(returns)
        x, returns = x[ended], returns[ended]
        ax.plot(x, returns, color=colour, alpha=0.2, linewidth=0.8)
        smooth = np.convolve(returns, np.ones(SMOOTH) / SMOOTH, mode="valid")
        ax.plot(x[SMOOTH - 1 :], smooth, color=colour, linewidth=2.0, label=f"seed {seed}")
    for (name, value), style in zip(baselines.items(), (":", "--", "-.")):
        ax.axhline(value, color="#555555", linestyle=style, linewidth=1.0, label=f"{name} (evaluation)")
    ax.set_xscale("log")
    ax.set_xlabel("environment steps")
    ax.set_ylabel("episode return")
    ax.set_title(f"Brig helm, PPO: return of the episodes ending in each update, {SMOOTH}-update mean")
    ax.grid(alpha=0.3)
    ax.legend(loc="lower right")
    fig.tight_layout()
    path.parent.mkdir(parents=True, exist_ok=True)
    fig.savefig(path, dpi=120)


def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    parser.add_argument("--steps", type=int, default=ppo.Config().total_steps)
    parser.add_argument("--seeds", type=int, nargs="+", default=[0, 1, 2])
    parser.add_argument("--scenario", choices=list(SCENARIOS), default="terrain", help="the starts trained on")
    parser.add_argument("--out", type=Path, default=OUT, help="folder for the curves, the plot and the evaluation")
    parser.add_argument("--weights", type=Path, default=WEIGHTS_DIR / "brig_helm_v3.json", help="the export")
    parser.add_argument(
        "--compare",
        type=Path,
        nargs="*",
        default=[WEIGHTS_DIR / "brig_helm_v1.json", WEIGHTS_DIR / "brig_helm_v2.json"],
        help="exported policies",
    )
    parser.add_argument("--mirror", action="store_true", help="also train on the mirror image of each rollout")
    parser.add_argument("--dual-clip", type=float, default=0.0, help="cap a negative advantage's term (dual-clip PPO)")
    parser.add_argument("--no-export", action="store_true")
    args = parser.parse_args()
    args.out.mkdir(parents=True, exist_ok=True)

    env = PirateEnv(SCENARIOS[args.scenario])
    config = ppo.Config(total_steps=args.steps, mirror=args.mirror, dual_clip=args.dual_clip)
    train, steps = ppo.make_train(config, env)
    steps_per_update = config.num_envs * config.num_steps
    print(f"device: {jax.devices()[0]}; {steps:,} env steps per seed; {config}")

    start = time.perf_counter()
    compiled = train.lower(jax.random.key(0)).compile()
    print(f"compile: {time.perf_counter() - start:.1f} s")

    curves, policies = {}, {}
    for seed in args.seeds:
        start = time.perf_counter()
        params, metrics = compiled(jax.random.key(seed))
        jax.block_until_ready(params)
        seconds = time.perf_counter() - start
        metrics = jax.tree.map(np.asarray, metrics)
        curves[seed], policies[seed] = metrics, params
        tenth = max(1, len(metrics["return"]) // 10)
        print(
            f"seed {seed}: {seconds:.1f} s, {steps / seconds:,.0f} env steps/s; return first/last tenth "
            f"{np.nanmean(metrics['return'][:tenth]):.3f} / {np.nanmean(metrics['return'][-tenth:]):.3f}; overlap last tenth "
            f"{metrics['overlap'][-tenth:].mean():.4f}; std {metrics['std'][-1]}"
        )
    np.savez(args.out / "curves.npz", **{f"seed{s}_{k}": v for s, m in curves.items() for k, v in m.items()})

    eval_key = jax.random.key(EVAL_KEY)
    rows = {
        "random": ev.random_actions,
        "hold still": ev.hold_still,
        "station-keeper": ev.station_keeper,
    }
    # Each policy with the length of observation it reads: an earlier export's own, by its file.
    compared = {path.stem: export.load(path) for path in args.compare}
    learned = {name: (export.params_of(d), export.observation_length(d)) for name, d in compared.items()}
    learned |= {f"PPO seed {seed}": (params, len(OBSERVATION)) for seed, params in policies.items()}
    rows |= {name: trained_policy(*policy) for name, policy in learned.items()}
    evaluation = {}
    for scenario_name in dict.fromkeys((*EVALUATED, args.scenario)):
        scenario = SCENARIOS[scenario_name]
        scenario_env = env if scenario_name == args.scenario else PirateEnv(scenario, terrain=env.terrain)
        results = {
            name: ev.evaluate(scenario_env, act, eval_key, EVAL_ENVS, symmetry=deterministic_of(learned.get(name)))
            for name, act in rows.items()
        }
        table = {name: ev.summary(r) for name, r in results.items()}
        print(f"\nevaluation on the {scenario_name} starts, {EVAL_ENVS} episodes, the same starts for every policy")
        print("\n".join(table_rows(table)))
        evaluation[scenario_name] = table
        for name in learned:
            breakdowns = {"how the sloop sails": ev.enemy_kinds(results[name])}
            if scenario.open_sea_share > 0.0:
                breakdowns["where it sails"] = ev.ground_kinds(results[name])
            for title, masks in breakdowns.items():
                kinds = {kind: ev.summary(results[name], mask) for kind, mask in masks.items() if mask.any()}
                if len(kinds) < 2:
                    continue
                counts = ", ".join(f"{kind} {r['episodes']}" for kind, r in kinds.items())
                print(f"\n{name} on the {scenario_name} starts, by {title} (episodes: {counts})")
                print("\n".join(table_rows({f"{name}, {kind}": r for kind, r in kinds.items()})))
                evaluation[f"{scenario_name}: {name} by {title}"] = kinds
    (args.out / "eval.json").write_text(json.dumps(evaluation, indent=1))
    table = evaluation[args.scenario]
    baselines = {name: table[name]["return"] for name in ("random", "hold still", "station-keeper")}
    plot(curves, steps_per_update, args.out / "learning_curve.png", baselines, config.num_envs * env.max_steps)

    if args.no_export:
        return
    best = max(policies, key=lambda seed: table[f"PPO seed {seed}"]["return"])
    params = policies[best]
    obs = check_observations(env, params, jax.random.key(EVAL_KEY + 1))
    actions = ppo.deterministic(params, obs)
    trained = {
        "seed": best,
        "env_steps": steps,
        "scenario": args.scenario,
        "eval_return": table[f"PPO seed {best}"]["return"],
        "mirror": args.mirror,
        "dual_clip": args.dual_clip,
    }
    size = export.export(params, args.weights, BRIG, SLOOP, obs, actions, trained)
    document = export.load(args.weights)
    error = np.abs(export.forward(document, obs) - np.asarray(actions)).max()
    print(
        f"\nexported seed {best} to {args.weights} ({size:,} bytes); numpy forward against the policy: "
        f"max error {error:.2e}"
    )


if __name__ == "__main__":
    main()
