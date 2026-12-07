---
status: draft
priority: 0
description: |
  Put the learned brig captain into the real game scene against the player. The simulator gains
  terrain, grounding and forts first, so the captain is trained in a world like the one it will sail.
depends_on: [22_rl_pirates, 25_aim_above_water]
comment: |
  Spun off from 22_rl_pirates (Q15, 2026-12-06); that folder's phase 5 trains against varied sloops first.
---

# The learned brig in the game

## The note

From the user, 2026-12-06, answering `22_rl_pirates/00_start.md` Q15: "b + fort as well".
That is: after the varied-opponents phase of `22_rl_pirates`, a new folder for terrain, forts and the learned brig in `Game.unity` against the player.

## Where it comes from

`22_rl_pirates` built a JAX simulator of the game's ships, guns and damage on open sea (`Tools/sim/`), trained a brig captain in it, and ran that captain in the game through `LearnedHelm`, in PlayMode captures only.
From the same start the game and the simulator agreed to within a second and a hit.
Its phase 4 ranked the simulator's gaps (`22_rl_pirates/04_fidelity_review.md`): the opponents first (that folder's phase 5), then terrain and grounding, which stand between the brig and the real scene full of islands; forts were added by the user.
Read `22_rl_pirates/00_start.md` (the rules read from the game's code, "Contact and grounding", "Forts", "The terrain") and its phase files before planning here.

## First thoughts, to be planned when picked up

- Terrain: a height grid saved from `WorldGenerator.HeightAt` (and the piers from `PierAt`) around a training area, grounding as `HullContact` does it, an observation of nearby land.
- Forts: static, the `Fort` timers and arcs, as the simulator's batteries; whether the brig observes them.
- The brig in `Game.unity`: on which pirate ship, and what the game spec and `docs/systems/combat.md` then say; this plan changes what the game is, so it updates `docs/functional-specs.md` by its last phase.
- Firing while turning fast: from `22_rl_pirates/00_start.md` Q17, the game and the simulator side by side for volleys fired from a brig in a hard swing, over many starts, after `25_aim_above_water` keeps the guns' aim above the water (phase 6 of `22_rl_pirates` traced its one volley to the waves and the damage settle, which the simulator leaves out).
  After `25_aim_above_water` the game aims at the hull above the water read at the ball's arrival, and its balls go on 2 m under the water and can still strike a hull; the simulator keeps a flat sea, hulls on the waterline and balls that end at the surface. Its phase 2 put the port-circle capture inside the simulator's spread (sloop sunk 26.0 to 26.7 s against 25.7 to 33.7 s); whether the simulator needs any of it is for this folder's comparison.
- Probably also: ship contact and ramming, since the player will close in, and the enemy's type in the observation.

## Open questions

To be raised when the folder is picked up.
