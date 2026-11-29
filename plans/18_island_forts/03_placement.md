---
status: planned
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
