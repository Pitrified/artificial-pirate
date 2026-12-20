---
status: done
---

# Phase 3 - Train v3

## Overview

The brig is retrained with land, forts and a sloop that comes for it, and judged against v2 where v2 was strong and where it never sailed.
Context: [`00_start.md`](00_start.md) Q7, Q10; depends on [`01_terrain.md`](01_terrain.md) and [`02_forts.md`](02_forts.md).

## Goals

1. A station-keeper sloop as a helm the scenario can draw.
2. A scenario over the patches with the three kinds of sloop; 3 seeds trained.
3. `brig_helm_v3.json` exported, with an evaluation beside v1, v2 and the baselines.

## Plan

- Move `station_keeper` from `evaluate.py` into `helms.py` as a helm for any ship (it keeps serving as a baseline from there); the scenario's draw gains a share for it: proposed circles 0.4, straight 0.2, station-keeper 0.4.
- `TERRAIN_DUEL` (name to taste): the patches, half the episodes in origin patches and half in the others, forts where the patch has them; open-sea episodes kept as a share (proposed 0.2) so the open-sea fight is not forgotten.
- Train from scratch, `--mirror --dual-clip 3`, 3 seeds, the same budget as v2 (200M steps); longer only if the curves have not settled.
- Evaluation over 1024 starts each on: `VARIED_DUEL` in open sea (v2's own), the terrain scenario, and the station-keeper alone; return, sink rates, dealt and taken, groundings per episode (own and the sloop's), health lost to grounding, time with a fort in range of the sloop, battery shares, symmetry gap, closest approach.
  v1 and v2 run on the new scenarios with their rays and fort inputs absent (they have 14 inputs: the evaluation feeds them the old observation).
- Export the best seed as `brig_helm_v3.json`; the export carries the new observation's names and scales, and its checks.
- If v3 grounds often or loses to the station-keeper, the findings go here and a new question, before phase 4.

## Out of scope

- Self-play, other enemy types, ship contact.

## Done when

- `uv run pytest` passes with tests for the new helm and scenario draws.
- v3 within noise of v2 on `VARIED_DUEL` in open sea, better than v2 on the terrain scenario, groundings rare (the rate stated in "What the implementation found" against v2's).
- The table and the curves are in "What the implementation found".

## What the implementation found

- The fort share (Q12 a) was added before training: a quarter of land episodes start in front of a fort.
- Training, 3 seeds x 200M steps, `--mirror --dual-clip 3`: about 720 s a seed at 277k env steps/s.
- Training return by tenths of the run:

  | seed | 1st | 2nd | 3rd | 4th | 5th | 6th | 7th | 8th | 9th | 10th |
  | ---- | --- | --- | --- | --- | --- | --- | --- | --- | --- | ---- |
  | 0 | 1.551 | 1.508 | 1.635 | 1.624 | 1.511 | 1.325 | 1.335 | 1.344 | 1.359 | 1.392 |
  | 1 | 1.616 | 1.731 | 1.789 | 1.810 | 1.799 | 1.836 | 1.827 | 1.838 | 1.828 | 1.827 |
  | 2 | 1.802 | 1.826 | 1.811 | 1.807 | 1.808 | 1.819 | 1.826 | 1.830 | 1.837 | 1.833 |

  Seeds 1 and 2 are flat from about the halfway point, so a longer run is not the lever.
  Seed 0 fell to a passive policy mid-run (closest approach about 90 m against 60 to 70 m for the others) and did not recover.
- Evaluation, 1024 starts each, the same for every policy (`brig aground`: physics steps aground per episode):

  | scenario | policy | return | sloop sunk | taken | brig aground | closest m |
  | -------- | ------ | ------ | ---------- | ----- | ------------ | --------- |
  | varied, open sea | v1 | 1.605 | 0.884 | 0.172 | 0 | 62.7 |
  | | v2 | 1.797 | 0.950 | 0.107 | 0 | 64.6 |
  | | v3 seed 1 | 1.686 | 0.897 | 0.113 | 0 | 72.2 |
  | | v3 seed 2 | 1.692 | 0.927 | 0.166 | 0 | 73.1 |
  | terrain mix | v1 | 1.732 | 0.938 | 0.150 | 14.96 | 59.7 |
  | | v2 | 1.821 | 0.973 | 0.128 | 10.28 | 58.9 |
  | | v3 seed 1 | 1.822 | 0.944 | 0.072 | 4.78 | 67.7 |
  | | v3 seed 2 | 1.820 | 0.960 | 0.103 | 4.41 | 70.8 |
  | station-keeper, open sea | v1 | 1.865 | 1.000 | 0.135 | 0 | 58.7 |
  | | v2 | 1.845 | 0.998 | 0.150 | 0 | 51.5 |
  | | v3 seed 1 | 1.996 | 1.000 | 0.004 | 0 | 62.0 |
  | | v3 seed 2 | 1.998 | 1.000 | 0.002 | 0 | 64.6 |

- By how the sloop sails, on the varied starts: v3 matches v2 against circling sloops (starboard / port circle sunk: seed 1 0.997 / 0.986, seed 2 0.994 / 0.992, v2 1.000 / 1.000), and falls behind against the straight sailer (sunk 0.684 seed 1, 0.776 seed 2, against v2's 0.837).
  v3 keeps farther off and takes less damage; that pays against the station-keeper (40 % of training) and costs it the sloop that sails away.
- Against the "Done when":
  - open sea: not within noise of v2. Sunk 0.897 against 0.950 is about 7 standard errors at 1024 episodes.
  - terrain mix: a tie on return (1.822 against 1.821), not better; damage taken about half of v2's; fewer sloops sunk (0.944 against 0.973).
  - groundings: rare, 4.78 physics steps aground per episode (0.16 s) against v2's 10.28.
- The exporter picked seed 1 by terrain return (1.822 against seed 2's 1.820, a tie); `weights/brig_helm_v3.json` holds seed 1, uncommitted until Q13.
- Q13 a accepted v3 with these misses and chose seed 2. `train.py` keeps only the exported seed's parameters, so seed 2 was retrained alone with the same settings: its training and all three evaluations came out the same as in the first run, and `weights/brig_helm_v3.json` now holds it (102,023 bytes, numpy forward max error 2.78e-07).
- The curves PNG and the full tables are in the session scratchpad (`v3/learning_curve.png`, `v3/eval.json`), not in the repo.
