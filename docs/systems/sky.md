# 📄 `docs/systems/sky.md`

## Overview

The time of day: a clock goes round a few palettes and sets the light, the ambient, the sky and the water's colours to a blend of the two it is between.
One directional light is the sun, and the moon by night.
Few palettes and a blend, rather than a simulated atmosphere: each look is tuned by eye, and a frame costs the same however many there are.

---

## Parts

| Part | Where | What it does |
| ---- | ----- | ------------ |
| `SkyLook` | `Game.Gameplay.Sky` | One moment's light, ambient, sky, cloud and water colours; `Blend` mixes two, colours in linear light |
| `SO_SkyPalette` | `Assets/Settings/SO_SkyPalette_*.asset` | A look and its time in the day: Morning 0, Midday 0.25, GoldenHour 0.5, Night 0.75 |
| `TimeOfDay` | on the `TimeOfDay` object | The palettes in order and the day's length (720 s); applies the blend every frame, with no allocation; drifts the clouds with the world's wind; in the Editor it shows midday |
| `Sky.hlsl` | `Assets/Shaders/` | `SkyColour(direction)`: the sky without clouds, sun or stars, for whatever has to match it; `MixSky` fades a far surface into it |
| `Sky.shader`, `M_Sky` | `Assets/Shaders/`, `Assets/Art/` | The skybox: `SkyColour`, stars, the disc, streaks and clouds from one texture, `T_Clouds` (`textures.py clouds`: thickness, streaks, stars) |

---

## Rules

- **A new game starts at 0**, the morning; the time is saved (`Clock`, not a time a setting holds) and continued (`docs/systems/save-system.md`).
- **The day goes on only while `Playing`.** The game pauses by its state, not `Time.timeScale`, so `GameSceneWiring` sets `TimeOfDay.Running`.
- **Each palette holds, then changes**: the blend is eased, so the look stays near a palette round its time.
- **The light changes place only while dark.** Between a sun's palette and a moon's (`moon`) it fades to nothing, moves, and fades in.
- **What is drawn sets and rises**: the disc and the glow (`bodyHeightDeg`, `_SkyBody`) go under the horizon where the light only fades, so no shadow is cast from the horizon.
- **The light turns in steps** of 0.25 degrees (`_lightStepDeg`): shadow edges crawl over the shadow map's texels while it turns, and stand still between steps. The disc moves smoothly.
- **Globals are set in linear** (`.linear`): `Shader.SetGlobalColor` does not convert a colour as a material's or a property block's `SetColor` does, and without it everything is paler than its palette.
- **What is drawn unlit takes `UnlitTint`**, the light against midday's: the particles (`docs/systems/combat.md`).
- **One sky function.** The sky, the water and the islands read the same `SkyColour`, so there is no line where they meet. What uses URP's own shaders (ships, houses, forts) and the flags fade into one colour all round, the palette's horizon.
- **No palette's light under about 15 degrees**: a shadow is 3.7 times the mast's height there, and the shadow map coarser with it.
- **The ambient is three colours, not the skybox's**, which is worked out ahead and does not follow the clock. The ships (URP Lit), `Island.shader` and `Flag.shader` all read it.
- **`T_Clouds` is in high-quality compression**: the clouds are magnified overhead, and the ordinary one shows its blocks.
- **The reflections on shiny things** come from a cube of the sky made once, by day, so a palette dims them (`reflections`).
- **Pinning**: `Pin(time)` holds a time and `Release()` goes back to the clock, which stood still meanwhile. The sequence capture pins midday unless `CAPTURE_TIME_OF_DAY` says otherwise (`docs/headless-unity.md` §3).
- **The setting** (`GameSettings.Time`, development builds only) holds a palette or a point halfway between two. `HeldTime` lists them in the palettes' order, so a new palette needs its two entries there and its buttons in `UI/Settings.uxml`.

---

## Checking it

- `TimeOfDayTests` (EditMode), `SettingsScreenTests` (PlayMode: runs, stops paused, held at once).
- Look at each palette and each halfway point, and sweep across dusk and dawn (`CAPTURE_TIME_OF_DAY="GoldenHour>Night"`).
