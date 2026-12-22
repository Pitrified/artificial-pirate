---
status: in progress
priority: 1
description: |
  What this game's graphics can take from MengTo/Skills, a public library of agent skills whose
  water skill comes from a pirate ship scene: a sun that moves smoothly through four palettes, a sky
  with clouds, a horizon the sea fades into, and water that reflects that sky.
comment: |
  Noted 2026-12-09 as the next folder to check, during the planning of 23_learned_brig_in_game.
  Assessed 2026-12-22; no game code changed.
---

# MengTo's skills and game

## The note

From the user, 2026-12-09:

> https://github.com/MengTo/Skills
> They created a set of skills which look great for a designer. The game they produced is very, very good and we can take inspiration from it.
> We want to analyze their performances to date, which platform they ran it on, and which technology.

From the user, 2026-12-22, on picking it up: "read 26 to check what we could improve graphics wise, assessment only".
Then, on the assessment and its choice between a fixed golden hour and a time of day that changes:

> the time can change for sure, so not fixed at golden hour. But for now we assess a smooth sun with dynamic colors, but like 4 palettes/positions are already enough. Assess that as well.

## The library

Read from a clone at `e822e1e` (2026-12-21).

- 310 skills, MIT licence, 12.9k stars and 1.4k forks on 2026-12-22 (9.8k and 1.1k on 2026-12-09).
- **Technology and platform**: Three.js in the browser for nearly everything 3D, written with AI agents; some assets from generators (Tripo3D for characters, Muse Video 2 as a study for motion).
  No engine, no store build found.
- **The games** its README names: *Rain Hollow* (a dungeon game after Diablo), *Alderford* (an isometric action RPG), *Halcyon* (2D pixel art), *Tideworks: Last Tram* (driving), *Brackenmere* (first person), *Bellwater* (fishing and farming).
- **Their performance to date**: no player, download or revenue numbers found, from the repo and one web search. The stars are the library's, not a game's.
- **The one closest to this game is not one of those games**: `agent-skills/3d/3d-ultra-realistic-water` is taken from *Pirate Ship Sunset*, a scene of a three-master on the open sea. Its `demo/preview.jpg` is the reference below.

The skills are for Three.js, so what this game can take is techniques and numbers, not code.

## The game beside it

Frames of the game from the chase camera, brig at full throttle, `SequenceCaptureTests` with `CAPTURE_SHIP=Brig CAPTURE_THROTTLE=1 CAPTURE_STEERING=-0.15 CAPTURE_CAMERA=Chase CAPTURE_QUALITY=Mobile CAPTURE_RANDOM_SEED=7 CAPTURE_SIZE=1600x720`.

The ships and the rigging stand up well beside the reference.
What sets it apart is the light, the sky and the water's colour:

| # | What | The game now | What could change | GPU cost, estimated |
| - | ---- | ------------ | ----------------- | ------------------- |
| 1 | Sky and light | Unity's procedural sky, no clouds; a white sun fixed at (50, -30), intensity 1; the sails grey in shade | a warm or cool sun, a sky with painted clouds, ambient that matches | low |
| 2 | Horizon | a hard line between sea and sky; one flat fog colour, 400 to 900 m | the sea fades into the sky's own colour in that direction | very low |
| 3 | Water colour | the sky's reflection is one flat colour (`_WaterSky`); the glint is white blotches (`pow(n.h, 220) * 1.6`) | reflect the real sky's colours, light through the crests, a finer glitter | low to medium |
| 4 | Wake and foam | a white blob at the stern; the ripple square ends about 24 m out | lacy foam, the V's arms, a longer trail | low to medium |
| 5 | Islands | two colours by height, nothing growing | wet sand, rock on slopes, patches of colour; palms | low; palms medium |
| 6 | Grading and bloom | no post-processing | grading, then bloom for lanterns, flashes and glitter | medium, to measure alone |
| 7 | Cannon smoke | unlit puffs | tinted by the sun, lit at the flash | low; overdraw is the risk |

