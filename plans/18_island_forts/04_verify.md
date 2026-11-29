---
status: done
---

# Phase 4 - Verify

## Overview

The docs and the phone.
Context: [`00_start.md`](00_start.md).

## Goals

1. `docs/functional-specs.md`: forts that fire back into "In the game" and the game's paragraph; "forts in pairs across a channel" and "a fort that stays down (kept in the save)" into Next.
2. `docs/systems/combat.md`, `docs/systems/world.md`, `docs/building_assets.md` as they are.
3. A dev APK; on the phone a fight with the fixed fort, 60 fps with the village, its fort and a brig in view; the user's read of the fort's strength, range and fire.

## Done when

- Docs in the branch; `Tools/spec_check.py` and the gates green.
- The diagnostics report from the phone and the user's read.

## What the implementation found

- Phone (Pixel 7 Pro, dev c3529ab, 182 s, the player on the giant): 59.7 fps at p05, p50 and p95, frame 16.8 ms at p95, CPU 18.8 ms and GPU 13.8 ms at p95; 9 frames over 33 ms (0.08 %), the worst 433 ms in the whole session and 83 ms in the last 60 s; memory 157 MB; no problems logged.
- The fort `Fort (1, 1)` hit the giant 8 times for 0.015 each (0.88 left) over about 20 s; the giant's broadsides silenced it in two passes, from 0.95 to 0.30 in 1.5 s and the rest in 0.6 s. The user's read: good as it is.
- The last ball before silencing logged a hit of 0.000: forty hits of 0.025 leave a float residue above zero, so one more ball is taken to reach none. Cosmetic, left as is.

