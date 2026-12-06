---
status: done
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

## Second run: mirrored batches

From `00_start.md` Q16, answer b.

- The mirror of an observation: steering, bearing sin and heading sin negated, the starboard and port reload and firing swapped; of an action, steering negated.
  A test checks it against a mirrored state (x and yaw negated, batteries swapped): the observation of the mirror is the mirror of the observation.
- `ppo.py`, behind a `Config.mirror` flag: after each rollout, every transition gets a mirrored copy with the same advantage and value target, its old value recomputed at the mirrored observation by the rollout's parameters; the update runs on the doubled batch.
  Corrected after the first try: the copy keeps the original sample's log-prob, the true importance weight; recomputed at the mirrored observation (as first written here) the run collapsed to NaN at 16M steps.
  Plus `Config.dual_clip` (dual-clip PPO, 3): with the mirror alone the return fell from about 1.5 to 0.65 over 16M steps.
- 3 seeds from scratch, same budget and starts as the first run; evaluation as before, plus each seed's battery shares and a symmetry gap: the mean of |policy(mirror(obs)) - mirror(policy(obs))| over the evaluation's observations.
- If a seed uses both batteries and holds v1's score on phase 2's starts, it becomes `brig_helm_v2.json` and the captures are redone; if not, the findings go here and a new question.

### What the second run found

Code in `249c96e`; the weights and this section with the phase's closing commit.

- With the mirror alone, the original sample's log-prob recomputed at the mirrored observation (as first written above): the return fell from about 1.5 to 0.65 over 16M steps and the parameters went NaN.
  Keeping the original log-prob stopped the NaN but the return still fell; adding dual-clip 3 fixed it.
  At 16M steps, seed 0, varied starts: mirror and dual-clip 1.465, hits 51/49, steering gap 0.02; dual-clip alone 1.094, port 91%, gap 0.99.
- 200M steps, 3 seeds, `--mirror --dual-clip 3`, about 7 minutes each; return / taken / starboard share / steering gap:

  | policy | phase 2's starts | varied starts |
  | ------ | ---------------- | ------------- |
  | v1 | 1.908 / 0.09 / 1.00 / 0.44 | 1.605 / 0.17 / 1.00 / 0.38 |
  | first v2 (one-sided) | 1.783 / 0.22 / 1.00 / 0.52 | 1.652 / 0.19 / 1.00 / 0.61 |
  | seed 0 | 1.922 / 0.08 / 0.71 / 0.003 | 1.797 / 0.11 / 0.52 / 0.004 |
  | seed 1 | 1.855 / 0.15 / 0.31 / 0.002 | 1.721 / 0.11 / 0.50 / 0.002 |
  | seed 2 | 1.767 / 0.23 / 0.25 / 0.002 | 1.645 / 0.23 / 0.53 / 0.002 |

  Every seed uses both batteries; seed 0 is the new `brig_helm_v2.json` (the one-sided v2 stays in git history).
  Against straight sloops seed 0 returns 1.63 (v1 1.29).
- Gates with the new weights: spec PASS, compile 0/0, EditMode 376/376, PlayMode 39/39; no test changed (the EditMode tests read the file's checks).
- Captures, game / simulator from the same start (20 streams, 100 for the port circle):

  | case | battery | game: dealt / taken, end | simulator |
  | ---- | ------- | ------------------------ | --------- |
  | one sloop, circle to starboard | port | 17 / 0, sunk 21.1 s | 21.3 s on stream 0; 16.2 to 21.4 s, 0 taken |
  | two sloops | port on the first, starboard on the second | 34 / 0, sunk 21.1 and 49.1 s | not run |
  | sloop circling to port | port | 16 / 27, the brig sinks at 43.0 s, sloop at 0.04 | sloop sunk 25.7 to 33.7 s in 100 of 100 streams, 10 to 23 taken, brig never sunk |
  | straight past | port | 17 / 0, sunk 20.9 s | 20.8 to 21.2 s, 0 taken |

  Paths agree to about 1 m and 2 degrees in the three won fights.
- Against the port circle the brig no longer turns round to its favoured side, but it weaves: it brings the sloop onto its port beam, fires, swings hard to port and comes round again each reload, crossing the sloop's arc every time (on the sloop's beam 29.6 s); even in the simulator this start costs it 0.46 health on average.
  The game's path leaves the simulator's at 21 s (10 hits taken against 12, and own health is observed); its second volley, at 24 s during a swing from 35 to 69 degrees of yaw, struck 1 of 9, which no simulator stream does (at least 8 of 9).
  The volley code is the same in both (each gun aimed and the arc checked as it fires); whether that volley is chance plus the different path, or a gap for a ship firing while it turns fast, is open: `00_start.md` Q17.
