---
status: in progress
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
