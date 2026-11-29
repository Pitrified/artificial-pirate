# 📄 `docs/systems/world.md`

## Overview

The sea grows as the ship sails: islands are generated from a seed, cell by cell around the ship.
Plain, layered and deterministic, so later content (settlements, loot, wrecks) can be another layer on the same island records.

---

## Layers

| Layer | Where | What it is |
| ----- | ----- | ---------- |
| Seed | `WorldGenerator.Seed` | An int; the same seed gives the same world |
| Cells | `CellCoord`, `WorldGenerator.CellAt` | Squares of `CellSize` (400 m), cell (0, 0) centred on the origin |
| Regions | `RegionCoord`, `WorldGenerator.RegionAt`, `KindOf` | Squares of `RegionCells` x `RegionCells` cells (800 m), region (0, 0) holding cell (0, 0); each is open sea, an archipelago or a settled archipelago, drawn from the seed and its coordinates |
| Islands | `IslandSite`, `WorldGenerator.TryGetIsland` | At most one a cell, centred anywhere in it and reaching no further than the next cells (a jittered grid); its cell is its id, and it has its own seed |
| Settlements | `IslandSettlement`, `WorldGenerator.SettledCount`, `Settled`, `FixedSettled` | On a settled island: the pier's root on the lee side, the bearing out to sea, the rectangles of the strip, the pier and the area kept clear, and on about half of them a fort |
| Pier | `WorldGenerator.PierAt` | Whether a point is on a settled island's pier, asking the 3 x 3 cells around it as `HeightAt` does; the ground under a ship's leading end is `HeightAt` and `PierAt` |
| Height | `WorldGenerator.HeightAt` | The ground at any point, in metres: the highest of the islands in the 3 x 3 cells around it; the waterline is 0 and the open sea's floor `Seabed` |

## Rules

