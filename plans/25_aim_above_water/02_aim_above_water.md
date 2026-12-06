---
status: planned
---

# Phase 2 - Aim above the water

## Overview

The aim from Q1 a: a ship's aim point goes to the middle of the hull that shows above the water at its near side.
Context: [`00_start.md`](00_start.md) Q1 to Q3, depends on [`01_measure.md`](01_measure.md).

## Goals

1. `IGunTarget.AimPoint` takes the gun's position; `Broadside`'s puts the point, along the hull as now, at the middle between the rail and the higher of the hull's waterline and the water at the near side (half the beam toward the gun), read at the ball's arrival (Q2 b); at the rail when the water stands above it (Q3).
   `Centre` follows, so the barrels turn where the balls go. `Fort.AimPoint` ignores the gun.
2. Phase 1's test passes, its ignore removed; if the aim alone falls short of the criterion, the numbers are recorded and the ignore stays for phase 3. The existing combat tests pass unchanged or with a reason recorded.
3. `docs/systems/combat.md` "Aim" and the `IGunTarget` member list say how a ship is aimed at.

## Plan

- `Broadside` reaches the water through its ship's `WaveRider` (a reference set like `_damage`, or read from the rider); no scene lookup. Without water it aims as now.
- `Solve` gives its flight time (the last lead iteration's), and the aim is solved twice: once onto the hull's point for the time, once onto the corrected point. The extra solve is per ball, not per frame.
- No allocation per shot; the near side is the hull's beam side facing the gun's flat bearing.
- The prefabs and the Game scene: if `Broadside` needs a new serialized reference, it is set through an editor script in batch mode, not by editing YAML.
- Rerun `LearnedHelmCaptureTests`' port-circle case with `BallLog` five times, and report the volleys at damaged targets against phase 6's (1, 4, 1 of 9).

## Out of scope

- `Cannonballs` (phase 3), the scatter, the volley timing, the forts' aim, the simulator.

## Done when

- Phase 1's test passes on the Q4 criterion, or its numbers are recorded for phase 3; the gates pass (spec, compile 0/0, EditMode, PlayMode).
- The five capture runs are in "What the implementation found".
- `docs/systems/combat.md` updated; `docs/functional-specs.md` unchanged, as it says nothing of the aim.
