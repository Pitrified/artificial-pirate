---
status: in progress
---

# Phase 1 - Shadow samples in the log

## Overview

Log what the main light's shadows depend on, so the phone's diagnostics report from a rerun, with a screenshot's time, can tell H1 from H2 (or show H3).
Context: [`00_start.md`](00_start.md).

## Goals

1. A `Shadows:` line in the log once with the shadow settings in effect, and every 3 s and on each change of view with the time of day, the camera's pose, the sun's angles and the colliders near the camera.
2. A development APK for the user's rerun.

## Plan

- `ShadowSampleLog` in `Game.Core`, added by `GameSceneWiring` once the camera follows the ship, in the Editor and development builds only; `Game.Core` references URP's runtime assembly to read the asset's shadow settings.
- `docs/systems/logging.md`: "Shadow samples".
- Gates; check the `Shadows:` lines in the PlayMode log; build the `dev` APK.

## Out of scope

- Any change to the shadow settings, the light or the island meshes: phase 2, once the logs are read.

## Done when

- The gates pass, and the PlayMode log holds the settings line and samples with sensible values.
- The `dev` APK is built and handed over; the user's rerun report (and a screenshot, if the streaks come back) is in.