- **Every draw comes from a hash** of the seed and the cell's coordinates (`WorldHash`), one stream per kind of draw. A cell can be asked for in any order and always comes out the same; a new kind of draw takes a new stream and moves none of the others.
- **An island reaches no further than the next cells.** Its centre is anywhere in its own cell, and its bounds (`IslandSite.Bounds`: every lobe's ellipse at its widest coastline, turned, plus the warp and the seabed slope) at most a cell from its centre; a radius that would reach further is shrunk to fit. So `HeightAt` asks the 3 x 3 cells around a point and takes the highest ground: islands may meet and merge, and the grid does not show.
- **The shape** (`WorldGenerator.IslandHeight`):
  - the point is first pushed about by noise (`Warp`, features about 1.6 radii apart), which bends the island and gives it hooks and bays;
  - it is measured against each lobe: the main one, and up to `Lobes` more set out to `LobeSpread` radii, each an ellipse stretched up to `Stretch` along the island's turned length, its edge wandering by `CoastWobble`;
  - inside the highest lobe the land is a cone to the lobe's centre (smaller lobes rise less), varied by hills and raised to `Redistribution`, which flattens the shores and sharpens the peaks; under the waterline a smooth slope reaches the seabed over `ShelfWidth`.
- **Regions.** A region's kind is one draw from its own stream of the seed and the region's coordinates: open sea below `OpenSeaShare`, settled below `OpenSeaShare + SettledShare`, else archipelago.
  It sets the island chance of its cells: `OpenSeaChance` for open sea, `ArchipelagoChance` for the others; the size ranges are shared.
  A region drawn settled that ends up with no settled island is an archipelago, and `KindOf` says so.
- **The settled island.**
  - A settled region holds up to `SettledPerRegion` (2), each in a cell drawn from the region, present whatever the chance, round (stretch 1, no lobes), radius `SettledRadius` (120 to 180 m), peak `SettledPeak`, with its own low `SettledWarp` and `SettledCoastWobble` (the coast wobble is a field of the site, the settings' value for every other island).
    Their draws are streams of their own; the cells of the islands after the first come from one stream apart from the first's, with the island's place mixed into the hash.
    If the drawn cell's island would reach into the start clearing, or into the keep-clear area of another settled island or have that one's bounds in its own, the next cell round the region is tried; a cell already holding a settled island is skipped.
    A region where only one fits keeps one; if none fits the region has no settled island.
    Islands of one region are placed in turn and each must clear those placed before it, both ways.
    `SettledCount(region)` and `Settled(region, i)` give them without allocating; `TryGetIsland` gives a cell's.
  - The lee bearing is the wind's way: `WindFromDeg` plus 180 degrees, clockwise from north, with world +Z north and +X east, as `ShipSails` and the minimap read it.
  - The pier's root is where the ground crosses the waterline marching out from the centre along that bearing, in steps of 1 m, using the island's own `IslandHeight`.
  - `IslandSite.Settlement` holds the root, the bearing and unit direction out to sea, and three rectangles along that direction (`OrientedRect`):
    the strip, `StripSize` (100 m along the shore by 60 m inland of the root);
    the pier, from `PierInland` (5 m) inland of the root to `PierLength` (50 m) out, `PierWidth` (8 m) wide;
    the keep-clear area, from the strip's inland edge to `PierApproach` (80 m) beyond the pier's end, `PierSide` (40 m) to each side of the pier or as wide as the strip.
  - **The strip's ground.**
    Inside the strip the land is blended to `StripHeight` (2 m): fully where it is more than `StripBeach` (10 m) inland of the waterline, so the beach still rises from the water, fading out over `StripMargin` (15 m) outside the strip's other edges.
    The shore is not straightened: only the low warp and wobble keep it near straight, so the strip's far corners can be water or a wider beach on some islands.
  - **The fort.**
    A settled island has a fort when a hash of its seed (`WorldHash.Hash(site.Seed, 3, 0)`, after the streamer's layout and mirroring streams 1 and 2) is under `FortShare` (0.5), and the fixed settled island always has one; over the tests' seeds 50.6 % of settled islands do.
    It stands beyond one end of the strip, the end drawn from another hash of the seed (stream 4) under a half: from a point `FortAlong` (85 m) along the shore from the root and `FortOffshore` (60 m) out to sea, the march goes inland against the lee bearing in steps of 1 m to where the island's own height (with the strip's blend) first reaches `FortGround` (0 m, the waterline).
    That point is the fort's origin, the tip of its front at the water's edge, the rest of it on the beach and the ground behind, its stonework reaching 4 m below the waterline; it faces out from the island's centre (flat), its bearing `FortFacingDeg`, and `FortFootprint` is the `FortSize` (31.2 x 28 m) rectangle from its front inland.
    An island where the march never reaches the height has no fort: 4 of 1906 drawn on the tests' seeds, where the shore curves back inside 85 m along.
    85 m is the smallest of a sweep in 5 m steps that keeps the footprint off the strip, the village's buildings (45 m each side of the pier's line, to 62 m inland), the pier and the keep-clear area on every settled island of the tests' seeds, at least 3.2 m from the strip or the village (the same over 12 seeds as over 6, so the geometry sets it: each metre further adds a metre); at 80 m the footprint's inland corner turned toward the pier reached the strip on 182 of 1904 islands, at 70 m on all.
    The waterline lies 0.7 m out from the front along its facing on average, 1.5 m at most; the ground under the footprint rises to 1.7 m on average and 3.9 m at most, well under the 9 m gun platform.
    Its arc and range (90 degrees either side, 120 m) hold the pier's end on 70 % of the forts (35 % at 90 m, none from 100 m); it faces the water off the village's end.
  - **Keeping the village clear.**
    An ordinary island whose bounds overlap a settled island's keep-clear area or its fort's footprint is dropped, as the start clearing drops islands; two settled islands clash on the fort's footprint as on the keep-clear area.
    The fort stands outside the keep-clear area, so the area does not grow for it.
    A cell asks the settled islands of the regions within 2 cells (the farthest a keep-clear area can reach), found from region draws without recursion.
    Settled islands are never dropped: among two that clash, the one whose region ranks lower (the fixed one first, then lower region coordinates) keeps its place and the other moves to its next cell.
- **The fixed settled island** (`WorldGenerator.FixedSettled`): in every world, round, radius `FixedSettledRadius` (150 m), centred upwind of the origin (on the bearing the wind comes from) at the least distance, in 1 m steps, where its bounds clear `StartClearing`; so its lee strip and pier face the start, the pier's end 350 to 440 m from the origin, by the wind.
  Its cell holds it in place of its own draws, whose peak and seed come from the origin's cell since the cell depends on where it ends up; it counts as one of its region's, and the rest are placed as above, whatever the draw; its keep-clear area drops neighbours as any settled island's does.
  The anchored giant and the circling brig stay clear of its strip and pier whatever the wind.
- **The start island** sits in the origin's cell in every world, at the origin, round and unwarped, with a fixed seed: the scene's deck props stand on it, and the floating props, the sloop and the brig lie in its water. No other island reaches within `StartClearing` (340 m) of the origin: wide enough for the giant to lie at anchor in open water near the start, since a ship that size cannot get among the islands (`docs/systems/combat.md`).
- **The wind** (`WindFromDeg`) comes from one bearing for the whole world, drawn from its seed like the islands, so a world keeps its wind across a save with no saved field. The ships' sails are trimmed to it (`docs/systems/ship-controller.md`); it does not change their speed.
- **One height function.** Everything that needs the ground samples `HeightAt`.
- Plain C# over `SO_WorldSettings`, no scene objects, tested in EditMode. A cell's island is kept once worked out (a dictionary that grows by one entry a cell asked for), since a point asks nine cells.

## Streaming (`WorldStreamer`)

On the Game scene's `World` object, following the player's ship.

- The cells within `_loadRadius` (2: a 5 x 5 square, 2 km) of the ship's cell are loaded; when the ship enters another cell, the cells left out are unloaded.
- Islands are built one a frame, ring by ring outward, so the nearest come first.
- An island is a pooled object: a mesh from `IslandMeshBuilder`, the `M_Island` material, and a mesh collider (the floating props land on it).
- A settled island is built with its village: an instance of the `Village` model (the streamer's `_village`, `Village.fbx`, set on the scene's `World` object) from a second pool.
  The instance is placed at the settlement's root at y 0 and turned by its bearing (`Quaternion.Euler(0, BearingDeg, 0)`), which turns the model's +Z onto the sea.
  It shows one layout (`Village0`, `Village1`, ... found by name, as many as the model has) and the `Pier`: two draws.
  The layout is a hash of the island's seed (`WorldHash.Hash(site.Seed, LayoutStream, 0)`) modulo the layouts; it is mirrored (the layout's local x scale -1, the pier is not) when another hash of the seed (`MirrorStream`) is under a half.
  So the same island always shows the same village.
  The village is hidden and returned to its pool when its island is released, and reused by the next settled island built; a model without a layout or a pier is logged and builds no village.
  A streamer with no model builds none.
