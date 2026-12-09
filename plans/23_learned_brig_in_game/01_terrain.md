---
status: planned
---

# Phase 1 - Terrain in the simulator

## Overview

The simulator sails on open sea; the game is full of islands.
This phase gives the simulator the game's own ground, grounding as the game does it, starts on water, and a way for a ship to see land.
Context: [`00_start.md`](00_start.md) "Terrain in the simulator", Q3 to Q5.

## Goals

1. An export from the game: patches of real worlds' `HeightAt` and `PierAt` on a grid, with each patch's forts and check points.
2. The simulator reads a patch per environment: grounding, starts on water, 8 land rays in the observation.
3. Tests against the export's check points and the game's grounding rule; a throughput number with terrain.

## Plan

- **The export**, `Game.Editor.WorldSurvey` (or a sibling class in `Game.Editor` if it reads better), a batch method `ExportTerrainFromCommandLine -terrainSeeds ... -terrainOut DIR`:
  - per patch: the seed, the world's origin of the patch, 2 km square at 4 m (501 x 501 heights, float16), the pier mask at the same points, the forts in the patch (origin, facing in degrees), the wind is not needed;
  - patches: for each seed one centred on the world's origin and one centred on a random water point of an archipelago or settled region (drawn from the seed), about 16 seeds, so about 32 patches;
  - 256 check points per patch at random places off the grid points, with the exact `HeightAt` and `PierAt`;
  - written as one `.npz`-readable layout (raw little-endian arrays plus a JSON header), so Python reads it with numpy alone.
  - The seed list and the patch rule are committed (in the method, or a small JSON under `Tools/sim`); `Tools/sim/terrain/` is gitignored.
  - `docs/headless-unity.md` gets the command beside the survey's.
- **`sim/terrain.py`**: load the patches to device arrays; `height_at(patch, x, z)` bilinear, `pier_at` nearest; outside a patch the seabed.
  Each environment holds a patch index in its state, drawn at reset.
- **Grounding**, in `movement.move` or right after it as `HullContact` and `ShipController.Tick` do: the leading point (half a length ahead along the velocity, astern going astern; none below `MinPush`) aground where `height > -draft` or a pier; the step undone, speed 0, ram damage `(v^2 - 1.5^2) / 14^2` over the hull strength (read the constants from the assets as `types.py` does).
- **Starts on water**: as now, with each ship's place redrawn up to a fixed number of tries (proposed 8, masked) where its hull's corners and centre are not in water deeper than its draft; a sloop's circle drawn so its centre ring is in water where it can. In the origin patches the brig starts within 100 m of the game's circling brig's place (115, -70) and the sloop as now around it. The open-sea scenarios stay as they are (a patch index of none, no ground).
- **The rays**: 8, every 45 degrees from the bow; each the distance to the first sample, every 4 m from the ship's origin, where the ground is shallower than the own draft or a pier, out to `LAND_RAY_M` 120 m, divided by it (1 when clear).
  Added to `OBSERVATION` after the own state; the mirror swaps ray k with ray (8 - k) mod 8 and leaves 0 and 4.
  `test_mirror.py` extended: the observation of the mirrored state with the mirrored terrain is the mirror of the observation.
- **The scripted sloop** keeps `CircleHelm` and may ground, as in the game; the episode metrics count groundings per ship.
- `Tools/sim/README.md`: the terrain, the export command, the new observation.

## Out of scope

- Forts (phase 2), training (phase 3), the game's helm (phase 4).
- Land avoidance for the scripted sloop; the game's `CircleHelm` has none.

## Done when

- The export runs in batch mode and writes the patches; the simulator's `height_at` and `pier_at` match the check points (height within 0.5 m on the shores at 4 m spacing, exact far from the coast; a tolerance set from what bilinear gives, stated in the test).
- Tests: a ship sailing at a shore stops at the right place with the game's damage; a ship reversing onto a shore grounds astern; starts are on water; the rays of a ship beside a known island; the mirror test.
- `uv run pytest` passes; `bench.py` with and without terrain, the numbers in the log.
- The gates pass (the editor method is game code): spec, compile 0/0, EditMode, PlayMode.
