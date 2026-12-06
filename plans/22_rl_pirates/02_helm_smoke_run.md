---
status: done
---

# Phase 2 - PPO smoke run on the helm

## Overview

The smallest training run that says whether learning happens in the simulator: one brig learns, the sloop sails the `CircleHelm` circle and fires back.
Its weights are the input of phase 3.
Context: [`00_start.md`](00_start.md), depends on [`01_sim_core.md`](01_sim_core.md).

## Goals

1. A PPO trainer in the PureJaxRL style (environment and update in one jitted function), continuous throttle and rudder.
2. A brig whose return rises well above a random policy's and above holding still, in a fixed budget of steps.
3. The trained network exported with its observation spec, for C#.

## Plan

- Libraries (Q11, do not reinvent): `optax` for the optimiser; the PPO loop adapted from PureJaxRL's `ppo_continuous_action.py` (Apache 2.0, a single file, not a package; credited in the file's docstring); the two-layer networks as plain `jax.numpy`, so the export is the parameters as they are.
- The environment's `reset` gets the random starts below; its observation and reward replace phase 1's placeholders.
- Observation, in the brig's frame, about 14 numbers: own speed / max, smoothed steering, health, each broadside's reload left / 5 s and firing flag (the brig has no bow or stern guns); the nearest enemy sloop's range / 90 m, bearing as sin and cos, its heading relative to ours as sin and cos, its speed / max, its health.
- Action: two Gaussian outputs squashed by tanh to [-1, 1], throttle and rudder.
- Reward: damage dealt minus damage taken, plus 1 for sinking the sloop and minus 1 for being sunk; episodes of 120 s (1200 decisions) or until one sinks.
- The observation names the nearest sloop, so phase 3 can set two sloops against a brig trained on one; training with two is a cheap variant to try if phase 3 shows it matters.
- Starts: the sloop on a circle of radius 45 to 90 m at a random centre; the brig at a random point 100 to 200 m away, random heading.
- Network: two hidden layers of 64, tanh; separate actor and critic.
- Budget: a fixed number of environment steps per seed, set from the trainer's measured speed so that the 3 seeds together take under about 30 minutes on this GPU; the number goes in the log.
- Evaluation: the deterministic policy (the mean, squashed) over 1024 episodes, beside the baselines over the same starts.
- Baselines in the same simulator: random actions; holding still; a scripted station-keeper (steer to a point abeam of the sloop at 60 m) as a rough bar.
- Watch for ships passing through each other: log the share of steps the two hulls overlap; if the learner sits inside the sloop, add a penalty for overlap and say so in "What the implementation found".
- Export: `weights.json` (layer sizes, weights, biases, the observation order with its scales, the action squash) next to a short spec in `Tools/sim/README.md`.

## Out of scope

- The duel with both ships learning, the squadron, MAPPO: a later folder.
- Tuning for a good captain; a working one is enough.

## Done when

- The learning curve (return against environment steps, 3 seeds) is saved and looked at, and the brig beats random and holding still.
- The scripted station-keeper's return is recorded beside it, whether the brig beats it or not.
- `weights.json` exists, and a Python forward pass of it reproduces the trained policy's actions on 100 sampled observations.


## What the implementation found

- Learning is quick: an evaluation return of 1.50 after 3M steps; seeds 0 and 1 hold about 1.9 from 10M.
  Seed 2 collapsed to about random between 3M and 10M and recovered by about 80M, the usual PPO instability with no entropy bonus and no normalisation; it did not need fixing for a smoke run.
- The trained brig sinks the circling sloop in all 1024 evaluation episodes and is never sunk, losing about 0.1 health (about 3 of the sloop's hits).
  It most likely keeps off the sloop's beams (neither type has chasers); phase 3's captures will show it.
  Against a sloop on a fixed circle this is an exploit of a predictable target, as expected for a smoke run.
- The scripted station-keeper (abeam at 60 m) is a weak bar: return -0.04, sunk 40% of the time, as it sits in the sloop's arc while chasing its own point.
- Hull overlap stayed at 0 to 0.2% of decisions, under random's 0.4%: no overlap penalty was needed.
- Squash: the buffer keeps the unsquashed Gaussian sample, tanh is applied at the environment; the deterministic policy is tanh of the mean.
- No observation or reward normalisation, so the export carries no running statistics; matrix products at `precision="highest"` so the export reproduces the policy (max error 2.4e-7).
- `weights/brig_helm_v1.json` (83 KB) embeds its 100 check observations and actions, for phase 3's C# test.
- Budget: 200M env steps per seed at about 670k steps/s, about 5 minutes each, 7 s compile.
