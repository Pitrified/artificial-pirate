---
status: done
---

# Phase 3 - The policy in the game

## Overview

The real test of the simulator: the brig trained in phase 2 sails in the game.
Context: [`00_start.md`](00_start.md), depends on [`02_helm_smoke_run.md`](02_helm_smoke_run.md).

## Goals

1. A `LearnedHelm` beside `CircleHelm` in `Game.Gameplay`: builds the observation as the simulator does, runs the network, calls `SetInput` ten times a second.
2. PlayMode captures of the learned brig against one and against two scripted sloops, and a check of what it does.

## Plan

- The forward pass in C#, hand-written (`00_start.md` Q11): dense layers and element-wise activations only, weights from a JSON `TextAsset` set in the Inspector, buffers allocated once.
  If the network needs anything more, stop: it goes through the Inference Engine instead, which needs its own decision on adding the package.
- An EditMode test: the C# forward pass gives the same actions as the Python one on the 100 observations exported in phase 2.
- The observation as `Tools/sim/sim/env.py` builds it (`OBSERVATION`, `observation_scales`): the nearest afloat ship of another side, of any type, scaled by that type's max speed; forts are not observed, as in training. The reload and firing of the two broadsides need a small internal read on `Broadside`.
- An EditMode test of the observation: a known pair of ships gives the expected numbers.
- Not in `Game.unity` for now (`00_start.md` Q14): the PlayMode capture puts `LearnedHelm` on a brig and `CircleHelm` on the sloops; the scene and `docs/functional-specs.md` are unchanged.
- The captures (Q13): sloops on `CircleHelm` circles of different radii, one and two of them; read with `measure.py` and looked at.
  The check: does the brig close, bring a battery to bear, fire, keep station or chase; does it behave as in the simulator (time in arc, hits dealt and taken per minute, compared with the simulator's numbers for the same start); anything odd, such as sitting inside a sloop or circling with no target.
- The gates of `docs/headless-unity.md` §3; `docs/systems/combat.md` gains the helm, described as not yet in the scene.

## Out of scope

- Fixing the simulator: what the run shows goes to phase 4.

## Done when

- The gates pass; the captures are looked at and the check above is written in "What the implementation found".
- A phone run is not required (Q13).


## What the implementation found

- The game matches the simulator closely from the same start, one sloop on a 45 m circle: sloop sinking at 17.2 s in the game against 17.3 s in the simulator (18.05 s mean over 20 random streams), 17 hits dealt and 0 taken in both, the starboard battery with a target in arc 5.6 s in both, nearest approach 56.6 m against 56.7 m.
  The brig's position relative to the circle at 10 s differs by about 0.2 m.
- What the brig does: closes at about half throttle, turns hard to port at 7 to 9 s to bring the sloop onto its starboard side, fires at 87 m, holds the sloop at 60 to 90 degrees to starboard 57 to 66 m off, cuts throttle and swings to starboard as the reload ends, fires again at 60 m.
  It never enters the sloop's arc and takes no hits.
- Two sloops (45 and 80 m circles): the same move twice, sloop 0 sinking at 17.2 s, sloop 1 (224 m off when the first sank, beyond the training starts) at 42.0 s; 34 hits dealt, 0 taken.
- It never circled without a target, sat inside a sloop, rammed, or used its port battery: against sloops circling to starboard it only uses starboard. A target that does not circle is untested.
- The game looks for an enemy within a 400 m radius (the simulator at any range); with none it holds throttle 0 and rudder amidships, which is a choice, not trained behaviour.
- The first implementation read the weights with a 200-line hand-written JSON reader; the export was changed instead to flat weights and a list of checks, which Unity's `JsonUtility` reads, and the reader deleted.
- Plan citations had crept into code and docs (also `Tools/sim/README.md` from phase 1, missed in that review); removed, `plans.py check --citations` now passes.
- The observation is scaled by the game's own values (types' max speeds, gunnery reload and range), not the file's `scale` entries; they agree for brig against sloop.
- The capture uses the player's sloop and a copy of it on `CircleHelm`; the player's sinking sends the game to GameOver while play continues, which the test tolerates.
