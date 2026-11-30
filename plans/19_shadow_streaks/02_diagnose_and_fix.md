---
status: done
---

# Phase 2 - Shadows around the stern

## Overview

The streaks are the ship's real shadows, drawn only while the camera passes within the 50 m shadow distance (`00_start.md`, "The capture").
Per Q1, shadows reach a fixed distance around the ship's stern instead, the same in every view, starting at 200 m, and the phone measures what it costs.
Context: [`00_start.md`](00_start.md), depends on [`01_shadow_log.md`](01_shadow_log.md).

## Goals

1. Everything within 200 m of the player's ship's stern casts in every view; a change of view no longer makes shadows appear or vanish.
2. The village's houses cast once in reach.
3. The cost on the phone, against the rerun's GPU time (p50 12.3 ms, p95 13.8 ms).

## Plan

- `SO_CameraTuning` gains the shadow reach, 200 m, around the stern.
- `ShadowReach` in `Game.Core`, added by `GameSceneWiring` once the camera follows the ship, in every build: after the camera has moved each frame, it sets the URP asset's shadow distance to the camera's distance from the stern (the ship's root less its half length along its heading) plus the reach, and puts the asset's own value back when it goes, so the Editor never saves the changed asset.
- `ShadowSampleLog` logs the distance in effect in each sample.
- Docs: `docs/systems/camera-controller.md` (the reach), `docs/systems/logging.md` (the distance in the samples).
- Captures, Mobile quality, seed 7, the giant at the settled island: the helm to chase ease (no streak appearing or vanishing), the settled chase and bird's eye (the ship's shadow), and a pose with the village in reach (the houses' shadows).
- Gates; the `dev` APK for the user's phone run.

## Out of scope

- The desktop's cascades and soft shadows; the shadow map's size, unless the phone shows the 200 m too coarse.

## Done when

- The captures show the ship's shadow steady through a change of view and in each settled view, and the houses casting.
- The gates pass; the user's phone run reports the GPU time with the 200 m, and the value is kept or changed on it.

## What the implementation found

- `OnDestroy` does not run in edit mode, so the restore is `Release()`, which `OnDestroy` calls and the test calls directly.
- The gates' PlayMode runs render no frame (no graphics), so the distance there stays the asset's 50 m; the captures, which render, show it set: 214 m at the helm (the camera 14 m from the stern), 327 m in the chase as the change to the bird's eye begins, 321 m in the bird's eye.
- Captures at seed 7, the giant at (-380, 60) heading 215, Mobile quality (`scratchpad` sheets sent to the user):
  - helm to chase: the sail shadows show from the first frames of the ease and stay, shorter in view as the camera rises; no appearing or vanishing;
  - chase to bird's eye: the ship's shadow in every frame, before, through and after the change;
  - the village from the bird's eye: each house and the fort casts, small and soft: one 1024 map over about 320 m is about 0.6 m a texel.
- `MapIconsTests.Maps_ShowTheOtherShips` failed once in the gates, on a world where a village's fort point fell outside the full map's area: the map marks a fort only when its point is on the area, the test counted one for each explored village. A defect of the forts' test, not of this change; the test now applies the map's own area check.
- The user's phone run with the 200 m: no streaks, the shadows look good; GPU p50 12.3 ms, p95 13.8 ms, as at 50 m (the last 60 s by the fort: p50 12.8 ms, p95 13.8 ms). The 200 m is kept.
