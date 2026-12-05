---
status: planned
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

- Observation, in the brig's frame, about 15 numbers: own speed / max, smoothed steering, health, each battery's reload left / 5 s and firing flag; the nearest enemy sloop's range / 90 m, bearing as sin and cos, its heading relative to ours as sin and cos, its speed / max, its health.
- Action: two Gaussian outputs squashed by tanh to [-1, 1], throttle and rudder.
- Reward: damage dealt minus damage taken, plus 1 for sinking the sloop and minus 1 for being sunk; episodes of 120 s (1200 decisions) or until one sinks.
- The observation names the nearest sloop, so phase 3 can set two sloops against a brig trained on one; training with two is a cheap variant to try if phase 3 shows it matters.
- Starts: the sloop on a circle of radius 45 to 90 m at a random centre; the brig at a random point 100 to 200 m away, random heading.
- Network: two hidden layers of 64, tanh; separate actor and critic.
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

