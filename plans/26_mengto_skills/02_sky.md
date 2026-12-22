---
status: done
---

# Phase 2 - The sky and the horizon

## Overview

A sky of our own in place of Unity's procedural one, written as one function that the sea and the islands also fade into.
Context: [`00_start.md`](00_start.md), depends on [`01_clock_and_palettes.md`](01_clock_and_palettes.md).

## Goals

1. A stylized sky with clouds, a sun and a moon, following the palettes.
2. No line where the sea meets the sky, at any hour and in any direction.
3. An answer to whether four palettes are enough.

## Plan

- **`SkyColour(direction)`** in a shared include in `Assets/Shaders/`: horizon, middle and zenith colours, and a glow round the sun, from globals set by `TimeOfDay`. No clouds and no disc in it, so it stays cheap enough for the water to call.
- **`Sky.shader`**, a skybox material in place of `M_Sky`: `SkyColour`, then the sun's disc or the moon, stars at night, and clouds.
- **Clouds**: painted shapes in a tiling texture made by the asset builders' `textures.py`, two layers drifting with the world's wind, lit on the sun's side from the palette's two cloud colours, thinning toward the horizon. A texture rather than noise in the shader, for the phone and for the stylized look.
- **The horizon**: `Water.shader` and `Island.shader` fade into `SkyColour` in the pixel's direction instead of `MixFog`'s one colour, over the same 400 to 900 m.
  Everything on URP Lit (ships, houses, forts) keeps the single fog colour, set to the horizon's average; a ship at 400 to 900 m is looked at against the horizon, at the golden hour above all, where the sky differs most by direction.
- **The palettes** gain the sky's colours and are tuned again, without tone mapping or bloom.
- **Four or more** (Q2): the halfway captures judged one by one. A blend that stays grey after its palettes and its easing were tuned gets a palette of its own; the reason goes in the log.

## Out of scope

- The water's reflection and glitter (phase 3), weather, a sky that changes the wind.

## Done when

- Captures at the palettes and halfway points, toward the sun, away from it and across it, show no line at the horizon.
- The clouds move in a sequence and show no repeated tile or seam from the chase, the helm and looking up.
- The question of a fifth palette is answered in the log.
- `Tools/gates.sh all` passes; `docs/systems/sky.md` updated.
- The sky does not jump when the light changes place, in the sweeps across dusk and dawn.

## What the implementation found

- Clouds, streaks and stars fit one 1024 texture, one channel each; the clouds are read twice, the second time a step toward the sun, for their lit side.
- The disc sets and rises while the light stands still at its palette's height and fades, which reads as a sunset and keeps shadows short of the horizon.
- The largest change of the sky in one frame of an 8 s sweep across dusk or dawn is 2.7 of 255, where the old sky jumped by about 14.
- Turning the reflection cube off changes a ship by 1 to 2 of 255 on average, so the cube the build makes of the new sky is no risk.
- **Four palettes are enough for the sky** (Q2): dusk is mauve and dawn a pale rose, neither grey. The sea under them is still grey, which is the water's shader (phase 3's first step); the answer is looked at once more there.
