---
status: done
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

Capture in `9968c69` (`BallLog`, a PlayMode case beside the port circle); scratch analysis not committed.

- The capture is not deterministic: five runs gave 1, 8, 8, 5 and 8 hits of 9 on that volley; the first volley starts a frame apart between runs (14.900 or 14.933 s).
  Probably the frames spent loading the scene shift the waves' phase against the fight; not traced.
  The run that lost the fight (brig sunk 42.9 s, 15 dealt, 27 taken) had volleys of 9, 1, 4 and 1 of 9.
- The lost volley, ball by ball: 1 hull hit, 8 into the water 0 to 4 m short of the sloop's near side, the water there standing at +0.02 to +0.65 m.
  The sloop's hull sat about 1.5 m below the mean sea: in a trough (water -1.7 to -0.35 m at its centre) and settled 0.68 m by damage at health 0.46.
- The aim is not the gap: the simulator's solve and arc clamp from the same muzzle and sloop state give the game's headings (the first two clamped at the arc's edge in both); the game's elevations match a solve onto the settled, heaved hull, 1.2 to 1.9 degrees lower than the simulator's aim at a hull on the waterline.
- The game's own balls flown by `sim/balls.py`: 5 of 9 hit with the hull box at the waterline; 8 of 9 with the box moved to the game's hull height and the sea flat there. The waves took the rest.
- The simulator's own volley from the game's state, 1000 streams: 7 hits in 2, 8 in 209, 9 in 789; 1 or fewer in none (p < 0.001).
- Verdict: a gap, not chance. The game's aim point is on the hull (`AimPoint`, half the freeboard over the hull), and `WaveRider` moves the hull and its collider with the waves' heave and the damage settle; the simulator has a flat sea and keeps the hull at the waterline (`sim/damage.py` left the settle out as visual, which was wrong for the guns).
  Systematic: volleys at a whole target land everything in all runs (brig 9/9, sloop 6/6), at damaged targets balls are lost to the water (brig 1, 4, 1 of 9 at sloop health 0.46 to 0.16; sloop 3 and 4 of 6 at brig health 0.17 and 0.06), depending on the wave phase.
- Not fixed here: the simulator would need the game's wave field and the hull's heave and settle, more than a few lines; and whether the game's guns should aim below the local water at all is a question for the game, `00_start.md` Q18.
