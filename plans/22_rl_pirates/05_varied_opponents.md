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

## What the implementation found

First run, `51e5b4c`; two of "Done when" fail, raised as `00_start.md` Q16.

- Every seed locks onto one battery: seed 0 mixed (57/43 on phase 2's starts), seed 1 port 97 to 99%, seed 2 starboard 100%.
  The brig can always turn to put a sloop on its preferred beam; v1 already sank 99.5% of port-circling sloops with starboard only.
- Evaluation over 1024 starts each, return / sloop sunk / taken: on the varied starts v1 1.605 / 0.88 / 0.17, v2 (seed 2) 1.652 / 0.92 / 0.19; on phase 2's starts v1 1.908 / 1.00 / 0.09, v2 1.783 / 1.00 / 0.22.
  By opponent, v2 against v1: starboard circle +0.01, port circle +0.01, straight +0.12.
- Straight sloops are the hard case (v1 sinks 69%): with a random heading, some out-run the brig (8 m/s against 7).
- Captures with v2: starboard only in every case; against a port circle it turns about 90 degrees to port and takes a 6-ball volley crossing the sloop's arc (sunk at 29.7 s, 17 dealt, 6 taken); it now holds station going astern at throttle -0.7 to -0.9.
- Game against simulator, same starts: one sloop 16.1 s against 16.2 s, port circle 29.7 s against 29.7 s with 17/6 hits in both, straight past 20.6 s against 15.7 s (at the end of the simulator's 15.6 to 20.6 s spread over 20 streams; paths agree to about 1 m).
- Training: 3 seeds of 200M steps, about 5 minutes each; curves settle by 10 to 20M.
