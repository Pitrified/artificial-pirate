# implementation tracking

Shadows of ships and houses seen stretched long and flat on the phone, now and then; log what the shadows depend on, rerun on the phone, then fix the cause.
Analysis and decisions in [`00_start.md`](00_start.md).

## Key decisions

- Logs before any fix; the branch is cut from `feat/18_island_forts`.

## Phases

| #  | Phase                    | Plan                                           | Status      |
| -- | ------------------------ | ---------------------------------------------- | ----------- |
| 1  | Shadow samples in the log | [`01_shadow_log.md`](01_shadow_log.md)        | in progress |
| 2  | Diagnose and fix         | [`02_diagnose_and_fix.md`](02_diagnose_and_fix.md) | draft   |

Status values: draft / planned / in progress / done / superseded / discarded.

## Log

Append-only. Newest at the bottom.

- 2026-11-29 : bootstrapped from the user's report and answers (chase or bird's eye, the settled island, changing with the camera); read the light, the URP assets, the camera and the island renderers: one fixed sun at about 50 degrees, one 1024 cascade over 50 m on the phone; hypotheses H1 (a large caster flattened at the shadow box's edge) and H2 (the map stretched along a slanted view).
- 2026-11-29 : phase 1 - ShadowSampleLog in development builds (d208814); first try read the sun with Light.GetLights, deprecated, its warning failed the compile gate, so GameSceneWiring got a `_sun` field set by a throwaway editor method; gates green, the PlayMode log holds the settings line (Mobile, 1 cascade, 1024, 50 m) and samples (sun 50, -30); dev APK built (103 MB, 22 MB more than the forts' APK, cause not looked into); waiting for the user's rerun.
