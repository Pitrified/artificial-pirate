---
status: in progress
---

# Phase 6 - The lost volley

## Overview

In phase 5's port-circle capture the game's brig fired a port volley at about 24 s, during a hard swing (yaw 35 to 69 degrees in 2 s), and struck 1 of 9; from the same start no simulator stream lands fewer than 8.
After it the game lost a fight the simulator wins in 100 of 100 streams.
This phase finds out, for that one volley, whether that is chance or a gap between game and simulator, before anything more is trained on the simulator.
Context: [`00_start.md`](00_start.md) Q17 (answer c), [`05_varied_opponents.md`](05_varied_opponents.md) "What the second run found".
The wider study (many starts, firing while turning in general) belongs to `23_learned_brig_in_game`.

## Goals

1. Every ball of that volley in the game: muzzle, launch velocity, the brig's and the sloop's state at launch, and where the ball ended (hull hit, water, its nearest pass to the sloop's hull).
2. The same volley in the simulator, in two ways: the game's own balls (its muzzles and velocities) flown by the simulator's ball and hit code against the sloop's logged path; and the simulator's own volley fired from the game's state at the volley's start, over 1000 streams.
3. A verdict: chance (the simulator gives 1 or fewer hits from that state with a probability that is not negligible), or a named gap with the step where game and simulator part (aim, arc clamp, launch, flight, hit test).

## Plan

- A PlayMode capture, beside `LearnedHelmCaptureTests`'s port circle (same start, same weights), that subscribes to `Cannonballs.Launched`, `HitHull` and `HitWater` and writes one row per ball of the brig's: time, battery, muzzle, velocity, outcome, and the brig's and sloop's position, yaw, speed and steering at launch; plus the fight log at the decision rate (0.1 s) from 20 to 28 s.
  First check the capture is deterministic: two runs give the same 1-of-9 volley; if not, run it a few times and record each.
- A scratch script in `Tools/sim` (not committed unless it becomes a tool): the game's balls through `sim/balls.py` against the sloop's logged path; then the simulator state built from the game's at the volley's start (both ships, the brig's battery mid-volley as logged) and `guns` and `balls` stepped over 1000 streams; the histogram of hits.
- Compare step by step: launch velocities against `guns.py`'s aim for the same muzzle and target state, then the flight, then the hit test.
- If a gap is found and its fix is a few lines in the simulator (or the game, if the game is the one that is wrong, which is then a question), make it with a test; else record it for `23_learned_brig_in_game`.

## Out of scope

- Retraining; volleys from other starts; any change to how the game's guns work without a question first.

## Done when

- The per-ball table of the game's volley and the simulator's comparison are in "What the implementation found", with the verdict.
- If the simulator was fixed: `uv run pytest` passes with a test for it, and the port-circle comparison is rerun.
- The gates pass if any game file (a test) changed.

## What the implementation found
