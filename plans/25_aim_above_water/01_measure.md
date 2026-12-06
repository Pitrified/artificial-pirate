---
status: done
---

# Phase 1 - Measure the lost balls

## Overview

A test that reproduces phase 6 of `22_rl_pirates` deterministically, without the game scene: volleys at a damaged ship in a trough lose balls to the water, at a whole one they do not.
It is the failing test the fixes of phases 2 and 3 make pass, and the record of what each adds.
Context: [`00_start.md`](00_start.md) "Analysis", "Decisions".

## Goals

1. An EditMode test fixture: a brig and a sloop built in code (as `BroadsideTests` builds them), each with a `WaveRider` on a `WaterSurface` with the game's `SO_WaterSettings` and its clock pinned, and the sloop's `ShipDamage` at a set health.
2. Hits counted per volley over a set of wave phases (16 across the long wave's period), at sloop health 1 and 0.3, at 40 and 80 m on the brig's beam (the gunnery's range is 90 m).
3. The numbers before the fix, in "What the implementation found".

## Plan

- The game's own assets, loaded with `AssetDatabase` as `BuiltModelTests` does: `SO_Ship_Brig`, `SO_Ship_Sloop`, `SO_Gunnery`, `SO_WaterSettings`; the hull's box built from the type as `BroadsideTests` builds it.
- Read `BroadsideTests`' and `WaveRiderTests`' fixtures first and reuse their builders; a shared helper only if both tests need the same one.
- For each phase: pin the clock, tick the riders until the hulls settle on the water, let the brig fire one volley (its `Tick`), tick `Cannonballs` until every ball has ended, count the hull hits on the sloop.
  Flight time is a second or two; the pinned clock has to move with the ticks so the water moves under the balls (pin it each tick to start + elapsed).
- The test asserts the criterion of Q4 (at least 90% of the whole target's hits over the phases, no phase losing more than half its balls). It fails now on the damaged case; it is committed marked `[Ignore("fails until the aim is fixed")]` or as the first commit of phase 2, whichever the gates allow (a red EditMode suite does not pass the gates).
- Also log, per phase, the aim point's height, the water at the near side at firing and at arrival, and where each lost ball ended: the data behind Q2's answer, which the fix uses.

## Out of scope

- Any change to the game code; the simulator.

## Done when

- The test runs in the EditMode suite and shows the loss at health 0.3 and none (or near none) at health 1; the numbers are in "What the implementation found".
- The gates pass (with the test ignored until phase 2).

## What the implementation found

Test in `1404727`: `AimAboveWaterTests`, the game's brig, sloop, gunnery and water assets, one volley of 9 per run from a fresh battery, scatter seed paired between the two healths.
The sloop is a copy of the real one with a hull strength of 1000, so the volley's hits do not sink it mid-count.

- Hits of 144 balls (16 sea states x 9):

  | distance | health 1 | health 0.3 | Q4 (>= 90%, no volley losing over half) |
  | -------- | -------- | ---------- | ---------------------------------------- |
  | 40 m | 144 | 122 | fails: 85%; states 14, 15 lose 5 and 8 |
  | 80 m | 135 | 90 | fails: 67%; states 0, 1, 12 to 15 lose 5 to 9 |

- A whole sloop also loses balls at 80 m in the deepest troughs (states 13 to 15: 2, 4, 3), 0.1 to 2.4 m short; none at 40 m.
- The analysis was partly wrong: at the moment of firing the aim point is above the water at the sloop's near side in every run, by 0.05 to 1.1 m at health 0.3 and 0.9 to 2.0 m at health 1.
  The balls are lost to the water as it stands when they arrive, 1 to 1.5 s later, and to crests a few metres short of the hull; the damaged hull leaves less margin.
  So the water has to be read at the ball's arrival (Q2 b), and the margin it leaves matters more than the near side at firing.
- A few balls at 40 m (states 0 to 3, 2 each, at both healths) fall 3 to 12 m short of the sloop, far from its hull; not traced (the brig heaves and rolls too, which moves its muzzles).
- The whole sweep (4 x 16 volleys) runs in about 1 s.
