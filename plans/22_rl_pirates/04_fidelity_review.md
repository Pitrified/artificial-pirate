---
status: done
---

# Phase 4 - The fidelity review

## Overview

Decide what to invest in next, from what the game run showed rather than from a wish to match the game.
Context: [`00_start.md`](00_start.md) Q10, depends on [`03_policy_in_game.md`](03_policy_in_game.md).

## Goals

1. A list of the gaps between the simulator and the game, each with what it cost in the game run (seen, suspected, not seen), its cost to close, and a value.
2. The next investment chosen with the user, as phases here or a new folder.

## Plan

- Candidates known today: ship contact and ramming; terrain and grounding; forts; frigate and giant; waves on ball hits; the phone's frame time against 1/30 s; respawn; the hull box riding low when ruined and going under while sinking (the simulator's sinking ship keeps absorbing balls for 8 s).
- For each, the evidence from phase 3 (captures, the phone run, the user's account) and a cheap experiment where the evidence is thin (train with the gap closed crudely and see whether the game behaviour changes).
- Raise the choice as questions in `00_start.md`.

## The ranked list

Written 2026-12-06 from phase 3.
The evidence: from the same start the game and the simulator agree to within a second and a hit, and none of the simulator's known gaps came into play (nearest approach 56 m, open water, no fort, no sinking ship shot at).
So the simulator is not what limits the captain yet; what it was trained against is.

| # | Gap | Seen in phase 3 | Cost to close | Value |
| - | --- | --------------- | ------------- | ----- |
| 1 | The opponents: only sloops circling to starboard at half throttle, so the brig only ever uses starboard | yes: port battery never used | low: random circle direction, throttle and radius, a straight-sailing and a turning-away sloop, in `reset`; retrain (minutes) | high: a player does not circle |
| 2 | Terrain and grounding: islands are everywhere in the game | not tested: captures were moved to open water | medium: a height grid saved from `HeightAt` around the start, grounding as the game does; an observation of nearby land | high once it sails in `Game.unity` |
| 3 | The enemy's type: the brig cannot tell a sloop from a giant | not tested | low: a one-hot of the enemy type in the observation, and frigate and giant in the simulator (their chasers and two decks) | medium |
| 4 | Ship contact and ramming | no: closest 56 m | medium: 2D boxes, the mass split and ram damage | medium once opponents close in (a player rams) |
| 5 | Forts | no | low to medium: static, the same timers | medium near villages |
| 6 | Hull box riding low when ruined, sinking ship absorbing balls | no | low | low |
| 7 | Waves on ball hits; frame time against 1/30 s; respawn | no | low to medium | low |

## Done when

- The ranked list is in this file and the user has chosen.


## What the implementation found

- Chosen (`00_start.md` Q15): b with forts. Item 1, the opponents, is phase 5 here; items 2 and 5, terrain and forts, with the brig in `Game.unity`, go to a new folder.
