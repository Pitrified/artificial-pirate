---
status: done
---

# Phase 2 - Aim above the water

## Overview

The aim from Q1 a: a ship's aim point goes to the middle of the hull that shows above the water at its near side.
Context: [`00_start.md`](00_start.md) Q1 to Q3, depends on [`01_measure.md`](01_measure.md).

## Goals

1. `IGunTarget.AimPoint(along, gun, arrival)`: the gun's position and the seconds until the ball arrives.
   `Broadside`'s keeps the point's place along the hull as now and sets its height to the middle between the rail and the higher of the hull's waterline and the water at the near side (the hull's side toward the gun, at the same `along`), the water read `arrival` seconds ahead (Q2 b); at the rail when the water stands above it (Q3).
   A whole ship on a flat sea gives half the freeboard, as now. `Fort.AimPoint` ignores the two new arguments.
   `Centre`, where the barrels turn, stays as it is: it has no gun, and the barrels' lay is only shown.
2. Phase 1's test passes, its ignore removed; if the aim alone falls short of the criterion, the numbers are recorded and the ignore stays for phase 3. The existing combat tests pass unchanged or with a reason recorded.
3. `docs/systems/combat.md` "Aim" and the `IGunTarget` member list say how a ship is aimed at.

## Plan

- `Broadside` reaches the water through the `WaveRider` on its own object (`GetComponent` on the first shot, cached, since tests add the rider after the guns and an EditMode `AddComponent` runs no `Awake`; `WaveRider` exposes its `WaterSurface`), so no prefab or scene changes; without a rider or water it aims as now.
  The water ahead in time is `WaterSurface.Waves.HeightAt(x, z, Now + arrival)`.
- One shared static helper in `Broadside`, used by `Broadside.Fire` and `Fort.Fire`: the aim with `arrival` 0, `Solve` for the flight time (a `Solve` overload that also gives the last lead iteration's time), then the aim with that time and `Solve` again; it returns the velocity and the aim (the scatter scales with the aim's distance). Per ball, not per frame.
- `AimAboveWaterTests` records the aim with the new signature; its ignore comes off.
- New `BroadsideTests` cases: a whole ship on flat water is aimed at half its freeboard as before; a ship settled with water at its near side above its waterline is aimed at the middle of what shows; a hull wholly under the water's height is aimed at its rail.
- No allocation per shot; the near side is the hull's beam side facing the gun's flat bearing.
- Rerun `LearnedHelmCaptureTests`' port-circle case with `BallLog` five times, and report the volleys at damaged targets against phase 6's (1, 4, 1 of 9).

## Out of scope

- `Cannonballs` (phase 3), the scatter, the volley timing, the forts' aim, the simulator.

## Done when

- Phase 1's test passes on the Q4 criterion, or its numbers are recorded for phase 3; the gates pass (spec, compile 0/0, EditMode, PlayMode).
- The five capture runs are in "What the implementation found".
- `docs/systems/combat.md` updated; `docs/functional-specs.md` unchanged, as it says nothing of the aim.

## What the implementation found

Code in `f3235b2`, as planned: `IGunTarget.AimPoint(along, gun, arrival)`, `Broadside.AimAndSolve` used by ships and forts, the water through the ship's own `WaveRider`.

- `AimAboveWaterTests`, hits of 144 balls over 16 sea states (phase 1's in brackets):

  | distance | health 1 | health 0.3 |
  | -------- | -------- | ---------- |
  | 40 m | 144 (144) | 144 (122) |
  | 80 m | 144 (135) | 143 (90) |

  The criterion passes on the aim alone; the one ball lost lands 0.2 m short. At health 0.3 the aim now sits 0.65 to 1.16 m over the near-side water at firing (0.05 to 1.1 before). The whole sloop's losses at 80 m are gone too.
- The port-circle capture, five runs: the brig wins every one, the sloop sunk at 26.0 to 26.7 s, the brig at health 0.36 to 0.44 (15 to 17 hits taken, 17 dealt); before, one run in five lost the fight (brig sunk at 42.9 s).
  The simulator gives the sloop sunk at 25.7 to 33.7 s with 10 to 23 taken from that start, so the game now sits inside its spread.
  The brig's second volley, at the sloop at health 0.46: 8, 9, 8, 9, 8 of 9 (phase 6 of `22_rl_pirates`: 1, 8, 8, 5, 8).
  The sloop's second volley, at the brig at health 0.78: 4, 4, 4, 4, 5 of 6; its first, at a whole brig, 6 of 6 in every run. The runs still differ a little, as phase 6 saw (the first volley a frame apart).
- Gates: compile 0/0, EditMode 385/385, PlayMode 40/40; `docs/systems/combat.md` "Aim", the `IGunTarget` members and the tests list updated.
