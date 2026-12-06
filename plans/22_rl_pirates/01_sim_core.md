---
status: done
---

# Phase 1 - The simulator core

## Overview

The first version of the simulator: the cheap wins of `00_start.md` ("What it reproduces"), in JAX, with tests against numbers worked out from the game's code.
Everything later trains on it.
Context: [`00_start.md`](00_start.md).

## Goals

1. `Tools/sim/`, a `uv` project like `Tools/asset_builders/` (`package = false`, Python pinned), depending on `jax[cuda12]` and `pytest`.
2. Ship types read from `ArtificialPirate/Assets/Settings/SO_Ship_Sloop.asset` and `SO_Ship_Brig.asset`, and gunnery from `SO_Gunnery.asset`, by a small reader of the fields it needs, so the numbers are never copied by hand.
3. A pure, `vmap`-able `step` that moves ships, runs batteries, flies balls and applies damage, at a fixed dt of 1/30 s.
4. A scripted `CircleHelm`, ported, to drive ships that do not learn.
5. A throughput number for a batch of environments on this GPU.

## Plan

- `types.py`: read the assets (Unity YAML; read the needed keys by name, ignoring the `!u!` tags) into a table indexed by type: half length, half beam, draft, freeboard, max speed, acceleration, reverse factor, yaw rate, steering lerp, damaged speed floor, sink seconds, mast break numbers, ball damage, hull strength, the starboard muzzles (port mirrors them in x), bow and stern guns.
  The mast count per type comes from the masts on the prefab or the builder; if that is not cheap to read, a constant per type with a comment naming where it came from.
- `state.py`: the struct of arrays of `00_start.md` ("Shape of the JAX simulator"), fixed `N_SHIPS` and a ball pool of `N_BALLS` (start at 64), with `alive` masks.
- `movement.py`: `ShipController.Tick`: `MoveTowards` on speed, `Lerp(s, input, 6 * dt)` on steering, move along the bow, then yaw; zero input while sinking; the speed factor from health and masts.
- `guns.py`: `Broadside`: the 0.25 s look (nearest enemy within range and arc, between origins), volley steps one gun per row every 0.12 s, early end when the target leaves the arc, 5 s reload; per shot the aim point scattered along the length, the 3-iteration lead on the target's velocity, the arc clamp, the scatter in yaw and pitch.
  Rows from the muzzles as `Broadside.KeepRows` finds them (a new row where z falls).
- `balls.py`: launch into the first free slot (drop when full, counted); each step the analytic position, the segment against every other ship's box in its local frame (half length, half beam, from -draft to freeboard), first hit wins; water at y = 0; drop after 6 s.
- `damage.py`: `ShipDamage.Hit` and `Tick`: health, sinking over 8 s, then dead; the mast break draw `Lerp(0.5, 0.05, health) * min(1, amount / 0.15)`.
- `helms.py`: `CircleHelm.Tick`, the same look-ahead and hard-over angles.
- `env.py`: a JaxMARL-style wrapper: `reset(key)`, `step(key, state, actions)` with dicts by agent name, the physics run 3 times per decision; observation and reward are placeholders here, settled in phase 2.
- `tests/`, by hand from the code:
  - a sloop at full throttle from rest reaches 8 m/s in 2 s; a brig 7 m/s in 3.5 s;
  - full rudder held, the brig turns 20 °/s once the smoothing settles, at any speed, also stopped;
  - 17 brig hits sink a sloop, 27 sloop hits sink a brig; a sinking ship stops responding and is gone after 8 s;
  - a brig with a target held in the starboard arc fires a 9-gun volley over about 1 s, then nothing for 5 s;
  - a target 5 degrees outside the arc, or at 91 m, draws no fire;
  - at 30 m against a still brig almost every ball hits; at 85 m against a moving one, fewer (a sense check, the numbers printed);
  - a ball does not hit its own firer.
- `bench.py`: steps per second for 1, 256 and 4096 environments of two ships, with and without `jit`; the number goes in the log.
- A histogram of hit rate against range, written as a PNG to a scratch folder and looked at.

## Out of scope

- Ship contact, terrain, forts, frigate and giant, waves: the fidelity review decides (phase 4).
- Rewards, observations and training: phase 2.
- Any change in Unity.

## Done when

- `uv run pytest` in `Tools/sim/` passes.
- The throughput numbers and the hit-rate histogram are in the log.
- The game's gates are unaffected: `Tools/gates.sh` is not needed for a change under `Tools/sim/` only; `Tools/spec_check.py` passes.


## What the implementation found

- Hit rates are high at every range, 0.87 to 0.97 from 20 to 90 m, with or without the target moving.
  The pitch scatter turns the ball about the hull's right, which a broadside ball nearly flies along, so it scatters almost nothing vertically; the yaw scatter is at most about 3.5 m at 85 m, inside a hull's length; the lead is exact against a straight course.
  This is the game's formula, not a simulator bug: in the game too a battery that gets its arc on a target almost always hits.
  Misses come from the per-muzzle arc clamp near the arc's edge (0.67 to 0.89 at 18 degrees off the beam) and from turning targets.
  So the fight is decided by who holds the arc, which suits a learned helm.
- The 10 to 20 m bin (0.76 to 0.82) is partly the missing ship contact: hulls overlap and a muzzle inside the target's box does not hit it.
- `00_start.md` had the ball pool at 32 (the field default; the scene sets 96) and the list and settle as visual only (they move the hull's box); both corrected there. The simulator uses 64 balls.
- Volley steps run as one `if` per physics step since the 0.12 s gap is longer than 1/30 s, guarded at import.
- Masts read from the prefabs: sloop 1, brig 2.
- Modules sit in a `sim/` package, so that `types.py` does not shadow the standard library.
