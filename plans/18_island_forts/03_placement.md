---
status: done
---

# Phase 3 - In the world

## Overview

Forts by half the villages and the fixed one, built with their island, a bar over them and an icon on the maps.
Context: [`00_start.md`](00_start.md), depends on [`02_fort_combat.md`](02_fort_combat.md).

## Goals

1. The settled island's record says whether it has a fort and where: drawn from its seed, always on the fixed island.
2. `WorldStreamer` builds a fort with its island from a pool of `PF_Fort`, `Restore`s it, and releases it with the island.
3. A bar over a fort within reach, as over a ship.
4. A fort icon on the minimap and the full map once its cell is explored.

## Plan

The place (`WorldGenerator`, `IslandSettlement`):

- `HasFort`: a hash of the island's seed on a stream of its own under `FortShare` (0.5); true on the fixed settled island.
- The fort stands beyond one end of the strip, the end drawn from another bit of the seed: from the pier's root, `FortAlong` (about 70 m, past the strip's 50 m half and the village's 45 m) along the shore, then from a point out at sea (`FortAlong` along and well seaward, since a wobbly coast can put the tangent's point on land) inland along the bearing to where the ground first reaches 1 m, using the island's own height as the pier's root does.
  It faces out from the island's centre, so its arc covers the water off the village's end and the pier's approach.
- A fort's rectangle (about 30 x 28 m) is kept clear of the village's buildings and the pier by that offset; `check` in tests over many seeds that it stays off the strip and the pier.
- Ordinary islands that would overlap the fort are dropped as for the keep-clear area, if the fort can stand outside it; else the keep-clear area grows to hold it.

The streamer:

- A third pool beside the islands and villages: `PF_Fort` instances, the scene's `Cannonballs` and `CombatEffects` handed to each (by `Configure` or a `Use` call, as the respawned ships get the world).
- Placed at the fort's point at y 0, turned by its facing; `Restore` on placing; hidden and returned with its island.
- Settled at the phase's review: the prefab cannot hold scene objects, so `Fort` gains a public `Use(balls, effects)` and the streamer holds serialized references to the scene's `Cannonballs` and `CombatEffects` (set by the editor method), handed to each fort it creates.
- `ShipBars` looks on the gunnery's `Targets` mask for `IGunTarget`s, the bar at `BarPoint`, instead of the ships' layer and `Broadside`.

The view:

- `ShipBars` lists the gun targets within its reach on the ships' and the fort layers, the bar over each target's bar point; red as for any other side.
- `textures.py map_icons` draws a fort icon (a small tower, in the village icon's style); `SO_MapStyle` gains its icon, tint and sizes; the minimap and the full map add a fort marker beside each explored village that has one.
- The scene's references through an editor method in batch mode, deleted after.

Tests:

- EditMode: `HasFort` about half over many settled islands, always on the fixed one; a fort's place off the strip, the pier and the water's edge; the streamer builds and releases a fort with its island.
- PlayMode: the fixed village's fort in the Game scene, whole, firing at the player's sloop brought within range, silent beyond it; the fort icon on the minimap once its cell is explored, not before.

Captures (the sequence capture, `CAPTURE_RANDOM_SEED=7`):

- The fixed fort from the start, from helm height out at sea at about 150 m, and a fight: the sloop abeam of the fort, balls both ways.
- The first Unity look at the fort's scale beside the village, its base on the ground behind it.

## Out of scope

- Forts in pairs across a channel, a fort that stays down: candidates for the spec's Next list (phase 4).

## Done when

- Tests and gates green.
- The captures shown to the user.

## What the implementation found

- Placement and streaming (first part): `HasFort` on stream 3 of the island's seed, the end of the strip on stream 4 (the streamer's layout and mirror use 1 and 2); 50.6 % of 3762 settled islands over six seeds, the fixed one on every seed.
- `FortAlong` is 85 m, not about 70: the fort faces out from the island's centre, so its inland corner on the pier's side turns back toward the pier line. Swept: at 80 m the footprint met the strip on 182 of 1904 islands, at 85 m on none, the nearest 3.2 m from the village's buildings; each metre further gains a metre and loses about 7 points of the pier's end in the arc.
- The first version stopped the march at 1 m ground, which left the front 27 m inland on average and the ground behind up to 8.8 m: the shore rises slowly. Sent back at review: the front now stands where the ground crosses the waterline (`FortGround` 0), the water 0.7 m out on average, 1.5 m at most; the ground under the footprint 1.7 m on average, 3.9 m at most.
- The pier's end is in the fort's arc and range on about 70 % of forts.
- 4 of 1906 drawn forts are dropped where the shore curves back inside 85 m along.
- Ordinary islands overlapping the footprint are dropped; the fort always lies outside the keep-clear area, so it did not need to grow.
- `WorldSurvey` draws the forts.
- Bars and icons (second part): the delegated run was stopped by an API safeguard partway, its edits left in the tree; finished in the main session at the user's request.
  `IGunTarget` gained `Health` for the bars; `ShipBars` looks on the player's gunnery's `Targets`.
- The first fort icon, a round tower ringed with blocks, read as a settings gear; redrawn as the fort's horseshoe plan with three embrasures, red as the enemy's ships, 8 px on the minimap and 12 px on the full map.
  At the HUD's scale on the 640 x 480 capture it shows as a small dark red mark on the shore; its size is for the phone run to judge.
- Rebuilding the map icons changes `T_MapIcon_Frigate.png` (the frigate's hull has changed since the icon was made); kept as committed, out of this phase.
- Saving `SO_MapStyle` wrote out fields that had stayed at their code defaults; no change in play.
- The fight capture with the HUD showed no bar over the fort: `ShipBars` mapped screen points as on an overlay canvas, and the capture draws the HUD through the camera. It now maps through the canvas's camera when the canvas has one (a test on a camera-drawn canvas, failing before the fix); in the game, an overlay, nothing changes.
- Captures (seed 7, the fixed fort at (-470.6, -53.7), facing 35.7 degrees): from helm height 150 m out, from above, and the sloop 80 m off its front, abeam: the front stands on the waterline, the barrels hardly show over the parapet at sailing distance, the sloop takes the fort to 0.55 in 14 s and is hit in turn.

