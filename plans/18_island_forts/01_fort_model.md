---
status: done
---

# Phase 1 - The fort model

## Overview

The fort built in Blender like the ships and the village, before it fights or is placed.
Context: [`00_start.md`](00_start.md).

## Goals

1. A fort builder in `Tools/asset_builders/builders/`, `fort.py`, exporting `Fort.fbx`: a horseshoe battery of about 30 m across and 28 m deep, its gun platform 9 m above the model's origin (the waterline), a parapet with six embrasures on the seaward curve, and a small square tower or magazine at the back.
2. Six guns on truck carriages behind the embrasures, the barrels as objects of their own that turn (`FortGun0` to `FortGun5`), from the ships' carriage and barrel shapes.
3. One material slot, `Palette`; triangles reported by `build.py`, about 3 to 4 k as a starting target.

## Plan

- The local frame: the origin at the waterline under the middle of the seaward face, Blender -Y out to sea (Unity +Z, as the village's), +Y inland, Z up.
  The stonework reaches from 4 m below the origin (into the beach and the ground behind it) to the platform at 9 m, the parapet 1.2 m above the platform, the tower about 6 m above it.
- The shape, from the research's main proportions only (Fort Louvois's horseshoe 52 x 55 m with 16 embrasures, St Mawes's 14 m tower, a minor battery of 4 to 9 guns): a seaward half-round or three-sided front, straight flanks back to a rear wall, a stone ramp or stair up the back, a battered (sloping) outer wall.
- Swatches: stone in two tones (the village's stone may serve), the guns' iron and carriage wood already in the palette; any new swatch appended after the village's so every other model keeps its pixels.
- The guns: the carriage and barrel shapes of `builders/ship/props.py` reused, a per-gun function factored out of `cannons` and `barrels` if they only take a ship's ports; the ships' FBX unchanged (their triangle counts the same before and after).
  Each barrel points out through its embrasure at rest, along the line from the fort's centre to the embrasure, so the six cover the front's half-round.
- `build.py fort --no-fbx` prints the guns' mouths in the fort's space (Unity axes), as the ships' builders print `guns`, for the fort's settings in phase 2.
- Probe renders from above and from out at sea at helm height, with a 1.8 m figure and a 34 x 9 m brig box as scale marks (`probe_only`, as the village's).
- `ModelSetup` maps the slot to `M_Palette`.
- `docs/building_assets.md`: the fort builder, its frame and its guns.

## Out of scope

- The collider, the fort's settings and its firing (phase 2); placing it (phase 3).
- A flag, people, a furnace for heated shot.

## Done when

- Probe renders shown to the user.
- Triangles and slots reported; the ships' triangle counts unchanged.
- Gates green.

## What the implementation found

- `Fort.fbx`: 3171 triangles in one `Palette` slot, the stonework, tower, stair and carriages 1923 (object `Fort`), each barrel 208 (`FortGun0` to `FortGun5`, lowest Unity x first); about 31 x 28 m for the horseshoe, 36 m deep with the stair down the back.
- The front is 12 faces over 180 degrees with an embrasure at every second corner, so the guns stand 30 degrees apart; mouths at 9.85 m, printed by `build.py fort --no-fbx` for the fort's settings.
- `props.py` gained `carriage`, `barrel` and `trunnions` per gun, which the ships' `cannons` and `barrels` now call; the four ships' FBX rebuild byte-identical (a first version moved vertices by one ulp through float32 arithmetic, rewritten).
- `ModelSetup` needed no change: it maps slots by name.
- Two swatches appended, `stone_pale` and `stone_dark`; the village's `preview_material` and `flip` made public for the fort's builder.
- A rebuilt `Fort.fbx` differs from the committed one only in the probe texture's path, as the village's does.
- The barrels show only a little above the 0.6 m sills at sailing distance; left for the Unity captures to judge.
