---
status: done
---

# Phase 3 - Placement and the map

## Overview

The village and pier in the world, something ships can hit, and a mark on the map once seen.
Context: [`00_start.md`](00_start.md), depends on [`01_regions.md`](01_regions.md) and [`02_village_models.md`](02_village_models.md).

## Goals

1. `WorldStreamer` builds a settled island's village on its strip and its pier out from the shore's root, with the island, pooled the same way.
   The strip's land is at most 3 m everywhere, but the shore curves, so its seaward corners can be beach or water; 1 to 3 m is tested only on the centre block (25 m and more inland, 20 m either side of the pier's line). The village's buildings stand 12 to 62 m inland with 3 m foundations under floors at 2 m (phase 2), so the settlement sits at the waterline (y 0) and the capture judges whether doors sink where the ground is near 3 m.
2. Ships stop against the pier as against the shore: the pier is a rectangle on the settled island's record, checked by `HullContact` beside `HeightAt` (`00_start.md` Q11), with no physics layer and no change to the depth map; the village stands on the island, which the ships already cannot sail onto.
3. The village on the fixed settled island near the start (made in phase 1).
4. A village icon on the minimap and the full map once its cell is explored (`ExploredCells`), drawn from the island records, not from scene objects: the minimap finds ships on the ships' layer, so the villages are a second source of `MapMarker`s (heading 0).

## Plan

Settled at the phase's review, 2026-11-28, from the code.

Placement (`WorldStreamer`):

- A serialized reference to the `Village` model; a settlement object per settled island built, pooled like the island tiles: an instance of the model with one layout object shown and the `Pier` shown.
- Placed when its island is built and released with it: position the settlement's root at y 0, yaw its bearing (Unity +Z is the model's seaward, the bearing clockwise from north, +Z north), the layout chosen from the island's seed, mirrored (x scale -1) on another bit of it.
- The scene's streamer gets the model through an editor method run in batch mode (scenes change through Unity), kept if it is a reusable setup, else deleted before the commit.
- Cost: two draws a settlement (the layout and the pier, one slot each).

The pier stops ships:

- `WorldGenerator.PierAt(x, z)`: whether the point is on a settled island's pier, asking the settled sites of the 3 x 3 cells around it, as `HeightAt` asks islands.
- `HullContact.Aground` adds it beside the height test at the leading end, so a ship whose bow or stern meets the pier takes the blow and stops as on a shore; a hull lying alongside is not stopped, as a hull beside a shore is not.

The map:

- A village icon drawn by `textures.py map_icons` (a small house from above, in the ships' icons' style), `SO_MapStyle` gaining the village's icon, tint and size.
- `Minimap`: a pool of village markers beside the ships', filled from the settled sites in its window whose cell `WorldMap.Explored` holds; redrawn when the window or the explored version changes, not every frame.
- The full map: `GameManager`'s markers gain the villages in the composed area whose cell is explored, after the ships so the player's stays first.
- `docs/systems/world.md` and `docs/systems/ui-system.md` (or the page that owns the map's markers) updated.

Tests:

- EditMode: `PierAt` true on the pier and false beside it and off a settled island; a hull's leading end on the pier is aground, beside it is not; the streamer builds a settlement with its island and releases it with it.
- PlayMode: the fixed village built near the start in the Game scene; the village icon on the minimap once its cell is explored, not before.

Captures (`SceneCapture`, with an eye and a target):

- The fixed village from the start, from the chase camera's height and from the helm's, and close by the pier with the scene's brig moved alongside if the capture can place it, else beside a known size.
- The first Unity look at the village models (palette, scale, the tavern's height, the island mesh's faceting on a settled island), so a fix to the builder may come here.
- `-captureBudget` with a village in view: draws and triangles.

## Out of scope

- Using the dock (in the spec's Next list).
- Moored ships at the pier.

## Done when

- Tests and gates green.
- The captures shown to the user.
- Draws and triangles with a village in view measured in the editor.

## What the implementation found

- Settlements are pooled with their island tiles: one layout from the island's seed (a hash on stream 1), mirrored by another (stream 2), the pier never mirrored so it stays on its rectangle.
- `PierAt` asks the 3 x 3 cells' settled sites; `Aground` tests the leading end only, so a hull lying alongside is not stopped, as beside a shore.
- The minimap keeps the explored settled islands of the 3 x 3 cells around the ship, rescanned when the cell or the explored cells change; the full map adds them after the ships. An existing full-map test now subtracts the villages from the others it counts.
- `SceneCapture` renders the scene in edit mode, where the streamer builds nothing, so the captures used the sequence capture; a new game draws a random world seed, so `CAPTURE_RANDOM_SEED` was added to make it repeatable.
- The captures (seed 1547616051, from `CAPTURE_RANDOM_SEED=7`): the village and the pier read beside a brig, from 210 m at helm height, and from the start, where two villages are in view; the tavern's height reads right.
- The settled island's sand-to-grass edge steps in 9 m stairs: Q14 b, phase 4.
- Draws and triangles with a village in view are not measured in the editor (no edit-mode view of streamed islands): from the model, a settlement is 2 draws and about 3.7 k triangles; the phone run measures it.
- Mirroring reads right in the captures.
