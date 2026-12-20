---
status: in progress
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
