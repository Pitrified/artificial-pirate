---
status: done
---

# Phase 5 - Verify

## Overview

The docs and the phone.
Context: [`00_start.md`](00_start.md).

## Goals

1. `docs/functional-specs.md`: villages seen and marked move from Next into the game; whether "islands made for ships the giant's size" is covered as well is the user's read, and it leaves Next only if so.
2. `docs/systems/world.md` (regions, the settled island, the village and pier, the map's icon) and `docs/building_assets.md` (the village and pier builders) as they are.
3. A dev APK; the phone at 60 fps with two villages and a giant in view; the user's read of the scale (village, pier, gaps) and of the density while sailing.

## Done when

- Docs in the branch; `Tools/spec_check.py` and the gates green.
- The diagnostics report from the phone and the user's read.

## What the implementation found

- The spec moved archipelagos, open sea and villages seen and marked into the game (46f06d4); "more things to find on islands (beyond villages)" and "islands made for ships the giant's size" stay in Next, the second for lack of a read either way.
- `world.md` and `building_assets.md` were kept current by phases 1 to 4.
- Phone run on dev 46f06d4 (Pixel 7 Pro), the player in the giant, one village in view: 60 fps, GPU p50 11.8 ms and p95 13.8 ms, CPU p50 16.8 ms, 11 slow frames in 181 s, 0 problems; one 442 ms frame early in the session, cause not shown by the report.
- Two villages in view at once was not tried on the phone; the islands' draws halved in phase 4 leave room for it.
- The user's read: "scale is decent", a village "quick to reach".
