# implementation tracking

A sun that moves smoothly through four palettes, a sky with clouds, a horizon the sea fades into, and water that reflects that sky.
Techniques from MengTo/Skills' pirate ship scene, in this game's stylized look.
Analysis and decisions in [`00_start.md`](00_start.md).

## Key decisions

- Sky, horizon and water together, since they share one sky function; wake, islands, bloom and smoke are left for later folders (`00_start.md` Q1 a).
- Four palettes to start: morning, midday, golden hour, moonlit night. The clock takes a list, so a fifth is one more asset; whether it is needed is assessed at the end of phase 2, on the halfway captures (Q2).
- A day of about 12 minutes; a new game starts in the morning (Q3 a, Q4).
- A setting in development builds holds the time at a palette or halfway between two, taking effect at once (Q4).
- Stylized, with the reference's light (Q5 a).
- GPU time is compared before and after on the Pixel 6; the Pixel 10 Pro is for the look (Q6).

## Phases

| #  | Phase                          | Plan                                             | Status  |
| -- | ------------------------------ | ------------------------------------------------ | ------- |
| 1  | The clock and the palettes     | [`01_clock_and_palettes.md`](01_clock_and_palettes.md) | done |
| 2  | The sky and the horizon        | [`02_sky.md`](02_sky.md)                         | done |
| 3  | The water under that sky       | [`03_water.md`](03_water.md)                     | done |
| 4  | The night, the save, the phone | [`04_night_and_save.md`](04_night_and_save.md)   | in progress |

Status values: draft / planned / in progress / done / superseded / discarded.

## Log

Append-only. Newest at the bottom.

- 2026-12-22 : picked up on `feat/26_mengto_skills`; the library read from a clone at `e822e1e`, the game's light, sky, water and shadows read beside it; assessment and Q1 to Q7 in `00_start.md`.
- 2026-12-22 : Q1 to Q7 answered and folded in; four phases planned.
- 2026-12-22 : phase 1 - `SkyLook`, four `SO_SkyPalette` assets, `TimeOfDay` in the Game scene and the setting (nine buttons); the water's colours moved from `SO_WaterSettings` to the palettes; scene and assets written by a one-off editor method, since deleted. Saving the scene also wrote `_underwaterReach: 2` on the cannonballs, the field's default, missing from the file until now. Gates pass (EditMode 408, PlayMode 46). The settings screen had grown taller than a 20:9 phone, so its two camera groups now share a line. Captures at the eight times and sweeps across dusk and dawn: only Unity's sky jumps.
- 2026-12-22 : phase 1 done. `dev` APK of `f523b71` played on the Pixel 10 Pro: "They look pretty good" (the user, on the times of day). Three fights at a held golden hour: GPU p50 8.8 and p95 9.8 ms (8.3 and 10.3 on the run before the change), frame p95 16.8 ms, 0 problems. That build overwrote the "before" APK of `5385023`; it is rebuilt from that commit when phase 4 needs it.
- 2026-12-22 : phase 2 done - `Sky.hlsl`, `Sky.shader`, `T_Clouds`; the water and islands fade into `SkyColour`; the disc sets and rises. Captures at the eight times, toward the sun, across, away and up: no line at the horizon. Two fixes on the way: a flat patch inside thick clouds (the texture clipped) and compression blocks overhead (high-quality compression). Four palettes are enough for the sky; checked again after the water. Gates pass (408, 46).
- 2026-12-22 : phase 3 done - the water's light split into ambient and sun, `SkyColour` reflected, light through the crests, a glitter path; `_WaterSky` gone. Shimmer compared before and after, no worse for its contrast. The golden hour deepened. Four palettes are enough, so no fifth. Gates pass (408, 46). The `dev` APK for the Pixel 6 is left to phase 4's build, which has all of it.
- 2026-12-22 : phase 4 code - the time saved and continued (save version still 4), particles tinted by the day, the light turned in 0.25 degree steps, global colours converted to linear; spec and system pages updated. Waiting for the phone: a whole day played, and the Pixel 6 before and after.
