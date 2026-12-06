---
status: draft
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

## Open questions

To be raised when the folder is picked up.
