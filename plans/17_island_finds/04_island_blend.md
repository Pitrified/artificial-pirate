---
status: done
---

# Phase 4 - Sand and grass blended on the islands

## Overview

The settled islands' size showed the island mesh's material chosen per quad: the sand-to-grass edge steps in 9 m stairs (`00_start.md` Q14).
Blending sand and grass by height in one material removes the steps on every island and halves the islands' draws.
After phase 3, whose captures found it; before Verify, whose phone run measures the draws it frees.
Context: [`00_start.md`](00_start.md), found in [`03_placement.md`](03_placement.md).

## Goals

1. One island material: sand below and grass above a height, blended smoothly over a band, read per pixel from the island's local height, at today's 56 x 56 grid.
2. One submesh an island, so one draw.
3. The look at least as good: the same sand and grass colours as `M_Sand` and `M_Grass` (0.76, 0.69, 0.52 and 0.42, 0.48, 0.42), lit by the main light with the scene's shadows, ambient and fog, as URP Lit gives them today.

## Plan

- `Shaders/Island.shader`, a small URP shader in the style of `Shaders/Flag.shader` and `Shaders/Water.shader` (read both): a forward pass with the main light, receiving shadows, ambient (spherical harmonics) and fog, and the shadow caster and depth passes the islands need for the ships' and villages' shadows on them and theirs on the water.
  The blend: `smoothstep(SandBelow - band, SandBelow + band, height)` from the object-space height (the island's local y is its height above the waterline), the band and the two colours as material properties; `M_Island` holds today's colours and the 0.8 m line.
- `IslandMeshBuilder`: one submesh with every quad not left out in deep water; `SandSubmesh` and `GrassSubmesh` go, and the 0.8 m line moves to the material.
- `WorldStreamer`: one material field in place of `_sand` and `_grass`; the Game scene's streamer set through a batch-mode editor method (deleted after), its YAML diff read.
- `M_Sand` and `M_Grass` deleted if nothing else uses them (grep the scenes, prefabs and code first).
- Tests: `WorldStreamerTests.IslandMesh_FollowsTheHeightFunction` asserts one submesh with land in it (changed by design); the rest unchanged.
- `docs/systems/world.md` (streaming, the mesh builder, the cost line: one draw an island), `docs/performance-budget.md` if it counts island draws.
- Captures: the fixed village beside the pier and from the start, seed as in phase 3 (`CAPTURE_RANDOM_SEED=7`), against phase 3's for the edge and the colours; the survey's cost with one draw an island.

## Out of scope

- A finer island grid; textures on the ground.

## Done when

- The edge is smooth in the capture beside the pier, and the colours match phase 3's captures away from the edge; shown to the user.
- Gates green.
- The survey's maximum draws from islands per loaded square: half of phase 1's 50.

## What the implementation found

- `Island.shader`: forward (main light with shadows, ambient, fog), shadow caster and depth passes after `Flag.shader`; the blend over 0.5 m either side of 0.8 m looked right on the first capture.
- The capture beside the pier shows a smooth edge where phase 3's stepped; the ship's and the village's shadows on the island remain.
- The grass reads about 3 % darker than under URP Lit, its small specular gone; left as is.
- The survey: a loaded square at most 25 draws (from 50) and 42 k triangles, unchanged.
- `M_Sand` and `M_Grass` were referenced only by the scene, and are deleted.
- `world.md`'s "at most about 1.8 k triangles an island" predated the settled islands and was removed.
