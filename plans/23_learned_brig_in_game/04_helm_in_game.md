---
status: planned
---

# Phase 4 - The helm in the game

## Overview

`LearnedHelm` learns the rays and the fort and runs v3; PlayMode captures in the real world's terrain show whether it fights there as the simulator says.
Context: [`00_start.md`](00_start.md) Q8, Q9; depends on [`03_train_v3.md`](03_train_v3.md).

## Goals

1. `LearnedHelm`'s observation as the simulator's: the 8 rays against the world's `HeightAt` and `PierAt`, the nearest fort of its own side.
2. v3 in `Assets/Settings`, v1 and v2 removed from there.
3. Captures in the terrain, each beside the simulator from the same start.

## Plan

- `LearnedHelm` gets the world's ground as the other moving ships do (`UseGround`, wired by `GameSceneWiring` and `ShipRespawn`); the rays sample every 4 m out to 120 m, as many `HeightAt` calls a decision as the simulator's samples (8 x 30), no allocation.
  The fort: an `OverlapSphereNonAlloc` on the `Fort` layer within 240 m, the nearest `Fort` of its own side that can fight.
  The names checked against the weights file as now, so v2's file is refused.
- `brig_helm_v3.json` copied to `Assets/Settings`; `brig_helm_v1.json` and `brig_helm_v2.json` deleted from there (they stay in `Tools/sim/weights`); `LearnedHelmTests` on v3: the forward pass on its checks, the observation of hand-placed ships beside a known island and a fort as the simulator's `observe_ship` gives for the same world.
- Captures in `LearnedHelmCaptureTests`, in a world of one of the export's seeds, in the scene, the sloop on `CircleHelm` (or a station-keeper helm if a C# one is needed for the capture: then a small `StationHelm` beside `CircleHelm`, tested; decided at the phase's review):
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
