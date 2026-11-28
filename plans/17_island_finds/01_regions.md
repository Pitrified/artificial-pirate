---
status: done
---

# Phase 1 - Regions and the settled island

## Overview

The world's shape before anything stands on it: clusters and open water, and one island per settled archipelago large enough for a village.
First, because the village's size depends on the island it gets, and the scale is judged on the map before any model exists.
Context: [`00_start.md`](00_start.md).

## Goals

1. Regions: a coarser grid over the cells, each region's kind (open sea, archipelago, settled archipelago) drawn from a new `WorldHash` stream of the seed and the region's coordinates, so a cell's island stays local to the seed and streaming is unchanged.
2. The region sets its cells' island chance; open sea has few or no islands.
3. A settled region has exactly one settled island, in a cell drawn from the region: radius about 120 to 180 m, round enough to hold it, with a low flat strip of about 100 x 60 m at 1 to 3 m on its lee side (from `WindFromDeg`), its shore there straight enough for a 50 m pier.
   Its draws are a new stream; the island record (`IslandSite`) says it is settled and where the strip and the pier's rectangle are, for phase 3.
4. The gaps measured over seeds, against the targets: 150 to 300 m of open water inside an archipelago, 0.5 to 1 km between, a settled island every 600 to 1300 m of sailing.
5. The start clearing (340 m) and the start island unchanged.
6. The fixed settled island near the start: in every world, just outside the start clearing, its strip on the lee side, clear of the anchored ships and the circling brig.
   It is world generation, so it is here; phase 3 puts the village on it.

## Plan

Settled at the phase's review, 2026-11-28, from the code.

Regions:

- A region is `RegionCells` x `RegionCells` cells (a setting), region (0, 0) holding cell (0, 0); its kind is one draw from a new stream of the seed and the region's coordinates: open sea below `OpenSeaShare`, settled below `OpenSeaShare + SettledShare`, else archipelago.
- A cell's island chance is its region's (`OpenSeaChance`, `ArchipelagoChance`; a settled region uses the archipelago's); the size ranges stay shared, a range per kind only if the measurement asks for it.
- Starting values, to tune on the measurement: `RegionCells` 2 (800 m), shares 0.3 open sea and 0.4 settled, chances 0.05 and 0.9.
  The targets pull against each other: a village every 600 to 1300 m wants small regions and many of them settled, open stretches of 0.5 to 1 km want whole regions empty.
  If no setting meets all three, stop and ask with the numbers.
- After the measurement (`00_start.md` Q13 c): `RegionCells` 3, shares 0.3 open sea and 0.5 settled, chances 0 and 1, and `SettledPerRegion` 2 settled islands in a settled region.
  Each is placed as the first is: the drawn cell, else the next round the region; the second also clears the first's keep-clear area and the first clears its; a region that fits only one keeps one.
  The fixed settled island counts as one of its region's.
  The settings asset's values change through a throwaway editor method, deleted before the commit.

The settled island:

- In a settled region, a cell drawn from a new stream holds a settled island (two since Q13), present whatever the chance: radius `SettledRadius` (120 to 180 m), peak `SettledPeak` (10 to 25 m), round (stretch 1, no lobes), with its own low warp and coast wobble (`SettledWarp` 0.15, `SettledCoastWobble` 0.08).
  The coast wobble becomes a field of `IslandSite` (today a setting read in `IslandHeight`, `Site` and `ShelfPad`), the settings' value for every other island.
  A round island's reach is then about 1.45 radii plus 33 m, so 180 m fits a 400 m cell; the 400 m cells stay.
- The lee bearing is the wind's way: `WindFromDeg` plus 180 degrees, clockwise from north; check against `ShipSails` which world axis is north before using it.
- The pier's root is where the ground crosses the waterline marching out from the centre along the lee bearing (the site's own `IslandHeight`).
  The pier is a rectangle from 5 m inland of the root to `PierLength` (50 m) out, `PierWidth` (8 m) wide, along the bearing.
  The strip is a rectangle inland of the root, `StripSize` (100 m along the shore by 60 m inland).
- `IslandSite` gains a settlement record (settled or not; the root, the bearing out to sea; the strip and pier sizes from the settings), so phase 3 needs no more draws.
- The strip's ground: inside it, the land is blended to `StripHeight` (2 m), the blend fading in over the first 10 m inland (by the lobe's rise times the radius) so the beach still rises from the waterline, and out over a margin at the strip's other edges.
- Keeping the village clear: an island in any cell whose bounds overlap a settled island's keep-clear area (the strip, the pier, and water `PierApproach` (80 m) beyond the pier's end and 40 m to each side) is dropped, as the start clearing drops islands today.
  Whether a cell is settled depends only on region draws, so a cell asks its 3 x 3 neighbours' regions without recursion; settled sites are kept once worked out.