Not worth taking: planar reflections (the ships drawn twice, already refused in `docs/systems/water.md`), their sea of 168k triangles (the game's has 35k), ray-marched fire.
Already in the game: waves shaded per pixel and faded out as they near the pixel size, the reference's main technique.

## A smooth sun through four palettes

The question: a sun that moves smoothly, the colours changing with it, from only four authored palettes.
**It works, and it costs about the same per frame as one fixed palette**: the frame draws one blended palette, whatever the number it was blended from.
The cost is in authoring and checking: four looks to tune, and the blends between them.

### How it would work

- **A palette** is an asset (`SO_SkyPalette`) holding the look at one time: the sun's angles, colour and intensity; the sky's zenith, middle and horizon colours and the glow round the sun; the ambient's three colours; the clouds' lit and shaded colours; the water's deep and shallow colours; the fog's colour.
- **A clock** (`TimeOfDay`) goes 0 to 1 round the day. It finds the two palettes it is between, blends them, eased so that each holds for a while and changes in between, and sets the sun, the ambient, the fog and the shader globals once a frame, with no allocation.
  It runs only while `Playing`, and a capture or a test can pin it, as `WaterSurface.PinClock` does.
- **One sky function** in a shared shader include, `SkyColour(direction)`, read by the sky, by the water for its reflection and by the water's and islands' fog.
  This is what makes the horizon close and the water match at every hour without tuning them apart, so 1, 2 and 3 of the table are one piece of work.

### The four

Proposed (Q2): **morning** (pale gold, the sun low), **midday** (near today's look), **golden hour** (the reference's), **moonlit night** (blue and bright enough to fight in, the lanterns lit).

The day has to close: after the last palette comes the first again.
With a night this is natural: the one directional light fades to nothing at dusk, jumps to the moon's place while it is dark, and fades up again; the same in reverse at dawn.
Without a night the sun would have to jump back or go backwards in view.

### What it touches, and the traps

- **Ambient.** The scene's ambient comes from the skybox (`m_AmbientMode: 0`), which is worked out ahead, not each frame. It has to become a gradient of three colours set at runtime; the ships, the islands and the flags all read it through `SampleSH`.
  To check first: that the three colours reach the shaders in a build when set every frame.
- **Reflections on the ships** come from a cube of the skybox made ahead of time. It would keep showing a midday sky at night. The ships are mostly rough, so dimming it with the palette may be enough; to look at.
- **Long shadows.** A shadow is `height / tan(sun's height)`: 0.8 times the mast at today's 50 degrees, 3.7 times at 15, 5.7 times at 10.
  `ShadowReach` draws 200 m round the stern with one 1024 map, so a low sun gives longer and coarser shadows. Proposed: no palette's sun below about 15 degrees while it casts.
- **Shadows that crawl.** With a sun that never stops, shadow edges can shimmer as they move over the map's texels. If it shows, the shadows' direction moves in small steps; judged from a sequence, not a still.
- **Particles are unlit** (`M_Particles`), so smoke and splashes would glow white at night. They need the palette's tint; row 7 starts here.
- **Muddy blends.** Two good palettes can mix into a grey one, orange into blue above all. Each blend is looked at halfway as well as at its ends.
- **Ships far off** use URP's own Lit shader and its single fog colour, while the sea and islands would fade into the sky's colour by direction. Between 400 and 900 m a ship may stand out slightly against the horizon. Accepted unless it shows; the fix would be a shader of our own for the ships.
- **The reference's preview hides one thing**: its look is tuned for one sunset, and leans on bloom and tone mapping, which this game does not have. The palettes are to be tuned without them first.
- **Not touched**: the maps, the guns, the learned brig (it sees no light), the HUD.
- **The save** gains the time of day, one number. An old save without it reads 0, the first palette, so it needs no new version.
- **The spec**: "stylized water" and the light change what the game looks like; `docs/functional-specs.md` gains the time of day, `docs/systems/water.md` the reflection, and the sky a page of its own.

### The budget

- The last run on a Pixel 7 class phone read in the plans is of 2026-11-30, on a Pixel 7 Pro (`19_shadow_streaks`): GPU p50 12.3 ms and p95 13.8 ms on the giant, of 16.7. About 3 ms of room, with work added since.
- The Pixel 10 Pro on 2026-12-22, in a fight: GPU p50 8.3 ms, p95 10.3 ms.
- The four palettes add next to nothing. What costs is the clouds in the sky and the sky's function in each water pixel, and the water fills much of the screen.
  Two runs on the same phone, before and after, settle it: the Pixel 6 (Q6). Its numbers are not comparable with the Pixel 7 Pro's above.
- The setting that holds the time (Q4) also serves the runs after the change: each at one hour, not a mix. The run before has only today's light.

## The proposal

Rows 1 to 3 here, with the four palettes (Q1). They change every frame of the game, and depend on each other.

| # | Phase | Ends with |
| - | ----- | --------- |
| 1 | The clock and the palettes: sun, ambient, fog and the water's present colours driven by four palettes; the setting that holds the time; the checks of ambient and reflections | captures at the four times and halfway between |
| 2 | The sky: our own shader, `SkyColour`, clouds, the sun and moon; the sea and islands fading into it | no line at the horizon at any of the eight times |
| 3 | The water: the sky's reflection, light through the crests, the glitter | side by side with the reference; a `dev` APK and the first phone numbers |
| 4 | The night and the rest: particles tinted, lanterns, shadows at a low sun, the time in the save, the docs and spec | the gates, and the user's run on the phone |

The working method is worth taking too, from their `aaa-realism-persistence`: the same moment replayed, the most visible flaw named, one cause and one change at a time, both frames compared, kept only if better.
`SequenceCaptureTests` already replays the same moment; it would gain a variable to pin the time of day.

Rows 4 to 7 become folders of their own, if wanted, after this one: each stands alone.

## Open questions

- Q1: What does this folder build?
  - a. Rows 1 to 3 with the four palettes; rows 4 to 7 left for later folders.
  - b. The four palettes on today's sky and water only, to see the look first.
  - c. All seven rows.
  - Recommended: a, because the sky, the horizon and the water share one function, and new colours on today's flat water would undersell the change.
  - ANS: a, 2026-12-22 (the user tweaked Q2, Q4 and Q6 and left the others as recommended).
- Q2: Which four palettes?
  - a. Morning, midday, golden hour, moonlit night.
  - b. Morning, midday, golden hour, dusk, with no night; the sun jumps back to morning under a dimmed sky.
  - c. Others.
  - Recommended: a, because the day closes on itself without a jump in view, and the lanterns get a use. The night stays bright enough to fight in.
  - ANS: a, the user, 2026-12-22: "we start with four and assess if more are needed if the blends are hard to tune".
    So the clock takes a list of palettes, each with its time, and a fifth is one more asset; assessed at the end of phase 2, on the halfway captures.
- Q3: How long is a whole day?
  - a. About 12 minutes, 3 a palette.
  - b. About 24 minutes.
  - c. About 4 minutes.
  - Recommended: a. The first phone fight lasted about 80 s of play, so a day much longer would never be seen to change; one much shorter makes the shadows visibly slide. One number, tuned on the phone.
  - ANS: a, 2026-12-22, as recommended.
- Q4: When does a new game start?
  - a. Always in the morning.
  - b. At a random time.
  - c. At the golden hour.
  - Recommended: a, because every game then opens in good light and sails towards the golden hour, and tests and captures start the same. Continue takes the time from the save.
  - ANS: a, the user, 2026-12-22: "ok new game at morning, but we also add a setting to change the time directly to debug it".
    Read as a choice in development builds only, as the ship sailed is, taking effect at once: running, or held at one of the palettes or halfway between two.
- Q5: How should it look: stylized as now, or towards the reference's realism?
  - a. Stylized: painted colours and clouds, with the reference's light.
  - b. As close to the reference as the phone allows.
  - Recommended: a, because the ships and islands are flat-coloured and stylized water is a locked decision of the spec; realistic water would sit oddly beside them.
  - ANS: a, 2026-12-22, as recommended.
- Q6: Can the Pixel 7 Pro be used for the before and after runs?
  - Recommended: yes, one run of today's `main` before phase 2 and one after phase 3; the Pixel 10 Pro has too much room to show a problem.
  - ANS: the user, 2026-12-22: "pixel 7 pro is not at hand right now. We have the 10 pro and a pixel 6. Not a blocker".
    The before and after runs are on the Pixel 6, a year older than the reference phone, so what fits there should fit on it; the Pixel 10 Pro is for the look. No phase waits for a phone run except the last.
- Q7: Which game did you mean by "the game they produced"?
  - It only matters if there is something in it to take beyond the pirate scene, or if its numbers are still wanted.
  - ANS: the user, 2026-12-22: no game in particular, just the general patterns from any that looked interesting for us.
    So no further search for one game or its numbers; the patterns are the table and the working method above.
