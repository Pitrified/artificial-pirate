---
status: planned
---

# Phase 3 - Balls under the water

## Overview

A ball that meets the water just short of a hull goes on under it for a short reach and can still strike the hull below the surface, as shots "between wind and water" did.
It comes after the aim (phase 2), so phase 1's test shows what each adds.
Context: [`00_start.md`](00_start.md) Q1 ("and b") and "Decisions".

## Goals

1. `Cannonballs`: on entering the water a ball raises `HitWater` (the splash, ripple and foam) once and goes on along its arc; the hull ray keeps running; the ball ends when it has gone `_underwaterReach` (2 m to start, a serialized setting with a tooltip) under the water, or on a hull or the ground as now.
   Hidden while under water.
2. A `BroadsideTests` case: a ball aimed 1 m short of a hull at the waterline strikes it after a splash; one aimed 5 m short does not.
3. Phase 1's test rerun, its numbers next to phase 2's.
4. `docs/systems/combat.md` "The balls" says it.

## Plan

- `Ball` gains the distance gone under water (negative or a flag while above); the water check sets it on entry instead of ending the ball, and adds the step's length each step under water.
- No new event: `HitWater` on entry, `HitHull` if it strikes; `CombatEffects` then shows a splash and splinters, which is what happened.
- A splash no longer means a lost ball: `AimAboveWaterTests` and `BallLog` count a ball lost when it ends without a hull hit (launched less hits), not on `HitWater`; any other test counting `HitWater` as a miss is checked the same way.
- The scene's `Cannonballs` keeps the default from the field; no scene edit needed unless the value changes, and then through an editor script.

## Out of scope

- Drag or slowing under water; balls skipping off the surface; the simulator (`23_learned_brig_in_game` notes the difference: its balls end at a flat sea).

## Done when

- The new test and phase 1's test pass; the gates pass.
- Phase 1's numbers after this phase are in "What the implementation found", beside phase 2's.
- `docs/systems/combat.md` updated.
