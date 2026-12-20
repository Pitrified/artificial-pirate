---
status: done
---

# Phase 4 - The helm in the game

## Overview

`LearnedHelm` learns the rays and the fort and runs v3; PlayMode captures in the real world's terrain show whether it fights there as the simulator says.
Context: [`00_start.md`](00_start.md) Q8, Q9; depends on [`03_train_v3.md`](03_train_v3.md).

## Goals

1. `LearnedHelm`'s observation as the simulator's: the 8 rays against the world's `HeightAt` and `PierAt`, the nearest fort of its own side.
2. v3 (seed 2, Q13) in `Assets/Settings`, v1 and v2 removed from there.
3. Captures in the terrain, each beside the simulator from the same start.

## Plan

- `LearnedHelm` gets the world's ground as the other moving ships do (`UseGround`, wired by `GameSceneWiring` and `ShipRespawn`); the rays sample every 4 m out to 120 m, as many `HeightAt` calls a decision as the simulator's samples (8 x 30), no allocation.
  The fort: an `OverlapSphereNonAlloc` on the `Fort` layer within 240 m, the nearest `Fort` of its own side that can fight.
  The names checked against the weights file as now, so v2's file is refused.
- `brig_helm_v3.json` copied to `Assets/Settings`; `brig_helm_v1.json` and `brig_helm_v2.json` deleted from there (they stay in `Tools/sim/weights`); `LearnedHelmTests` on v3: the forward pass on its checks, the observation of hand-placed ships beside a known island and a fort as the simulator's `observe_ship` gives for the same world.
- Captures in `LearnedHelmCaptureTests`, in a world of one of the export's seeds, in the scene, the sloop on `CircleHelm` (no C# station-keeper helm: the game's sloops circle, and the simulator's evaluation covers the station-keeper):
  - the open-water cases kept (one sloop, port circle, straight past), as a check that nothing got worse;
  - by the start island, the sloop circling near it;
  - by the fixed settled island's fort, the sloop within the fort's reach;
  - a sloop sailing straight toward an island, the brig chasing.
  Each with the simulator from the same start (the same seed's patch), as in `22_rl_pirates`: end times, dealt and taken, groundings, closest approach.
- `BallLog` and `FightLog` as they are; groundings logged from `HullContact.Struck` with share 1 and no other ship.

## Out of scope

- `Game.unity` (phase 5).

## Done when

- The gates pass; the captures are looked at; the comparison with the simulator, the groundings and the closest approach are in "What the implementation found".
- A gap between game and simulator in a capture is traced to a cause, or raised as a question.

## What the implementation found

- Part A (`cf31506`): `LearnedHelm` observes the 26 inputs; `LearnedHelmTests` checks them against the simulator's `observe_ship` on the real patch `1_origin`, 9 cases (open water, land, a pier, forts in and out of range, of the other side, silenced, two forts): max abs diff 2.4e-7.
  The fort search sphere reaches 30 m past 240 m, since a fort's collider lies behind its root; the filter uses the root's distance, as the simulator.
  The simulator reads a pier at the nearest sample of its 4 m grid and the game exactly: a pier ray can differ by one sample (0.733 against 0.700 at the first place tried); the fixture's pier case sits on a grid sample.
- Part B (`a7a0c0f`): three captures in world seed 7 (patch `7_origin`), each written as `start.json` and replayed by `Tools/sim/replay.py` over 20 streams.
  Corrections to the plan: the old `WorldSeed = 7` was Unity's random state, not the world's seed (the open-water world is seed 1547616051, no exported patch); `FightLog` had to change to count groundings; the scene's anchored brig and giant (Pirates) are taken out of the island fights so it is one brig against one sloop, as in the simulator.
  The fort at (463.3, -194.0), facing 335 degrees, is of the Pirates, the brig's side, as the simulator's forts.
- Game against simulator, same start (simulator range over 20 streams; sloop sunk s, dealt / taken, closest m):

  | fight | game | simulator |
  | ----- | ---- | --------- |
  | one sloop | 18.8, 17 / 5, 78.4 | 18.8 to 24.4 (17 streams 18.8 to 18.9), 17 to 18 / 5 to 6, 77.2 to 78.4 |
  | two sloops | 18.9 and 47.6, 34 / 18, 71.8 | 18.8 to 24.4 and 40.2 to 55.7, 34 to 42 / 6 to 24, 59.3 to 77.3 |
  | port circle | 22.7, 17 / 6, 65.5 | 22.4 to 27.3, 17 to 18 / 5 to 6, 49.1 to 66.6 |
  | straight past | 18.8, 17 / 0, 67.9 | 18.7 to 19.0, 17 to 18 / 0, 64.5 to 68.8 |
  | start island | 19.1, 17 / 0, 71.9 | 19.2 to 24.4, 17 to 18 / 0 to 6, 71.6 to 74.0 |
  | fort | 15.9, 17 with the fort's / 0, 71.4 | 15.7 to 17.8, 17 to 18 (forts 1 to 5) / 0 to 6, 68.6 to 73.5 |
  | chase to island | 38.7, 17 / 0, 69.1 | 38.6 to 38.7, 16 / 0, 69.7 to 69.8 |

  Every game number is within the simulator's range: no gap to trace.
  Groundings: the brig never grounds, in the game or the simulator; in the chase the sloop runs aground once, 8.4 s against 8.1 to 8.2 s (the simulator measures per 0.1 s decision).
- What the frames show: by the start island the brig turns away from the land it faces and sinks the sloop with two port volleys, never nearer land than 72 m; by the fort it holds north of the circling sloop with the fort 165 to 220 m off; in the chase it follows astern at full throttle, then, once the sloop is aground, swings to bring its starboard battery to bear and stands off about 65 m from the shore.
- These starts do not test the land rays close in: the brig is never nearer land than 62 m. Phase 5's run in the game's own scene is where a longer fight near the shore shows up.
