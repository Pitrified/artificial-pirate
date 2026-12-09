---
status: planned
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
- `sim/forts.py`: a fixed number of fort slots per environment (proposed 4, masked), filled from the patch's list at reset; their timers in the state; `forts.tick` beside `guns.tick`, launching through `balls.launch` with the fort as firer (a firer index past the ships).
- A fort as a target: the ships' `guns` look picks the nearest target of another side among ships and forts, as `Broadside.Look` does; a ball strikes a fort's box (its `BoxCollider`, 31.2 x 10.2 x 28 m from its front) for the firer's damage over 2.4. The brig never targets one (same side).
- The observation: after the rays, the nearest fort of the own side that can fight within `FORT_SEE_M` 240 m: range over it, sine and cosine of its bearing off the bow, and 1 when there is one (all 0 and range 1 when not). The mirror negates the sine.
- The reward is unchanged: health the sloop loses to a fort counts for the brig as any damage to the enemy does.
- `Tools/sim/README.md`: forts and the observation.

## Out of scope

- Forts on the open-sea scenarios; forts as land for grounding (their stonework stands on the shore, which the height grid already stops ships at).

## Done when

- Tests worked out from `Fort.cs`, as `FortTests` checks the game: a fort bears on a ship within its range and arc and not beyond or behind; its guns one at a time 1.7 s apart, each reloading 10 s; a ship far to one side fired at only by the guns whose arcs hold it; a ball's damage over the target's strength; silenced at 0 health; a sloop's broadside taking a fort's health; the fort observation and its mirror.
- `uv run pytest` passes; `bench.py` with forts, in the log.
