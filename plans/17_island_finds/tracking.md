# implementation tracking

Villages to find on islands, with a pier for two brigs, and the world scale they need first: regions of open sea and archipelagos over the cell grid, the gaps halved, a settled island large enough for a village.
Analysis and decisions in [`00_start.md`](00_start.md).

## Key decisions

- Ships, buildings and the pier at true size; islands and gaps compressed (`00_start.md` Q1).
- A small village of 8 to 12 houses, a storehouse and a tavern; a pier about 50 x 8 m, a brig on each face (Q2, Q3).
- A region grid over the cells: open sea, archipelago, settled archipelago, one village per settled one (Q5); after phase 1's measurements, 3 x 3 regions with open sea empty and two villages per settled region (Q13).
- Gaps of 150 to 300 m inside an archipelago, 0.5 to 1 km between, a village every 1.5 to 3 minutes; starting targets, tuned on the phone (Q6).
- A village is seen and marked, nothing more; using the dock went to the spec's Next list (Q8).
- A fixed village near the start besides the generated ones (Q9).
- The pier stops ships as the shore does: a rectangle on the settled island's record, checked by `HullContact` beside `HeightAt` (Q11).
- 3 or 4 village layouts from one builder, picked by the island's seed; houses placed one by one went to the spec's Next list (Q12).
- No battery, nothing to shorten crossings (Q4, Q7).
- Sand and grass blended by height in one island material, one draw an island (Q14 b), found by phase 3's captures.
- Old saves load a different world; no migration before the first release (`docs/systems/save-system.md`).

## Phases

| #  | Phase                          | Plan                                             | Status  |
| -- | ------------------------------ | ------------------------------------------------ | ------- |
| 1  | Regions and the settled island | [`01_regions.md`](01_regions.md)                 | done |
| 2  | Village and pier models        | [`02_village_models.md`](02_village_models.md)   | done |
| 3  | Placement and the map          | [`03_placement.md`](03_placement.md)             | done |
| 4  | Sand and grass blended         | [`04_island_blend.md`](04_island_blend.md)       | done |
| 5  | Verify                         | [`05_verify.md`](05_verify.md)                   | done |

Status values: draft / planned / in progress / done / superseded / discarded.

## Log

Append-only. Newest at the bottom.

