---
status: planned
priority: 0
description: |
  The guns aim at half the freeboard over the target's hull, which a damaged ship settles and the
  waves heave, so at a damaged ship in a trough a broadside goes into a wave beside it. Aim at the
  part of the hull above the local water instead.
comment: |
  Spun off from 22_rl_pirates (Q18, answer a, 2026-12-06).
---

# Aim above the water

## The note

From the user, 2026-12-06, answering `22_rl_pirates/00_start.md` Q18: "a".
That is: treat the broadsides lost into the waves beside a damaged ship as a game bug, and fix the aim in a folder of its own.

## Where it comes from

`22_rl_pirates`'s phase 6 (`22_rl_pirates/06_lost_volley.md`) logged one volley ball by ball: the brig's 9 balls at a sloop of health 0.46, in a wave trough, 1 hit and 8 into the water 0 to 4 m short of its near side.
In the game:

- `ShipDamage.Settle` is (1 - health) x `DamagedSinkShare` (0.5 for every type) x freeboard below the waterline;
- `WaveRider` moves the hull child, with its mesh and collider, by the waves' heave under it less that settle;
- `Broadside.Fire` aims each gun at `IGunTarget.AimPoint`, half the freeboard over the hull in the hull's frame, so the aim goes down with the hull.

At a damaged ship low in a trough the aim point can be under the water in front of it, and the ball meets a crest first.
Whole targets take every ball in the captures; damaged ones lost up to 8 of 9 (the brig's volleys) and 3 of 6 (the player's sloop's at the brig).
The player's guns use the same code, so the player meets this finishing off a pirate.

## First thoughts, to be planned when picked up

- The aim point's height kept above the water at the target (for example the higher of the hull's aim point and the water height there plus a margin), or the aim at the highest part of the hull above the water; which one hits a ship in a trough reliably without flying over a whole one.
- A PlayMode test like `22_rl_pirates`'s ball-by-ball capture (`BallLog`): volleys at a damaged ship in a trough land as at a whole one.
- `docs/systems/combat.md` says how the guns aim; it changes with this, and `docs/functional-specs.md` if the spec says how a damaged ship is hit.
- Afterwards the simulator (`Tools/sim`) is compared again: it keeps hulls on the waterline and the sea flat, which after this fix may be close enough; `23_learned_brig_in_game` rechecks it.

## Analysis

Picked up 2026-12-06 on `feat/25_aim_above_water`.

### The code as it is

- `Broadside.AimPoint(along)` is `Hull.TransformPoint(0, Freeboard * 0.5, along * HalfLength)`, and `Centre` (where the barrels turn) the same at `along` 0.
  The hull child is where `WaveRider` put it: the waves' heave under the bow, stern, port and starboard, eased at `_response` 4/s, less `ShipDamage.Settle + SinkDepth`, pitched and rolled.
  So the aim point is half the freeboard over the hull's waterline, wherever the hull is.
- `Broadside.Fire` solves the low arc onto that point, led by the target's velocity (`Solve`), held within the arc, then scattered; `Fort.Fire` does the same with its own guns.
  The water is sampled at the moment of firing nowhere in this path: the gunner knows only the hull.
- `Cannonballs` steps each ball: a ray against the ship and fort layers, then the ground, then the water (`WaterSurface.HeightAt` under the ball); a ball under the surface ends there with a splash.
  The hull's `BoxCollider` moves with the hull child, so it settles and heaves with the mesh.
- `Fort.AimPoint` aims at a fixed `AimHeight` (5 m) across its body; forts do not heave or settle, so they are not affected.
- The numbers: freeboard sloop 2.5 m, brig 3, frigate 5, giant 10; `DamagedSinkShare` 0.5 on every type, so a ship near 0 health sits half its freeboard lower and its aim point is at its own waterline.
  The four waves (wavelengths 40, 24, 13 and 7 m) add up to about 1.4 m over or under the mean sea where they line up.
  In phase 6's volley (sloop at health 0.46): settle 0.68 m, the hull's centre about 1.5 m under the mean sea, the aim point about 0.9 m under it, the water 0 to 4 m short of the near side at +0.02 to +0.65 m; the balls come in on a shallow arc and meet that water first.
- `docs/functional-specs.md` does not say how a ship is aimed at or how a damaged one is hit; it does not change.
  `docs/systems/combat.md` "Aim" and the `IGunTarget` member list do.

### What the fix has to do

A ball aimed at a damaged ship low in a trough should hit about as often as one aimed at a whole ship, as long as some of the hull shows above the water between it and the gun; at a whole ship it should not change much (whole targets take every ball now).

### The approaches

