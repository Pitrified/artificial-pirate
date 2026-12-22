---
status: done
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

### The export (game side, `Game.Editor`)

- `Game.Editor.TerrainExport.ExportFromCommandLine`, beside `WorldSurvey` and using its `LoadSettings` pattern and `CommandLine.Value`: `-terrainOut DIR [-terrainSeeds 1,2,...]`, the default seeds 1 to 16 written in the class, so the committed code is the seed list.
- Two patches per seed, each a square of `Size` 2000 m sampled every `Spacing` 4 m, `Samples` 501 per side, row-major `[iz][ix]`, the sample (ix, iz) at (`centre_x - 1000 + 4 ix`, `centre_z - 1000 + 4 iz`):
  - `origin`: centred on (0, 0), the start clearing, the start island and the fixed settled island with its fort;
  - `away`: centred on a point drawn from `System.Random(seed)`: uniform in a square of +-4000 m, kept when its region is not open sea, it is more than 1500 m from the origin, the ground there is below -10 m, and some sample of the patch is land (above 0); at most 1000 draws, the seed skipped with an error if none fits.
- Per patch three files in `DIR`, named `<seed>_<kind>`:
  - `.heights`: 501 x 501 float32 little-endian, `HeightAt`;
  - `.piers`: 501 x 501 bytes, 1 where `PierAt`;
  - `.json` (`JsonUtility`): `seed`, `kind`, `centreX`, `centreZ`, `size`, `spacing`, `samples`, `seabed`, the forts whose point is in the patch as `{x, z, facingDeg}` (from every settled island of the regions the patch touches, `Settlement.HasFort`, `FortPoint`, `FortFacingDeg`), and 512 `checks` `{x, z, height, pier}` at points drawn uniformly in the patch, off the grid.
- `.gitignore`: `Tools/sim/terrain/`.
- `docs/headless-unity.md` gets the command in the table beside the survey's.
- An EditMode test: an export of one seed to a temporary folder writes the three files per patch, the sizes and the header as above, a sample equal to `HeightAt` at its point, the origin patch holding the fixed settled island's fort.

### The simulator (`Tools/sim`)

- `sim/terrain.py`: `load(DIR)` reads every patch into device arrays, `Terrain(heights (P, 501, 501), piers (P, 501, 501), origin (P, 2), forts, ...)`; `height_at(terrain, patch, x, z)` bilinear, `pier_at` the nearest sample; outside the patch, or for patch -1 (open sea), the seabed and no pier.
  A clear error when the folder is missing, naming the export command.
- **Grounding**, right after `movement.move` in `physics_step`, as `ShipController.Tick` and `HullContact` do: the leading point `HalfLength` ahead along the velocity (astern when the speed is negative; none below `MinPush` 1e-4 m/s); aground where `height > -draft` or a pier; then the position goes back to where it was before the step (the yaw keeps its turn, as in the game), the speed to 0, and the hull takes `(v^2 - h^2) / s^2` at `v > h` (`HarmlessSpeed` 1.5, `SinkingSpeed` 14, read from the assets into `TYPES`), **not** divided by the hull strength (`ShipDamage.Hit` takes it as it is), with the mast draw as a ball's hit (`damage.apply_hits` with one blow per ship).
  Its random key is `fold_in(key, 2)`, so the open-sea scenarios keep their streams.
  `SimState.groundings` counts the blows per ship.
- **Scenarios**: `Scenario.terrain` (False for `DUEL` and `VARIED_DUEL`, which stay as they are) and `Scenario.centre_m` (100 for those); a terrain scenario draws a patch per environment at reset (`EnvState.patch`, -1 on open sea).
  `TERRAIN_DUEL` here only as `VARIED_DUEL` on the patches with `centre_m` 400, so the starts reach the islands; phase 3 sets its opponents.
- **Starts on water**: 16 candidates drawn per environment as now, the first that fits kept (the first candidate if none does, counted in `infos`): the circle's 16 points and the sloop's place deeper than the sloop's draft plus 2 m; the brig's centre and its hull's four corners deeper than the brig's draft plus 2 m.
- **The rays**: 8, every 45 degrees clockwise from the bow; each samples every 4 m from 4 to `LAND_RAY_M` 120 m from the ship's origin and gives the distance to the first sample where `height > -draft` or a pier, over 120 (1 when clear).
  Appended to `OBSERVATION` after the 14 numbers of v2 (`land_0` ... `land_7`), so a policy of v1 or v2 reads the first 14.
  The mirror swaps ray k with ray (8 - k) mod 8 and keeps 0 and 4.
- **Tests**, with a small synthetic patch built in the test (no export needed): a ship sailing at a shore stops before it, its leading end at the right place, with the game's damage, and turns off; a ship going astern onto a shore grounds astern; a nudge (below 1.5 m/s) does no harm; a pier stops a ship; starts on water; the rays beside a known island; the mirror test (`test_mirror.py`) with a terrain mirrored in x.
  Against the export, skipped with its reason when the folder is missing: at the check points the grid gives the same aground verdict as `HeightAt` for the brig's and the sloop's drafts at 99% or more of the points, and the same pier verdict at 99% or more.
- `bench.py`: the varied duel with and without terrain.
- `Tools/sim/README.md`: the terrain, the export command, the new observation.

## Out of scope

- Forts (phase 2), training (phase 3), the game's helm (phase 4).
- Land avoidance for the scripted sloop; the game's `CircleHelm` has none.

## Done when

- The export runs in batch mode and writes the patches; the export's EditMode test passes.
- `uv run pytest` passes, the check-point test run against the export, not skipped.
- `bench.py` numbers in the log.
- The gates pass: spec, compile 0/0, EditMode, PlayMode.

## What the implementation found

- The export writes all 16 seeds, 32 patches, 41 MB, with no seed skipped; the away patches hold 1 to 4 forts.
- The check-point test against the real export passes: the simulator's `height_at` and `pier_at` agree with the game's `HeightAt` and `PierAt` at the 512 check points of every patch.
- Starts on water: of 8192 resets on `TERRAIN_DUEL`, 2 (0.02 %) found no candidate on water, both on patch 16; low enough to leave as is.
- GPU bench (Quadro RTX 3000), env steps/s at 1, 256 and 4096 envs: open sea 2.4k, 422k, 1.25M; terrain 1.9k, 309k, 463k.
  Terrain costs about 2.7 times open sea at 4096 envs; not profiled, most likely the 8 rays of 30 samples each.
- The Unity side was committed uncompiled before a reboot (the licence had expired); it compiled with 0 errors and 0 warnings on the first try once the licence was back.
