---
status: done
---

# Phase 2 - Village and pier models

## Overview

The models, built in Blender like the ships, before they are placed.
After phase 1, which fixed the strip they stand on.
Context: [`00_start.md`](00_start.md), depends on [`01_regions.md`](01_regions.md).

## Goals

1. A village builder in `Tools/asset_builders/builders/`: 8 to 12 houses of about 5 x 8 m, a storehouse and a tavern of 10 to 16 m, laid out loosely with tracks of 3 to 5 m left between them; walls, roofs, doors and windows as shapes, the period's timber and plaster with thatch or shingle roofs.
   3 or 4 layouts, each its own FBX of few draws, which a settled island picks from its seed, mirrored or not (`00_start.md` Q12); the count and footprint as parameters, for a hamlet or a town later.
2. A pier builder: about 50 x 8 m of planking on piles, standing from above the waterline down to the seabed, with bollards along both faces.
3. Few material slots (named slots as `docs/building_assets.md` says), so a village is a few draws; triangles reported by `build.py`, a few thousand for the village and the pier together as a starting target.

## Plan

Settled at the phase's review, 2026-11-28.

- One builder, `village.py`, making objects `Village0` to `Village3` (the layouts) and `Pier` in one FBX, `Village.fbx`; the layout is the object Unity shows.
- The local frame is the settlement's: the origin at the pier's root at the waterline, Blender -Y out to sea (Unity +Z, so the game turns it by the settlement's bearing), +Y inland, Z up.
- The village stands inland of the origin: buildings from about 12 m inland (behind the beach) to the strip's 60 m, across at most 90 m, leaving the pier's line clear for a track up from the pier.
  The strip's ground is 1 to 3 m but not flat, so every building has a foundation reaching 3 m below its floor, and floors stand at 2 m.
- One material slot, `Palette`, for every building and the pier: new swatches in `builders/palette.py` (plaster, timber, thatch, shingle, stone, door, window, pier wood), appended after the existing ones so the ships' swatches keep their places; `textures.py palette` repaints `T_Palette.png`.
  So a village is one draw and the pier one draw.
- Houses: a box with a gable roof overhanging a little, a door and two or three windows as inset faces; some plastered, some timber; roofs thatch or shingle.
  The storehouse is longer and lower, the tavern two storeys.
  About 100 to 250 triangles a building; a few barrels or a well where they help the read, from the existing barrel shape if it can be reused.
- The pier: from 5 m inland of the root to 50 m out, 8 m wide, its deck 1.5 m above the waterline; piles in two rows every 5 m down to -20 m (the seabed); bollards along both faces.
- Proportions from the research's numbers (Ferryland's house 4.5 x 13.3 m, Port Royal's timber house 11.6 x 8.2 m), main proportions only; no photograph matching, since the village is judged at sailing distance.
- Probe renders from above and from a three-quarter view out at sea, with a 1.8 m figure and a 34 x 9 m box for a brig at the pier, as scale marks in the probe only (a probe-only parameter, not exported).
- `ModelSetup` maps the FBX's slot to `M_Palette`.
- `docs/building_assets.md`: the village builder, its layouts and its frame.

## Out of scope

- Placing them in the world, the ground under the pier, the map (phase 3).
- A Unity capture of the village: it is not in any scene until phase 3, whose captures judge it.
- A battery, moored ships, people.

## Done when

- Probe renders of each layout and the pier shown to the user.
- Triangles and slots reported.
- Gates green.

## What the implementation found

- Four layouts of 13 or 14 buildings (10 or 11 houses, a storehouse, a tavern, wells and barrels): 2494 to 2866 triangles each; the pier 868; one slot, `Palette`.
- Eleven swatches appended to the palette (plaster in two tones, timber in two, thatch, shingle, stone, door, window, pier wood, pile); the ships' eleven are pixel-identical.
- `build.py` gained a `probe_only` property: objects with it stay out of the FBX and the counts, so the scale marks never reach Unity.
- `check_layout` raises on a building off the strip, on the pier's line or under 3 m from another.
- The probe's Palette material loads the palette texture, so the FBX carries a texture reference the ships' do not; Unity ignores it, `ModelSetup` maps the slot to `M_Palette`.
- On 3 m ground a door can sit up to 1 m below the ground: the foundations are 3 m, the floors at 2 m. Phase 3 places by `HeightAt`.
- The tavern's ridge is 11.4 m above its floor; left for the Unity capture to judge.
- Mirroring a layout (negative scale) is untested.
