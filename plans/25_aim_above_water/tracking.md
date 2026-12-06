# implementation tracking

The guns aim at half the freeboard over the target's hull, which waves heave and damage settles, so broadsides at a damaged ship in a trough go into the water beside it.
This folder measures the loss in a test and moves the aim onto the part of the hull above the water.
Analysis and decisions in [`00_start.md`](00_start.md).

## Key decisions

- The aim goes to the middle of the hull above the water at the near side, the water read at the ball's arrival; at the rail when a crest hides the hull (`00_start.md` Q1 a, Q2 b, Q3 a).
- Balls go on under the water for a short reach and can still strike a hull (Q1 "and b"), as a phase of its own after the aim.
- Pass: the damaged target takes at least 90% of the whole one's hits over 16 wave phases, no phase losing more than half (Q4 a).

## Phases

| #  | Phase                          | Plan                                          | Status |
| -- | ------------------------------ | --------------------------------------------- | ------ |
| 1  | Measure the lost balls         | [`01_measure.md`](01_measure.md)              | done |
| 2  | Aim above the water            | [`02_aim_above_water.md`](02_aim_above_water.md) | done |
| 3  | Balls under the water          | [`03_balls_under_water.md`](03_balls_under_water.md) | done |

Status values: draft / planned / in progress / done / superseded / discarded.

## Log

Append-only. Newest at the bottom.

- 2026-12-06 : picked up on `feat/25_aim_above_water`; read the aim, wave, settle and ball code; analysis, three approaches and Q1 to Q4 in `00_start.md`; phases 1 and 2 drafted.
- 2026-12-07 : Q1 to Q4 answered (a and b, b, a, a) and folded in; phase 3 added for the balls under the water; phases planned.
- 2026-12-07 : phase 1 - `AimAboveWaterTests`: a damaged sloop (0.3) takes 122 and 90 of a whole one's 144 and 135 hits at 40 and 80 m; at firing the aim is above the near-side water in every run, so the loss is the water at arrival; gates edit 378 passed, 2 skipped.
- 2026-12-07 : phase 2 - aim at the middle of the hull above the near-side water at arrival (`f3235b2`): damaged sloop 144 and 143 of 144 at 40 and 80 m; port-circle capture won in 5 of 5 runs, the brig's volley at the damaged sloop 8 to 9 of 9; combat.md updated; gates pass.
- 2026-12-07 : phase 3 - balls go on 2 m under the water after their splash (`0dd5ce1`); the volley test at 144 of 144 in every case; one capture won; combat.md updated; gates pass. Folder done; the simulator's difference noted in `23_learned_brig_in_game`.
