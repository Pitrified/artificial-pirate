---
status: done
---

# Phase 3 - The water under that sky

## Overview

The water reflects the sky that is there, lets light through its crests, and glitters toward the sun.
Context: [`00_start.md`](00_start.md), depends on [`02_sky.md`](02_sky.md). The reference's numbers are in `3d-ultra-realistic-water/SKILL.md` of MengTo/Skills at `e822e1e`; they were tuned with bloom and tone mapping, so they are starting points.

## Goals

1. The reflection from `SkyColour` in place of the flat `_WaterSky`.
2. Light through the wave crests when looking toward the sun.
3. A glitter path in place of the white blotches.
4. The first GPU numbers of the change.

## Plan

One change at a time, each compared with the frame before it from the same captures:

- **The unlit share**: the 0.45 of the water's light that does not depend on the sun comes from the ambient, not from the sun's colour, so dusk and dawn are not grey and an orange sun does not turn the sea olive. The palettes' water colours are tuned again after it.
- **Reflection**: `SkyColour` at the view reflected in the wave's normal, kept above the horizon (`abs(y)`), since wave backs otherwise reflect the ground; `_WaterSky` goes. The Fresnel's 0.6 cap is looked at again.
- **Crests**: the palette's shallow colour added where a wave is high, steep and toward the sun.
- **Glitter**: a narrow lobe on the detail normals over a broad faint one, in the light's colour; fading with distance as the waves do, so it does not shimmer far out; the moon's at night.
- **Shadows** on the water keep what they do now: less sunlight and glint, not less sky.
- **Cost**: the added work per water pixel is one `SkyColour` for the reflection and one for the fade, with no new texture read. If the phone shows it too dear, the fade's is dropped nearer than 400 m, where it does nothing.

## Out of scope

- Wake and foam, more or other waves (the C# `WaveField` stays the same sum), planar reflections.

## Done when

- The chase view at the golden hour beside the reference's `preview.jpg`, and all palettes on one sheet, sent to the user.
- A sequence shows no boiling or shimmer in the far water at any palette, measured with `measure.py motion` against the same sequence before the phase.
- Dusk and dawn looked at again for a fifth palette, now that the sea is not grey; the answer in the log.
- `Tools/gates.sh all` passes; `docs/systems/water.md` updated.
- The first phone numbers come with phase 4's `dev` APK: a build here would be replaced by it the same day.

## What the implementation found

- With the unlit share taken from the ambient, dusk and dawn are no longer grey: dusk a purple sea under a mauve sky, dawn a slate blue one under rose. **Four palettes are enough** (Q2).
- The reference's glitter leans on bloom (a spark at 40 times the light). Without it the path itself carries the look: 0.9 at a power of 90, sparks of 5 at 700.
- The golden hour was tuned again toward the reference: a deeper purple overhead and darker water near by.
- Far water, looking into the golden sun: the back-and-forth change per frame went from 1.15 to 1.59, and the contrast by the same share (28.6 to 40.3), so the ratio stays 0.040. Near water: 0.163 to 0.180, the finer sparks. No boiling seen.
- `SkyShare`, the most of the sky reflected, went from 0.6 to 0.75: with the sky's own colours it no longer washes the sea out.