- 2026-11-26 : cut feat/17_island_finds; read the world, ships and budget; two research passes on real sizes and other games; analysis and Q1 to Q10 in 00_start.md.
- 2026-11-26 : the note that old saves need not survive before the first release went into `docs/systems/save-system.md`.
- 2026-11-28 : Q1 to Q10 folded in (Q3 a for two brigs, Q6 b, the rest as recommended); phases 1 to 4 written.
- 2026-11-28 : reviewed phases 1 to 4 against the code. Corrected: the settled island fits 400 m cells up to about 190 m (reach 1.9 radii plus 33 m), so smaller cells only if measured, at the settled island's cost; two `WorldGeneratorTests` change by design; the fixed settled island moved from phase 3 to phase 1 (world generation); phase 1 measures draws with a full archipelago (up to 50 of 80 from islands); the map's village markers come from the island records. Raised Q11 (how the pier stops ships) and Q12 (village layouts).
- 2026-11-28 : Q11 c and Q12 a folded in; "villages laid out house by house" added to the spec's Next list.
- 2026-11-28 : phase 1 review against `WorldGenerator`, `IslandSite`, `SO_WorldSettings` and the tests: the plan now settles the region draw, the settled island's shape (its own warp and coast wobble, so the coast wobble moves onto `IslandSite`), the pier's root by marching along the lee bearing, the keep-clear area dropping neighbours, the fixed settled island upwind of the start, and a `WorldSurvey` editor tool for the render and the measures (distance to land per region kind, villages along straight tracks, cost per 5 x 5 square). Size ranges per region kind dropped unless the measurement needs them. Noted that the village spacing and the open stretches pull against each other.
- 2026-11-28 : phase 1 generator committed (446754d): regions, settled islands, keep-clear, fixed settled island, tests; its implementer added a clash rule between settled islands that the plan missed. Gates green; PlayMode's `WaterRippleTests.Cannonball_LandsInTheWater_AndSinks` failed once (11.2 m off against 8 m, a test with no world) and passed on the rerun: flaky, not this change.
- 2026-11-28 : `WorldSurvey` committed (090f092), with `-surveySet` overrides added for tuning. Probes: larger ordinary radii change nothing (stretched islands are shrunk to their cell); 2 x 2 regions keep the village pace but read as an even scatter; 3 x 3 regions read as archipelagos but double the village spacing. Stopped on `00_start.md` Q13.
- 2026-11-28 : Q13 c folded in: 3 x 3 regions, open sea empty, archipelagos full, half the regions settled with two settled islands each.
- 2026-11-28 : two settled islands a region and the 3 x 3 settings committed (61c68bf); the subagent's extra-island draw streams were renumbered past the last constant, fixed by mixing the island's place into one stream. Gates green (EditMode 340, PlayMode 32). Closing review: survey numbers in 01's findings; open stretches up to 1.2 km where two open regions meet; islands take up to 50 of 80 draws, for phase 4's phone run; the strip's corners are not flat, which phase 3 plans around. Phase 1 done.
- 2026-11-28 : phase 2 review against the builders, the palette and `ModelSetup`: one builder with four layout objects and the pier in one FBX, all on the `Palette` slot (one draw each), the settlement's frame at the pier's root with -Y to sea, foundations for the 1 to 3 m ground; the Unity capture moves to phase 3, since nothing places the village before it.
- 2026-11-28 : phase 2 committed (002f897): `village.py` with four layouts and the pier on the palette, a `probe_only` export filter in `build.py`. Renders reviewed (houses read, scale right against a figure and a brig box, layouts differ); gates green. Closing review: doors can sit below 3 m ground and mirroring is untested, both for phase 3. Phase 2 done.
- 2026-11-28 : phase 3 review against `WorldStreamer`, `HullContact`, `Minimap`, `WorldMap` and `GameManager`'s map: settlements pooled with their islands from the `Village` model, `WorldGenerator.PierAt` beside `HeightAt` in `Aground` (only the leading end, as the shore), village markers from the settled sites in explored cells on both maps with an icon from `textures.py map_icons`.
- 2026-11-28 : phase 3 placement and the pier committed (2149dbd), the maps' village icons (2fb355d), `CAPTURE_RANDOM_SEED` for repeatable captures (0258cda); gates green (EditMode 349, PlayMode 34). The subagents left background work running twice; stopped before the main agent's Unity runs. Captures of the fixed village (seed 1547616051): the village and pier read at the start, from 210 m and beside a brig at the pier; two villages in view from the start. `SceneCapture` cannot show streamed islands (edit mode), so the sequence capture was used. The settled island's sand-to-grass edge steps in 9 m stairs: stopped on Q14.
- 2026-11-28 : Q14 b folded in: a new phase 4 blends sand and grass in one island shader, Verify renumbered to 5. Phase 3 closed: its findings written, the draws with a village in view left to the phone run. Phase 3 done.
- 2026-11-28 : phase 4 review: `Flag.shader` has the shadow caster and receiving pattern to follow; only the Game scene uses `M_Sand` and `M_Grass`; no code or test loads them by path. Plan unchanged.
- 2026-11-28 : phase 4 committed: one island shader and material, one submesh; the edge smooth in the pier capture, colours within about 3 %, islands at most 25 draws a loaded square (from 50); gates green. Phase 4 done.
- 2026-11-28 : phase 5: spec updated (46f06d4: archipelagos, open sea, villages seen and marked in the game; more finds and the giant's-size islands stay in Next); `world.md` and `building_assets.md` already current from the phases; dev APK built on 46f06d4 (Build SUCCEEDED). Waiting on the phone run and the user's read.
- 2026-11-29 : phone run on dev 46f06d4 (Pixel 7 Pro), the player in the giant, 181 s: 60 fps (frame p50 and p95 16.8 ms), GPU p50 11.8 ms and p95 13.8 ms (phase 16's 12.3 and 13.3), CPU p50 16.8 ms and p95 18.3 ms, 11 slow frames (0.10 %), 0 problems; the worst frame 442 ms in the first two minutes (the last 60 s at most 100 ms), one 5.8 MB allocation. Whether two villages and a giant were in view, and the user's read of scale and density, still to come.
- 2026-11-29 : the user's read: one village in view, the scale decent, a village quick to reach, the player in the giant. Phase 5 done; the folder done.
- 2026-11-29 : the user's read: the islands work for the giant; "islands made for ships the giant's size" removed from the spec's Next list.