The fixed settled island near the start:

- In every world, a settled island of radius `FixedSettledRadius` (150 m) centred upwind of the origin, at the distance where its bounds just clear `StartClearing`, so its lee strip and pier face the start.
  Its cell holds it in place of its own draws; its region has no other settled island; its keep-clear drops neighbours as any settled island does.
- From the start: the anchored giant at (-150, 200) and the circling brig's circle at (70, -70), 45 m round, stay inside the clearing; the pier's end at about 380 m from the origin.

Measuring and showing (a `WorldSurvey` editor tool in `Game.Editor`, run from the command line like `SceneCapture`):

- Render: a PNG of `HeightAt` over a square around the origin, water by depth and land by height, the settled strips and piers marked, the regions' borders tinted by kind.
- Measure, over seeds 1 to 5 on a 10 x 10 km square at 10 m: for water, the distance to the nearest land (a distance transform), per region kind its median, 90th percentile and maximum, so a gap is about twice the distance; the targets are an archipelago's 90th percentile 75 to 150 m and open sea's maximum 250 to 500 m.
- Villages: straight tracks of 20 km in random directions, the settled islands whose centre comes within 500 m of the track, the mean distance sailed between them (target 600 to 1300 m).
- Cost: the islands and their triangles (`IslandMeshBuilder`) in each 5 x 5 square across the area, the mean and the maximum; draws are 2 an island.
- Its numbers go in the log and the render is shown to the user.

Tests and docs:

- `WorldGeneratorTests.IslandChance_IsTheShareOfCellsWithAnIsland` and the radius-under-`Radius.y` assertion change by design: per region kind, and the settled ranges for settled islands; not loosened.
- New (EditMode): a region's kind the same in any order of asking; each settled region holds exactly one settled island; the strip within 1 to 3 m and on the lee side; the pier's water deeper than a brig's draft (3.4 m) along its outer half; no other island in a keep-clear area; the fixed settled island in every world for seeds 1, 777, -42, its bounds outside the clearing; the start clearing still open water.
- A test whose fixed point was open water by today's layout and now lands on an island gets a point that is open water again, its intent kept.
- `docs/systems/world.md`: the regions, the settled island, the fixed one, the settings and the survey tool (the phase's own system page; the spec waits for phase 4).

## Out of scope

- Anything built on the island (phases 2 and 3).
- Changes to the island mesh resolution, unless the probe shows the 56 x 56 grid faceting on a 180 m island; then it is a step here.

## Done when

- The measurements in the log, within the targets or with the reason they are not.
- Map captures shown to the user.
- A loaded square's islands, triangles and draws measured as in `world.md`'s cost line, with a full archipelago loaded: up to 25 islands at 2 draws each is 50 of the 80 draws before any ship or village.
- Gates green (`Tools/gates.sh all`).

## What the implementation found

- The first settings (2 x 2 regions, chances 0.05 and 0.9) gave villages at the target pace but an even scatter; 3 x 3 regions read as archipelagos but doubled the village spacing; two settled islands a region (Q13 c) gives both.
- Final survey, seeds 1 to 5, 10 x 10 km each, distance from water to land (median / p90 / max): archipelago 100 / 209 / 475 m, settled 110 / 224 / 498 m, open sea 332 / 583 / 1185 m.
  The archipelagos' typical gap (twice the median) is about 200 m, inside the target; the p90 is pulled up by water at region edges.
  Open stretches reach about 1.2 km where two open regions meet, past the 1 km target.
- Villages along straight tracks: 882 m apart at the median, 1374 m mean, none of the 1000 tracks without one.
- Cost: a loaded square holds at most 25 islands, 42 k triangles and 50 draws; islands alone take 50 of the 80 draws in the densest square, before ships and villages.
- A larger range of ordinary radii changes nothing: a stretched island is already shrunk to fit its cell.
- Two settled islands that clash needed a rule the plan missed: the region ranked lower (the fixed one first, then lower coordinates) keeps its place.
- The strip is not flat over its whole rectangle: the shore is only near straight, so its far corners can be water or a wider beach; the centre block, 25 m and more inland and 20 m either side of the pier's line, is 1 to 3 m on every tested seed.
- The island mesh's faceting on a 180 m island was not probed; phase 3's captures judge it.
