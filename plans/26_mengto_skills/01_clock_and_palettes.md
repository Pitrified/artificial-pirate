---
status: in progress
---

# Phase 1 - The clock and the palettes

## Overview

The time of day drives the light with the sky and water shaders as they are, so the palettes and their blends can be judged before any shader work.
Context: [`00_start.md`](00_start.md), "A smooth sun through four palettes".

## Goals

1. Four palettes as assets, blended smoothly round a 12 minute day, driving the sun, the ambient, the fog and the water's colours.
2. A setting in development builds that holds the time, and a way for captures and tests to pin it.
3. The two unknowns answered: the ambient set at runtime, and the reflections on the ships.

## Plan

- **The unknowns first**, with a throwaway: the ambient switched to three colours and changed each frame, seen by the ships (URP Lit) and by `Island.shader` and `Flag.shader` (`SampleSH`) in Play mode, then in a `dev` APK, since the build is where it could differ; and what the ships show of the skybox's reflection cube under a night sky, with `RenderSettings.reflectionIntensity` as the first remedy.
- **`SO_SkyPalette`** (`Game.Gameplay`, assets in `Assets/Settings/`): its time in the day; the light's angles, colour and intensity; the ambient's three colours; the fog's colour; the water's shallow, deep, sky and foam colours. Phase 2 adds the sky's.
  The water's four colours leave `SO_WaterSettings`, so each has one home.
- **`TimeOfDay`** (`Game.Gameplay`): a list of palettes in order of time and the day's length, both serialized; blends the two it is between, in linear colour, eased so each holds and changes in between; sets the scene's light, ambient, fog and `WaterSurface`'s colours once a frame, with no allocation.
  It advances only while the game is `Playing`: the game pauses by its state, not by `Time.timeScale`, so `GameSceneWiring` tells it.
  The light goes from the sun's place to the moon's, and back, only while its intensity is 0.
- **Pinning**: `Pin(time)` and `Release()`, as `WaterSurface.PinClock`; `SequenceCaptureTests` gains `CAPTURE_TIME_OF_DAY`. Tests and captures that do not ask for a time run at midday, whose palette starts as today's light, so earlier captures stay comparable.
- **The setting**: in `GameSettings` beside the ship's, offered on `Debug.isDebugBuild` as `ShipChoiceOffered` is: running, or held at one of the palettes or halfway to the next. It takes effect at once through `Changed`, also mid-game from the pause screen. A release build ignores it.
- **The scene**: `TimeOfDay` added by a one-off editor method, deleted before the commit; the light is the `_sun` that `GameSceneWiring` already holds.
- **Tests** (EditMode): a palette's own time gives that palette; halfway gives the blend; the day wraps from the last to the first; the light never changes place while lit; paused, the clock stands still; the setting holds and releases it (a PlayMode test, from the pause screen). That a release build ignores it is one line in `GameSceneWiring`, read rather than tested: the Editor always counts as a development build.

## Out of scope

- The sky's own shader and clouds, the water's shader, the save.

## Done when

- Captures of the chase view at the four times and the four halfway points, on one sheet, sent to the user.
- The ambient confirmed in a `dev` APK, not only in the Editor.
- A sequence across dawn and one across dusk shows no jump of light or shadow.
- `Tools/gates.sh all` passes; `docs/systems/sky.md` (started here), `docs/systems/water.md` and `docs/systems/game-manager.md` (the setting) say it.

## What the implementation found

- Three ambient colours reach every shader in Play mode. Midday's were read from the skybox's own ambient probe, and the frame's mean colour is within 0.2 of 255 of the one before the change.
- Unity's procedural sky takes only the light's direction, so it stays a day's blue at night, and it jumps (about 14 of 255) in the one frame the light changes place. The water and ships do not jump. Phase 2 replaces that sky.
- `Water.shader` multiplies the whole of the water's colour by the light, its unlit 0.45 too. An orange light turns it olive, and at dusk and dawn, with no light, it goes grey. Bluer water in the palettes helps the first a little; the fix is phase 3's.
- Smoke glows at night, as expected (phase 4).
