---
status: done
---

# Phase 2 - A fort that fights

## Overview

A fort that fires at the player's ship and can be silenced, in code and tests, before it is in the world.
Context: [`00_start.md`](00_start.md), depends on [`01_fort_model.md`](01_fort_model.md).

## Goals

1. A gun target shared by ships and forts: what a battery looks for, what a ball strikes and damages, what a bar hangs over.
2. `Fort` (`Game.Gameplay`): its guns turn toward the nearest target of another side within its range and arc and fire one at a time; a health struck by balls; silenced at none (no fire, smoke), whole again on `Restore`.
3. `SO_Fort` with its numbers, and a `PF_Fort` prefab (the model, the component, its collider on the `Fort` layer, the barrels wired).
4. EditMode tests; the existing combat tests green.

## Plan

The target, from today's code (`Broadside.Look`, `Cannonballs.StrikeHull`, `ShipBars`):

- An interface (`IGunTarget`, or a name that matches the code) with what the callers read today from a `Broadside`: the side, whether it can still be fought (`Afloat` for a ship, not silenced for a fort), its velocity, its centre for the barrels' aim, a random aim point for a ball, the point a bar stands over, and taking a ball's damage at a point.
  `Broadside` implements it from its type and `ShipDamage` as it does today, so ship against ship is unchanged.
- The firer's ball damage reaches the ball from the firer (a ship's type's `BallDamage`, the fort's settings'), and the own-hull pass-through uses the firer's root, as today.
- `Broadside.Look` and the balls search the ships' layer and the `Fort` layer (a new layer, added through an editor method in batch mode); `HullContact`, the minimap's and the full map's ship icons keep the ships' layer only.
- Settled at the phase's review: the layers a gun looks on are one mask, `Targets` on `SO_Gunnery` (the ships' and the `Fort` layer), read by `Broadside.Look` and the fort; the balls' own serialized mask in the Game scene gains the `Fort` layer through the same editor method. `HullContact.Ships` keeps its meaning.

The fort:

- `SO_Fort` (`Assets/Settings/SO_Fort.asset`): `Range` 120 m, `ArcDeg` 90 (either side of its facing), `GunGap` 1.7 s between guns, `ReloadSeconds` 10 per gun, `Strength` 2.4, `BallDamage` 0.06, `Guns` (the mouths from `build.py fort --no-fbx`), the aim height and the bar's height.
- `Fort` looks every `LookSeconds` (the gunnery's) for the nearest target of another side, within range and the arc about its own +Z; while it has one it fires the next loaded gun every `GunGap`, through `Broadside.Solve` and the same scatter, from the barrel's mouth through the scene's `Cannonballs`; the barrels turn and recoil as a ship's do (sharing that code rather than copying it).
- Health 1, each ball taking its firer's ball damage over `Strength`; at none it is silenced: it stops firing, its barrels ease back, and it sends smoke up through `CombatEffects.Smoke` as a wreck does, from the platform.
  `Restore()` makes it whole; the streamer calls it when it places a fort (phase 3).
- `Configure(...)` for tests, as the other components have.
- `PF_Fort`: the model, a box collider on the `Fort` layer over the stonework above the water, the `Fort` component with the barrels in order; made through an editor method in batch mode, deleted after.

Tests (EditMode):

- A fort bears on a ship of another side within its range and arc, not beyond the range, not behind it, never on its own side, on the nearest; its guns one at a time a gap apart, each reloading.
- A ship's broadside bears on a fort of another side within its range and arc; a ball from it strikes the fort and takes its damage over the fort's strength; ship against ship as before.
- Silenced at no health: no more shots, smoke sent; `Restore` brings it back whole and firing.
- A fort's ball passes through its own collider.

## Out of scope

- Placing forts, bars over them, map icons (phase 3).
- Forts firing at each other or at the pirates' ships.

## Done when

- Tests and gates green, the existing `BroadsideTests` and `FightTests` unchanged and passing.
- `docs/systems/combat.md` describes the target, the fort and its numbers.

## What the implementation found

- `IGunTarget`: side, `CanFight`, `Root`, velocity, centre, `AimPoint(along)`, `BarPoint`, `BallDamage`, `TakeBall(point, damage)` (the target divides by its own strength); `Broadside` implements it as before, `Cannonballs.Launch` takes the firer as one and keeps its damage and root at launch.
- The barrels' aim and recoil moved to `GunBarrels`, shared by `Broadside` and `Fort`; `Solve`, `WithinArc`, `Spread`, `Scatter` and `Flat` are internal statics `Fort` reuses.
- `SO_Gunnery.Targets` defaults to every layer so the tests that build a gunnery in code keep working; the asset sets Ship and Fort. The balls' mask kept its field name `_ships` (a rename would reserialize the scene).
- `PF_Fort`: the collider on the root on the `Fort` layer (layer 7), a box of 31.2 x 10.2 x 28 m from the builder's numbers, not the mesh bounds (the stair reaches 36 m back); it covers the water at the two front corners outside the half-round.
- Found at the phase's review of the result: one arc for the whole fort let an end gun turn and fire through its own walls; each gun now has its own arc (`GunArcDeg` 45 either side of its rest direction), the fort's 90-degree arc still choosing the target, a gun that does not bear skipped without spending its reload.
- The prefab cannot hold the scene's balls and effects: placing a fort has to hand them over.
- A fort logs each hit at info level, as the hull's damage does not; kept for the tuning on the phone.
- EditMode 358 (9 `FortTests`), PlayMode 34; `BroadsideTests` and `FightTests` unchanged.
