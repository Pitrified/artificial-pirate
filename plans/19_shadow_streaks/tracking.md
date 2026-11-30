# implementation tracking

Shadows of ships and houses seen stretched long and flat on the phone, now and then; log what the shadows depend on, rerun on the phone, then fix the cause.
Analysis and decisions in [`00_start.md`](00_start.md).

## Key decisions

- Logs before any fix; the branch is cut from `feat/18_island_forts`.
- Shadows reach a fixed 200 m around the ship's stern in every view (`00_start.md` Q1); kept after the phone run, which showed no streaks and no measurable GPU cost.

## Phases

| #  | Phase                    | Plan                                           | Status      |
| -- | ------------------------ | ---------------------------------------------- | ----------- |
| 1  | Shadow samples in the log | [`01_shadow_log.md`](01_shadow_log.md)        | done        |
| 2  | Shadows around the stern | [`02_diagnose_and_fix.md`](02_diagnose_and_fix.md) | done        |

Status values: draft / planned / in progress / done / superseded / discarded.

## Log

Append-only. Newest at the bottom.

- 2026-11-29 : bootstrapped from the user's report and answers (chase or bird's eye, the settled island, changing with the camera); read the light, the URP assets, the camera and the island renderers: one fixed sun at about 50 degrees, one 1024 cascade over 50 m on the phone; hypotheses H1 (a large caster flattened at the shadow box's edge) and H2 (the map stretched along a slanted view).
- 2026-11-29 : phase 1 - ShadowSampleLog in development builds (d208814); first try read the sun with Light.GetLights, deprecated, its warning failed the compile gate, so GameSceneWiring got a `_sun` field set by a throwaway editor method; gates green, the PlayMode log holds the settings line (Mobile, 1 cascade, 1024, 50 m) and samples (sun 50, -30); dev APK built (103 MB, 22 MB more than the forts' APK, cause not looked into); waiting for the user's rerun.
- 2026-11-30 : the user's rerun: the streaks show briefly on leaving the helm for the chase; the sun steady at 50, -30, the Mobile settings as read; the helm on the giant is 12 m up and level, the chase 45 m up at 5.7 degrees, the ease between them 0.5 s; the settled island's 347 m mesh within 50 m at the helm; folded into 00_start.md, next a capture of the ease.
- 2026-11-30 : capture of the helm to chase ease (SequenceCaptureTests gains CAPTURE_SWITCH and CAPTURE_QUALITY): the streaks reproduce in frames 33 to 38, and are the giant's own sail and rigging shadows, about 50 m long at a 50 degree sun, drawn only while the easing camera passes within the 50 m shadow distance; the settled chase and bird's eye draw no shadows at all. H1 to H3 out; Q1 raised on how shadows should behave.
- 2026-11-30 : Q1 folded in (shadows 200 m around the stern, measured on the phone); phase 1 done, its report in; phase 2 written and started.
- 2026-11-30 : phase 2 - ShadowReach sets the shadow distance to the camera's distance from the stern plus 200 m before each frame; gates green after two fixes (the restore moved to Release() for edit mode; MapIconsTests counted forts off the map's area, a flaky defect from the forts' test, fixed); captures show the shadows steady through helm to chase and chase to bird's eye, and the village's houses casting; dev APK next for the phone's GPU time.
- 2026-11-30 : the user's phone run with the 200 m (Pixel 7 Pro, dev APK at bfed9ee, reporting fc929ad+dirty): no long streaks on any change of view, the shadows that show look good; GPU p50 12.3 ms, p95 13.8 ms over the session, the same as at 50 m; the last 60 s, sailing by the fort, p50 12.8 ms, p95 13.8 ms, max 20.6 ms; frame time p95 16.8 ms; `shadows to` about 327 m in the chase, 322 m in the bird's eye, 214 m at the helm. 200 m kept; phase 2 and the folder done. Seen in passing, not this folder's: a 38-minute background pause counted as one frame in the diagnostics stats (cpu ms max 1083257, fps max 100014).
