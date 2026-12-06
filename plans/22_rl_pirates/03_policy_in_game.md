---
status: in progress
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