- A settled island with a fort is built with it: an instance of `PF_Fort` (the streamer's `_fort`) from a third pool, placed at the settlement's fort point at y 0 and turned by its facing (`Quaternion.Euler(0, FortFacingDeg, 0)`), named `Fort (x, z)` and `Restore`d each time it is placed, so a silenced fort is whole again when its island is next built.
  A fort made for the pool is handed the scene's `Cannonballs` and `CombatEffects` (`Fort.Use`), which the streamer holds as serialized references (`_balls`, `_effects`, set on the scene's `World` object), since the prefab cannot hold scene objects.
  The fort is hidden and returned to its pool when its island is released. A streamer with no fort builds none.
- `Begin(seed)` starts a world, dropping what was built and explored. `Awake` begins the scene's own `_seed`; `GameManager` begins the game's before the first frame.
- `IslandMeshBuilder`: a 56 x 56 grid over the island's bounds in its local space, quads wholly deeper than half the seabed left out, one submesh, UVs in world metres; it reuses its buffers.
  `Shaders/Island.shader` (`M_Island`) blends sand to grass per pixel by the object-space height (the island's local y is its height above the waterline): sand below 0.8 m, grass above, over a band of 0.5 m either side; it is lit by the main light with its shadows, ambient and fog.
- Cost: a loaded square holds 14.5 islands on average and at most 25, at most 42 k triangles and 25 draws (`WorldSurvey` over seeds 1 to 5, 10 x 10 km each); one draw an island.
- Survey: `Game.Editor.WorldSurvey` (`docs/headless-unity.md` §3) draws the ground as a PNG with the settled strips, piers and forts (grey), the region borders and the start clearing, and measures over seeds the distance from water to land by region kind, the sailing distance between settled islands, the regions' shares and the islands and triangles of every loaded square, as JSON and in the log.
- A linear fog in the sky's ground colour, from 400 to 900 m, hides islands being built at the edge of the square.

## The water's depth (`WorldDepthMap`)

On the `World` object, with the water, the streamer and the ship.

- A 256 x 256 map over 512 m around the ship: `clamp01((seaLevel - HeightAt) / 8 m)`, the encoding the water shader reads for its shore colour, foam and calm.
- A new world (a new `WorldStreamer.World`) is drawn at once. When the ship has sailed 128 m from the map's centre, a map around it is filled 16 rows a frame into the hidden one of two textures, and swapped in whole: 16 frames, 4 096 samples a frame.
- The centre moves in whole texels (2 m), so a texel always covers the same ground.
- It replaces the editor bake and `T_WaterDepth.png`, which needed the ground's colliders in the scene.

## Seed, exploring and the save

- **Explored cells** (`ExploredCells`, on the streamer): the cells within `_seeRadius` (1: a 3 x 3 square) of the ship's cell, added when the ship enters a cell. They are kept by cell, as islands are, so later state (an island visited, looted) can be kept the same way. `Version` goes up when cells are added, so a map can tell when to redraw.
- **The seed.** `GameSceneWiring` hands the streamer to `GameManager.RegisterWorld` before it wires the ground. With a save, the saved seed begins and the saved explored cells are added back; without one (a new game), a random seed from 1 up begins.
- **The save** (`GameSaveData`, [save-system](save-system.md#schema)) holds the seed and the explored cells; `GameManager` writes them with the ship.

## The maps

- **`WorldMapTiles`**: a cell drawn once as a tile of `SO_MapStyle.TileSize` (48) pixels, coloured by height (deep to shallow water, sand, grass, rock), and kept. Cells no island reaches share one open-sea tile; an island's tile is allocated the first time it is painted (9 KB).
- **`WorldMap`**, on the `World` object: the streamer's world in tiles; `Compose` draws any rectangle of cells into a pixel buffer, the cells not explored in `SO_MapStyle.Unexplored`, painting at most a budget of new tiles. Both maps compose from it, so a cell is painted once.
- **`Minimap`** (`Game.UI`, on the HUD, top right, 220 px): north up, the 3 x 3 cells around the ship in a 144 px texture, recomposed when the ship enters a cell or more is explored, one new tile a frame. The image shows a window two cells wide centred on the ship (`RawImage.uvRect`), and every ship in the window shows as its type's icon (`SO_ShipType.MapIcon`: its hull from above, bow up, `textures.py map_icons`), turned with its heading, tinted by side (`SO_MapStyle`: the player's white, an enemy red, an ally green) and sized by its length (0.5 px a metre: the brig 17 px, the sloop 10); the player's at the centre, the others from a pool of 8, found on the ships' layer.
  Villages show too, as a house icon (`T_MapIcon_Village`, `textures.py map_icons`) upright, tinted a warm ochre and 10 px (`SO_MapStyle`).
  They come from the settled islands of the 3 x 3 cells round the ship (`TryGetIsland`, `Settlement.Settled`) whose cell `Explored` holds and whose centre lies in the window, from a pool of 9.
  The fort of such an island shows at its fort point when that lies in the window, from a third pool of 9: its horseshoe plan from above (`T_MapIcon_Fort`), upright, in the enemy's red and 8 px.
  That list is recomputed only when the ship's cell or `Explored.Version` changes; each frame only tests the kept centres against the window, with no allocation.
  Tapping it raises `Clicked`.
- The HUD is uGUI, as the joystick and pause button are; `Game.UI` now references `Game.Gameplay` and uGUI.
- The HUD's canvas sorts above the UI Toolkit screens, so `GameSceneWiring` shows it only in `Playing`: on the map, pause and diagnostics screens it is off and cannot cover their buttons or take their taps.
- **The full map.** Tapping the minimap: `GameSceneWiring` calls `GameManager.OpenMap(worldMap, ship)`, which has `WorldMap.ComposeExplored` draw the smallest square of cells holding every explored one (at most 21 a side, 1 008 px, centred on the ship when they spread wider), places the ships on it (every ship over the picture, found once as it opens, the map pausing the game), then a village for each explored cell whose settled island's centre is on it (from `ExploredCells.Cells`) and its fort when its fort point is on it too, disables input and moves to `Paused`, as the pause screen does. `UISystem.ShowMap` shows it on the `Map` document (`UI/Map.uxml`, `MapPanel`): a square window on the picture, each ship's icon placed, turned and tinted (1 px a metre), then each village's, upright, ochre and 16 px, and each fort's, red and 12 px, and a Close button that raises `OnMapCloseRequested`, on which `GameManager` hides the map and resumes. `IUISystem` takes only a texture, the ships and villages as `MapMarker`s (the player's first, the villages after the ships) and the view's shares of the map's side, so `Game.UI`'s screens need nothing of the world.
- **Pan and zoom.** The window opens centred on the ship, `SO_MapStyle.ViewCells` (7) across, or the whole picture when less has been explored. One finger drags, two pinch about their midpoint, from the whole picture to `ClosestCells` (2) across; the view never leaves the picture. Ship centres on the ship, the zoom kept; Reset zoom goes back to the opening zoom, the centre kept. `MapView` holds the view and the gestures' math, with no Unity events; `MapPanel` feeds it the window's pointer events. At 48 px a cell, 2 cells across is soft.
- No pan or zoom yet; the map fits the explored area.

## The ground under the ship

`GameSceneWiring` hands the world to the player's `HullContact` (`UseGround`). A step that would put the hull's leading end (the bow ahead, the stern astern) over ground shallower than the draft, or on a settled island's pier (`PierAt`), is undone and the ship stops; it can turn or back away.
The pier is a rectangle on the island's record, with no collider and no change to the water's depth map: a hull lying alongside is not stopped, only a bow or stern meeting the pier is. See `docs/systems/ship-controller.md`.

## Settings (`SO_WorldSettings`)

| Field | Default | |
| ----- | ------- | - |
| `CellSize` | 400 m | |
| `RegionCells` | 3 | Side of a region, in cells |
| `OpenSeaShare`, `SettledShare` | 0.3, 0.5 | The shares of regions that are open sea and settled; the rest are archipelagos |
| `OpenSeaChance`, `ArchipelagoChance` | 0, 1 | The share of a region's cells with an island, by kind; a settled region's other cells use the archipelago's |
| `Radius` | 30 to 110 m | The main lobe at the waterline, before stretch and wobble; shrunk to reach no further than the next cell |
| `Peak` | 4 to 40 m | |
| `Stretch` | up to 2 | Length against width |
| `Lobes` | up to 2 more | |
| `LobeSpread` | 1.3 radii | How far a lobe's centre lies, at most |
| `LobeSize` | 0.35 to 0.75 | A share of the radius |
| `CoastWobble` | 0.3 | A share of the radius |
| `Warp` | 0.6 | A share of the radius |
| `Hills` | 0.5 | 0 a smooth cone, 1 strongly varied |
| `Redistribution` | 1.6 | |
| `ShelfWidth` | 25 m | |
| `Seabed` | -20 m | |
| `SettledPerRegion` | 2 | The most settled islands in a settled region |
| `SettledRadius`, `SettledPeak` | 120 to 180 m, 10 to 25 m | A settled island |
| `SettledWarp`, `SettledCoastWobble` | 0.15, 0.08 | A share of the radius |
| `StripSize` | 100 x 60 m | Along the shore, inland |
| `StripHeight`, `StripBeach`, `StripMargin` | 2 m, 10 m, 15 m | The strip's height, the blend in from the waterline, the blend out at its other edges |
| `PierLength`, `PierWidth`, `PierInland` | 50 m, 8 m, 5 m | |
| `PierApproach`, `PierSide` | 80 m, 40 m | Water kept clear beyond the pier's end and to each side |
| `FixedSettledRadius` | 150 m | The settled island near the start |
| `FortShare` | 0.5 | The share of settled islands with a fort; the fixed one always has one |
| `FortAlong`, `FortOffshore`, `FortGround` | 85 m, 60 m, 0 m | Along the shore from the root, out to sea where the march inland starts, the ground's height where it stops |
| `FortSize` | 31.2 x 28 m | The fort model's footprint: across its front, from its front inland |
| `StartRadius`, `StartPeak` | 24 m, 8 m | |
| `StartClearing` | 340 m | Open water kept around the origin, the giant's anchorage in it |

## Tests

`MapScreenTests` (PlayMode): tapping the minimap opens the map over the paused game; Close resumes.
`GameManagerTests` (EditMode): `OpenMap` from Playing shows the map with the ship placed and pauses, the close event resumes; from elsewhere it is ignored.
`WorldMapTests` (EditMode): the full map fits the explored cells, or caps around the ship; explored cells drawn by height and the rest dark; new island tiles painted within a budget, open sea free; the minimap drawing around the ship, centring its window, turning the ship's icon and raising `Clicked`. The minimap shows a village and its fort once their cell is explored, not before, upright and tinted. `MapIconsTests` (PlayMode): the anchored brig on the minimap in an enemy's red, both brigs on the full map; the fixed village and its fort on the minimap once their cell is explored. `BuiltModelTests`: each type's icon, bow up.
`WorldDepthMapTests` (EditMode): a new world drawn at once, shallow over the start island and deep in the open; sailing far fills a new map over frames before showing it; another seed drawn at once; the water grid following in whole quads.
`SaveRestoreTests` (PlayMode): a new game picks a seed; the seed and the explored cells come back on Continue.
`WorldStreamerTests` (EditMode): explored cells reveal a square and count only new cells; the streamer marks the cells around its target; a mesh follows the height function; the streamer builds the islands around its target one a frame, nearest first, drops those left behind, and starts again on another seed;
a settled island is built with its village at the root, turned to the sea, one layout and the pier shown; the layout and mirroring follow the island's seed; the village is hidden with its island and reused when built again;
the fixed island's fort is built at its point, turned to its facing, whole; a silenced fort is hidden with its island, kept in the pool and whole when built again.
`VillageTests` (PlayMode): the fixed settled island's village is built near the start in the Game scene; its fort is built whole, is silent while the player is at the start, fires at the player's sloop brought 70 m out along its facing, and is silent again at 170 m.
`HullContactTests`: aground only where the leading end is over shallow ground; a ship sailed at the start island stops short of it; aground when the leading end is on a pier, not short of it or alongside.
`WorldGeneratorTests` (EditMode): the same seed gives the same world in any order and another seed another; islands centred in their cells reach no further than the next, within the ranges; outside its bounds an island is the seabed; the start clearing is open water for several seeds; the share of cells with an island by region kind (without settled regions it is the chance, with them the keep-clear areas take some); a region's kind the same in any order, with its shares; each settled region holds one to `SettledPerRegion` settled islands and most hold two (the share measured over the test's area is logged); two settled islands of one region are clear of each other's keep-clear areas; `PierAt` true on a settled island's pier and false beside it, past its end, inland of it, in the island's middle and on the start island; on a settled island the strip within 1 to 3 m, on the lee side, the root at the waterline and the pier's outer half over water deeper than a brig's draft (3.4 m); no island in a settled island's keep-clear area or on its fort; a fort by about half the settled islands (within 5 %, the share logged) and always by the fixed one; each fort off the strip, the village's buildings, the pier and the keep-clear area, facing out from the island's centre, at least 3 m from the strip and the village, its front at the water's edge (on land, the waterline within 2 m along its facing; the ground under it logged); the fixed settled island in every world just outside the clearing, upwind with its pier facing the start, and clear of the anchored giant and the brig's circle; heights between the seabed and the highest peak; the start island at the origin with the props where they belong, for several seeds.
