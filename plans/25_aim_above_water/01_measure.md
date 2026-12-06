---
status: planned
---

# Phase 1 - Measure the lost balls

## Overview

A test that reproduces phase 6 of `22_rl_pirates` deterministically, without the game scene: volleys at a damaged ship in a trough lose balls to the water, at a whole one they do not.
It is the failing test the fixes of phases 2 and 3 make pass, and the record of what each adds.
Context: [`00_start.md`](00_start.md) "Analysis", "Decisions".

## Goals

1. An EditMode test fixture: a brig and a sloop built in code (as `BroadsideTests` builds them), each with a `WaveRider` on a `WaterSurface` with the game's `SO_WaterSettings` and its clock pinned, and the sloop's `ShipDamage` at a set health.
2. Hits counted per volley over a set of wave phases (16 across the long wave's period), at sloop health 1 and 0.3, at 50 and 120 m on the brig's beam.
3. The numbers before the fix, in "What the implementation found".

## Plan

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