1. **Aim at the hull that shows.** The target's aim point goes to the middle of its exposed side: between the rail (the hull's freeboard, where it is now) and the higher of the hull's waterline and the water at its near side (half the beam toward the gun).
   A whole ship on a flat sea gives half the freeboard, as now; a settled ship in a trough gives a point above the crest in front of it.
   The target computes it, since it has the hull and (through its `WaveRider`) the water: `AimPoint` gains the gun's position so it knows its near side; `Fort.AimPoint` ignores it.
2. **Balls that go on under the water for a short way.** A ball that meets the water keeps going for a metre or two (a splash where it enters) and can still strike a hull below the surface, as "between wind and water" shots did.
   The aim stays as is. It changes `Cannonballs` for every ball, adds a splash that is followed by a hit, and leaves the gunner aiming at a point under water.
3. **Settle only the mesh.** The collider and the aim point stay at the hull's unsettled waterline and only the visible hull settles.
   One line, but balls then strike air over a hull that has visibly sunk lower, and the trough still hides the hull.

Approach 1 fixes the cause (the gunner aims under the water); 2 and 3 work around it. See Q1.

### What the plan does not change

- `Cannonballs`' flight and hit tests, the scatter and the arc clamp, the fort's aim, the reload and volley timing.
- `Tools/sim`: the simulator keeps a flat sea and hulls on the waterline, which after this fix is closer to the game; `23_learned_brig_in_game` compares the two again.

## Decisions

- The aim moves to the middle of the hull that shows (approach 1, Q1): between the rail and the higher of the hull's waterline and the water at its near side, read at the ball's arrival (Q2); at the rail when a crest hides the whole hull, and the wave shields it (Q3).
- Balls also go on under the water for a short way (approach 2, Q1 "b if it's not crazy"). It is not: in `Cannonballs.Step` the water check stops ending the ball, raises the splash once on entry and starts a count of the distance under water; the hull ray keeps running each step and the ball ends when the count passes a reach (a setting, 2 m to start).
  About 20 lines and a field in `Ball`, no new event. It comes after the aim, as phase 3, so phase 1's test measures each step on its own; if the aim alone meets Q4, phase 3 still runs, as asked, and its numbers say what it adds.
  It changes every ball, the player's and the forts' included: a ball that skims into the water just short of a hull now hits it after its splash.
- The pass criterion (Q4): over the 16 wave phases, the damaged sloop takes at least 90% of the whole sloop's hits, and no phase loses more than half its balls.

## Open questions

- Q1: How should guns hit a damaged ship low in a trough (see "The approaches")?
  - a. Aim at the middle of the hull that shows: between the rail and the higher of the hull's waterline and the water at its near side.
  - b. Let balls go on under the water for a short way and hit a hull below the surface; the aim stays.
  - c. Settle only the mesh: the collider and the aim stay at the unsettled waterline.
  - Recommended: a, because the bug is where the gunner aims, the fix stays in the aim code (a few lines in `Broadside` and the `IGunTarget` signature), and the hull that is hit is the hull that is seen.
  - ANS: a, and b if it's not crazy to implement.
- Q2: For approach a, the water at the near side changes during the ball's flight (1 to 2 s; the long wave's period is about 5 s). When is it sampled?
  - a. At the moment of firing: simplest, the gunner sees the sea as it is.
  - b. At the ball's arrival, from the solve's flight time (`WaveField.HeightAt` takes a time): the gunner reads the swell, closer to where the ball meets the water.
  - Recommended: b, because a quarter of the long wave's period can move the water by its full height, and the flight time is already computed inside `Solve`; the test of phase 1 measures both, so the choice can be revisited on its numbers.
  - ANS: b.
- Q3: When the water at the near side stands above the rail, the whole hull is behind a crest. What then?
  - a. Aim at the rail: the balls meet the crest or pass just over, and the wave shields the ship for that moment.
  - b. Hold the volley until some of the hull shows.
  - Recommended: a, because it is what a sea does, it is short (a crest passes in a second or two), and holding fire changes the volley timing that the learned brig was trained on.
  - ANS: a.
- Q4: The check. An EditMode test (as `BroadsideTests` does: ships built in code, the water's clock pinned with `WaterSurface.PinClock`) fires volleys from a brig at a sloop at health 1 and at 0.3, over a set of wave phases (say 16 across the long wave's period), and counts the hits. What is "lands as at a whole one"?
  - a. The damaged target takes at least 90% of the whole target's hits, over the phases together, and no phase loses more than half its balls.
  - b. Only the total: at least 90% of the whole target's hits.
  - Recommended: a, because the bug showed as single bad volleys (8 of 9 lost), which a total can hide.
  - ANS: a.
