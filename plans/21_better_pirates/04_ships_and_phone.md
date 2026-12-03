---
status: done
---

# Phase 4 - Ships, captures and phone run

## Overview

The new crew on every ship in the game, checked against the phone's frame time and written into the docs.
Context: [`00_start.md`](00_start.md); depends on [`03_poses.md`](03_poses.md).

## Goals

1. All four types' FBX rebuilt, the triangle counts per type before and after recorded in the log (the giant carries the most figures, deck and yards).
2. `docs/building_assets.md`: the ship's crew is built, the exception to "take people", and why; the crew entry format and the poses where the ship family is described.
3. A dev APK, built after the commit, and the user's phone run: the diagnostics report's play statistics against the last run's (frame p95, GPU p50 and p95), in the helm view on the giant.

## Plan

- Rebuild, count, gates, commit, APK.
- The user plays on the phone in the helm view near the giant and pastes the report.

## Out of scope

- A level of detail for far figures: only if the phone run asks for it, then as a new step.

## Done when

- The counts are in the log, the doc page updated.
- `Tools/gates.sh all` green, the APK built from the commit.
- The phone report read, with no frame cost the user wants fixed.

## What the implementation found

The phone run was on a Pixel 10 Pro, the earlier one on a Pixel 7 Pro, so the crew's cost is not measured: GPU times on two phones do not compare.
On the Pixel 10 Pro the giant runs a steady 60 fps (frame p95 16.8 ms, GPU p50 3.3 ms, p95 8.8 ms, 2 frames over 33 ms of 3352), against 12.3 / 13.8 ms GPU on the Pixel 7 Pro on 11-30 with the old crew.
The user closed the phase on that, the Pixel 7 not being at hand; `docs/performance-budget.md` now says a run is compared only with one on the same phone.
