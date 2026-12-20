---
status: done
---

# Phase 2 - Forts in the simulator

## Overview

A fort fights on the pirates' side: near a village it fires at the player, never at the brig.
This phase adds the export's forts to the simulator as static batteries on the brig's side, and the nearest fort to the brig's observation.
Context: [`00_start.md`](00_start.md) "Forts in the simulator", Q6; depends on [`01_terrain.md`](01_terrain.md).

## Goals

1. Forts in the simulator with the `Fort` rules, firing at the sloop through the simulator's ball code.
2. The sloop's guns fire at a fort in arc as the game's do, and take its health.
3. The brig observes the nearest fort that can fight within 240 m.

## Plan

- Read `Fort.cs` and `SO_Fort.asset` again before writing; the rules from `docs/systems/combat.md` "Forts":
  range 120 m, 90 degrees either side of its +Z; six guns (mouths from `SO_Fort.Guns`, in the fort's space), each bearing 45 degrees either side of its rest direction; every 0.25 s it looks for the nearest target; while it has one it fires every 1.7 s its next loaded gun whose arc holds it, left to right, skipping guns that do not bear; each gun reloads 10 s; a shot is `AimAndSolve` onto the ship's aim point, held within the gun's arc, scattered as a ship's; ball damage 0.06; strength 2.4; silenced at 0 health.
  The numbers are read from `SO_Fort.asset` as `TYPES` reads the ship assets, not copied.
- **The guns' rest directions** (review, 2026-12-20): `PF_Fort` has barrels, so a gun bears about its barrel's rest direction, not the fort's facing.
  The barrels point from the front's centre out through each embrasure (`Tools/asset_builders/builders/fort.py`, `_gun_angles`), so the six rest bearings are -75, -45, -15, 15, 45, 75 degrees off the facing, gun 0 on the left (-X); that centre is (0, -15.6) in the fort's space, where the lines through the mouths meet.
  The simulator takes each bearing as the direction from that centre to the gun's mouth, so it follows `SO_Fort.Guns`; a test checks it gives the six angles.
- **Forts stand at y 0** with the yaw `facingDeg` (`WorldStreamer` places them so); a mouth's height is its `SO_Fort.Guns` y, 9.85 m.
- `sim/forts.py`: a fixed number of fort slots per environment (4, masked: the export's patches hold 1 to 4), filled from the patch's list at reset; their timers in the state; `forts.tick` beside `guns.tick`, launching through `balls.launch` with the fort as firer (a firer index past the ships).
- A fort as a target: the ships' `guns` look picks the nearest target of another side among ships and forts within the ship's range (90 m) and the battery's arc, measured to the fort's root, as `Broadside.Look` does; a silenced fort is no target.
  A ship's shot at a fort aims at `Fort.AimPoint`: across the box's width (`along` times its half width 15.6 m) at `AimHeight` 5 m, at the box's centre 14 m inland of the root; a fort does not move, so no lead.
  A ball strikes a fort's box (its `BoxCollider`, 31.2 x 10.2 x 28 m, centre (0, 5.1, -14) in the fort's space) for the firer's damage over 2.4. A fort's own balls pass through its box. The brig never targets one (same side).
- **Balls end at the ground** (review, 2026-12-20): the game's `Cannonballs.StrikeGround` ends a ball where its point is under `HeightAt` over land (height above the sea); the simulator's balls do not, which phase 1 left out.
  It matters here: a fort stands on the shore, so a sloop's low shot at it and a fort's shot past a headland hit the ground in the game.
  `balls.fly` gains the check with `terrain.height_at` on the episode's patch, after the hulls and forts, as the game's order is; the open-sea scenarios keep no ground.
- The observation: after the rays, the nearest fort of the own side that can fight within `FORT_SEE_M` 240 m: range over it, sine and cosine of its bearing off the bow, and 1 when there is one (all 0 and range 1 when not). The mirror negates the sine.
- The reward is unchanged: health the sloop loses to a fort counts for the brig as any damage to the enemy does.
- `Tools/sim/README.md`: forts and the observation.

## Out of scope

- Forts on the open-sea scenarios; forts as land for grounding (their stonework stands on the shore, which the height grid already stops ships at).

## Done when

- Tests worked out from `Fort.cs`, as `FortTests` checks the game: a fort bears on a ship within its range and arc and not beyond or behind; its guns one at a time 1.7 s apart, each reloading 10 s; a ship far to one side fired at only by the guns whose arcs hold it; the six rest bearings; a ball's damage over the target's strength; silenced at 0 health; a sloop's broadside taking a fort's health; a ball ending at the ground over land and flying on over water; the fort observation and its mirror.
- The old duel scenarios bit-identical from fixed keys, as phase 1 checked.
- `uv run pytest` passes; `bench.py` with forts, in the log.

## What the implementation found

- The rules copied from `Fort.cs` needed no change from the reviewed plan; the box is read from `PF_Fort`'s `BoxCollider` and the numbers from `SO_Fort.asset`.
- A 5 m shore does not stop a sloop's shot at a fort: balls come down onto the box from above the ground, in the game as here; the ground test uses a 12 m shore.
- Choices where the plan was silent: forts are on side 0, the brig's, in every scenario; balls that strike a fort, and a fort's balls, are not counted in `SimState.hits` (still "struck a ship"), while the health a fort takes off the sloop counts in the reward as any enemy damage; a fort's ball leaves from the mouth at rest (the game's turned barrel moves it about a metre); a tie in distance between a ship and a fort goes to the ship.
- In a 512-env sanity run on the real export with a random brig, fort balls flew (up to 15 live of the 64-ball pool, none dropped) and fort health fell to 0.70 at worst.
- GPU bench at 4096 envs: 424k env steps/s on terrain with the export's 65 forts, against 464k without forts in phase 1 (about 8 % slower); open sea 1.25M, unchanged.
- The open-sea duels are bit-identical to before the phase from fixed keys (724 arrays, the reference regenerated from a clean copy of the previous commit).

