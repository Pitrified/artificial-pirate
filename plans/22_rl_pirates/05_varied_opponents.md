---
status: in progress
---

# Phase 5 - Varied opponents

## Overview

Phase 3 showed the brig only knows sloops circling to starboard at half throttle: it never used its port battery.
This phase trains it against varied sloops and checks the result in the same captures, plus new ones.
Context: [`00_start.md`](00_start.md) Q15, the ranked list in [`04_fidelity_review.md`](04_fidelity_review.md).

## Goals

1. Training starts with varied sloops: either direction of circle, a range of radii and throttles, and some sailing straight.
2. A retrained brig, `brig_helm_v2.json`, at least as good as v1 on v1's own starts and clearly better on the varied ones.
3. The game captures show it fighting with either battery.

## Plan

- `Tools/sim/sim/env.py` `reset`: per environment, the sloop's circle to starboard or port at random, radius 30 to 120 m, throttle 0.3 to 1.0; with probability 0.3 the sloop sails straight instead (its heading and throttle held, a helm with no turn).
  The helmed ship's behaviour is drawn at reset and kept in the env state, as the circle is now.
- Retrain from scratch with phase 2's trainer and settings, 3 seeds, same budget (about 5 minutes each).
- Evaluation over 1024 starts of the new distribution and 1024 of phase 2's: v1, v2, random, hold still, the station-keeper; return, sink rates, dealt and taken, overlap, and the share of hits from each battery.
- Export `brig_helm_v2.json` (best seed) next to v1; copy it to `Assets/Settings/`; `LearnedHelm`'s tests and capture use v2. v1 stays for comparison until the next folder decides.
- Captures as phase 3's, plus: a sloop circling to port, and a sloop sailing straight past; each compared with the simulator from the same start.

## Out of scope

- Terrain, forts, the brig in `Game.unity`: the next folder.
- The enemy's type in the observation, contact and ramming.

## Done when

- `uv run pytest` passes, with tests for the new starts.
- v2 beats v1 on the varied evaluation and is within noise of it on phase 2's.
- The gates pass; the captures are looked at and show the port battery used against a sloop circling to port; the comparison with the simulator is in "What the implementation found".
