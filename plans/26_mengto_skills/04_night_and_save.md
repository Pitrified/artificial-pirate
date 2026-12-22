---
status: in progress
---

# Phase 4 - The night, the save, the phone

## Overview

What the moving light exposes elsewhere, the time kept in the save, and the run on the phone.
Context: [`00_start.md`](00_start.md), depends on [`03_water.md`](03_water.md).

## Goals

1. A night that can be fought in.
2. Shadows that behave at a low sun.
3. The time of day saved and continued.
4. The cost known, the docs and the spec current.

## Plan

- **Particles** (`M_Particles`, unlit): smoke, dust, splashes and splinters tinted by the palette's light; the flash is not. Through one global the material reads if its shader allows it, else through the colours `CombatEffects` already emits.
- **The night**: an enemy ship, its bar, an island's shore and a ball's splash told apart at 150 m on a phone's screen; the lanterns' glow (`M_LanternGlass` is already emissive) checked on every ship type.
- **Shadows**: at the lowest sun (no lower than about 15 degrees), the giant and the sloop, chase and helm views, still and over a sequence. If the edges crawl, the light's direction for shadows moves in small steps.
- **The save**: `GameSaveData` gains the time, 0 to 1. A save without it reads 0, the morning, so the version stays 4. A time held by the setting is not saved.
- **The spec**: `docs/functional-specs.md` gains the time of day in "The game", "In the game" and the Settings screen's row; `docs/systems/save-system.md`, `combat.md` (the particles) and `performance-budget.md` (the runs).
- **The phone**: before and after on the Pixel 6, the chase view, a fight with the giant; after, once with the time held at midday and once at the golden hour.
  The game code of the `dev` APK at `5385023` is that of `main` today, so it is the "before"; it has no such setting and shows today's light.

## Out of scope

- Real lights from the lanterns or flashes, bloom, smoke lit from inside.

## Done when

- `Tools/gates.sh all` passes; tests cover the time saved, continued and missing from an old save.
- The spec and the system pages updated.
- The `dev` APK built from the commit, and played by the user through a whole day; GPU p50 and p95 before and after in the log. The phase stays `in progress` until then.

## What the implementation found

- **`Shader.SetGlobalColor` does not convert to linear**, though a property block's `SetColor` does. The sky and water had been drawn paler than their palettes, and far ships faded into a darker horizon than the sky's. The colours are now converted, and the palettes rewritten to the values that had been on screen, so the look tuned in phases 2 and 3 stayed.
- The moonlit foam was the sign of it: near white in the dark. It is darker now.
- **Shadows do crawl** a little on the giant's deck from the helm while the sun turns: 12.43 of back-and-forth change per frame against 11.04 with the sun held, the same on every run. Turning the light in steps of 0.25 degrees brings it to 11.44; steps of 0.5 and 1 gain little more and hop farther. The other three views measured no worse than held.
- The particles are tinted through a property block on their renderers, so those in the air change too, and the flash keeps its own light.
- At night the ships, bars, islands and smoke read apart in captures of two fights; the phone's screen decides.
