---
status: in progress
priority: 0
description: |
  Put the learned brig captain into the real game scene against the player. The simulator gains
  terrain, grounding and forts first, so the captain is trained in a world like the one it will sail.
depends_on: [22_rl_pirates, 25_aim_above_water]
comment: |
  Spun off from 22_rl_pirates (Q15, 2026-12-06); that folder's phase 5 trains against varied sloops first.
---

# The learned brig in the game

## The note

From the user, 2026-12-06, answering `22_rl_pirates/00_start.md` Q15: "b + fort as well".
That is: after the varied-opponents phase of `22_rl_pirates`, a new folder for terrain, forts and the learned brig in `Game.unity` against the player.

## Where it comes from

`22_rl_pirates` built a JAX simulator of the game's ships, guns and damage on open sea (`Tools/sim/`), trained a brig captain in it, and ran that captain in the game through `LearnedHelm`, in PlayMode captures only.
From the same start the game and the simulator agreed to within a second and a hit.
Its phase 4 ranked the simulator's gaps (`22_rl_pirates/04_fidelity_review.md`): the opponents first (that folder's phase 5), then terrain and grounding, which stand between the brig and the real scene full of islands; forts were added by the user.
Read `22_rl_pirates/00_start.md` (the rules read from the game's code, "Contact and grounding", "Forts", "The terrain") and its phase files before planning here.

## First thoughts, to be planned when picked up

- Terrain: a height grid saved from `WorldGenerator.HeightAt` (and the piers from `PierAt`) around a training area, grounding as `HullContact` does it, an observation of nearby land.
- Forts: static, the `Fort` timers and arcs, as the simulator's batteries; whether the brig observes them.
- The brig in `Game.unity`: on which pirate ship, and what the game spec and `docs/systems/combat.md` then say; this plan changes what the game is, so it updates `docs/functional-specs.md` by its last phase.
- Firing while turning fast: from `22_rl_pirates/00_start.md` Q17, the game and the simulator side by side for volleys fired from a brig in a hard swing, over many starts, after `25_aim_above_water` keeps the guns' aim above the water (phase 6 of `22_rl_pirates` traced its one volley to the waves and the damage settle, which the simulator leaves out).
  After `25_aim_above_water` the game aims at the hull above the water read at the ball's arrival, and its balls go on 2 m under the water and can still strike a hull; the simulator keeps a flat sea, hulls on the waterline and balls that end at the surface. Its phase 2 put the port-circle capture inside the simulator's spread (sloop sunk 26.0 to 26.7 s against 25.7 to 33.7 s); whether the simulator needs any of it is for this folder's comparison.
- Probably also: ship contact and ramming, since the player will close in, and the enemy's type in the observation.

## Analysis

Picked up 2026-12-07 on `feat/23_learned_brig_in_game`.

### The game as it is

- **The pirates** are hand-placed in `Game.unity`, each kept by a `ShipRespawn` (back 60 s after sinking, once the player is 300 m from its place): the giant at anchor at (-150, 200), a brig at anchor at (-35, 70) with no `ShipController`, and the sailing brig, which starts at (115, -70) on a `CircleHelm` circle of radius 45 m round (70, -70), throttle 0.5, to starboard.
  There is no spawner and no other helm: `CircleHelm` is the only one, and it neither looks for a target nor avoids land.
- **The player** starts in the sloop at (0, 55) (in development builds the brig, frigate or giant can be chosen), so the sailing brig is about 160 m off at the start, inside the start clearing (340 m round the origin with no island but the small start island at the origin).
- **`LearnedHelm`** steers through `ShipController.SetInput`, as `CircleHelm` does, every 0.1 s: 14 numbers (itself, both broadsides, the nearest afloat enemy ship within `_searchRadius` 400 m), dense 14-64-64-2 with tanh, `brig_helm_v2.json`.
  With no enemy it holds throttle 0 and the rudder amidships. It sees no land and no fort.
  It sails only in `LearnedHelmCaptureTests`, in open water.
- **Grounding** (`HullContact.Aground`): the point half a length ahead along the velocity (astern going astern), aground where `HeightAt > -draft` or on a pier; the step is undone, the speed set to 0, and the leading end takes a ram at that speed (`(v^2 - 1.5^2) / 14^2` of health, not divided by the hull strength).
  A ship that keeps steering into a shore turns on the spot and can get off.
- **Forts** stand by about half the settled islands, always by the fixed settled island 350 to 440 m upwind of the origin; they fight on `Pirates`, the brig's side.
  So for the brig a fort is an ally that fires at the player (120 m, 90 degrees either side of its facing, six guns one every 1.7 s, each reloading 10 s), never a threat; a ship's guns fire at forts of another side, so the player's do at forts, and the brig's never.
- **The world** is `WorldGenerator(seed)`, cells of 400 m, regions of 3 x 3 cells, island radii 30 to 110 m (settled 120 to 180 m), seabed -20 m, shelf 25 m. `Game.Editor.WorldSurvey` already samples it in batch mode (a PNG, a JSON of gaps); it is the place for an export.

### The simulator as it is

- Sloop and brig on a flat open sea, ships passing through each other, `CircleHelm` (either way round, or straight on) for the sloop, PPO with mirrored batches for the brig.
- Training: 200M steps in about 7 minutes a seed on this GPU; the curves settle by 10 to 20M.
- Evaluation over 1024 starts: return, sink rates, damage dealt and taken, overlap, battery shares, symmetry gap; baselines random, hold still, station-keeper (`evaluate.station_keeper`, which steers for a point 60 m abeam of the enemy).

### Firing while turning

The Q17 study is mostly answered already: after `25_aim_above_water` the port-circle capture won 5 of 5 runs, inside the simulator's spread, and the brig's volley fired in the hard swing landed 8 or 9 of 9 (1 to 8 before).
What the simulator still leaves out (waves, settle, balls under water) now makes hits in the game, if anything, a little more likely than in the simulator, not less.
Proposed: no phase of its own; every capture in this folder is compared with the simulator from the same start, as in `22_rl_pirates`, and a gap found there is chased then (Q8).

## The proposal

### Terrain in the simulator

- **The game's own ground, exported.** A batch method beside `WorldSurvey` writes `HeightAt` and `PierAt` on a grid over square patches of real worlds: per patch the seed, the origin, the cell size and the heights, plus the forts in it (origin and facing) and a few hundred check points with the exact `HeightAt` for the simulator's test.
  The simulator samples the grid (bilinear for the height, nearest for the pier) where the game calls the functions. One height function stays the rule: the simulator reads the game's, it does not port it (Q3).
- **The patches.** Proposed: 2 km squares at 4 m, 500 x 500 heights as float16 (about 0.5 MB each), about 32 patches over several seeds, half centred on the origin of a world (the start clearing, the start island, the fixed settled island and its fort, which is where the brig is met), half on random water in archipelagos and settled regions.
  Regenerated from the seeds by the batch method, so the grids are gitignored and the method and the seed list are what is committed (Q4).
- **Grounding** as `HullContact`: the leading point tested against the grid and the piers, the step undone, speed 0, the ram damage. It applies to every ship, the sloop too.
- **Starts** on water: the sloop's circle and the brig's place drawn as now, rejected and redrawn (a fixed number of tries, masked as JAX needs) where a hull would be aground; in the origin patches the brig starts near the circling brig's place in the game.
- **Seeing the land.** Proposed: 8 rays from the ship's origin, every 45 degrees from the bow, each the distance to the first ground shallower than the own draft (or a pier) out to `LAND_RAY_M` (proposed 120 m), over that length; sampled every 4 m in both the simulator and the game (Q5).
  Symmetric about the bow, so the mirror swaps each ray with its mirror image and the mirrored batches keep working.
- **The scripted opponents** run into land: `CircleHelm` does in the game too. A sloop stopped against a shore is a target that does not move; acceptable for training, and circles are drawn in water where they can.

### Forts in the simulator

- Static batteries on the brig's side, from the patch's fort list: the `Fort` rules (range, arc, a gun's own arc, one gun every 1.7 s, 10 s reload, aim at the target's aim point, the scatter), their balls through the simulator's ball code at the sloop.
  A fort is never a target in training (the sloop's guns would fire at it in the game; that is copied too, so the sloop spends volleys on it, as the player does).
- **Seeing the fort.** Proposed: the nearest fort that can fight within a range: its range, the sine and cosine of its bearing, and 1 when there is one (Q6). The brig might then learn to draw the player under a fort's guns; whether it does is a finding, not a requirement.

### The opponents

The player chases and keeps the brig on the beam; no training opponent does.
Proposed: a third kind of sloop in the mix, the station-keeper of `evaluate.py` as its helm (it steers for a point 60 m abeam of the brig), so the brig meets an enemy that comes for it (Q7).
Self-play (the sloop learning too) is the larger step and belongs to a later folder.

### The brig in the game

- `LearnedHelm` gains the rays and the fort, read the same way; the weights become `brig_helm_v3.json`.
- **Which ship**: the sailing brig, whose `CircleHelm` is replaced (Q1).
- **When it fights**: proposed, the circle until an enemy comes within an engage range or the brig is hit, then the learned helm; back to its circle when no enemy is within a leave range for some seconds (Q2). With the learned helm only, the brig comes for the player from the first second of every game, 160 m off.
- `docs/functional-specs.md` (the pirates' line, "In the game", "Next": "ships that choose where to sail and chase" is partly met) and `docs/systems/combat.md` ("Ships at sea", "The learned helm") change in the last phase.

### What the plan does not change

- The game's guns, balls, aim, damage, grounding and forts: the simulator copies them.
- Ship against ship contact in the simulator (Q9), the frigate and the giant, the enemy's type in the observation (Q10).
- The anchored brig and the giant.

## Decisions

Q1 to Q11 answered 2026-12-09, all as recommended. So:

- The sailing brig gets the learned helm; it keeps its circle while no enemy is near (engage at 150 m or when hit, back to the circle after 10 s with no enemy within 300 m).
- Terrain: the game's own `HeightAt` and `PierAt` exported on grids by a batch method beside `WorldSurvey`, the grids gitignored and regenerated from a committed seed list.
- The brig sees land through 8 rays to 120 m, and the nearest friendly fort within 240 m (4 inputs).
- Training adds the station-keeper sloop to `VARIED_DUEL`'s circles and straight sloops; the sloop only, as the enemy type.
- No phase for firing while turning; no ship contact in the simulator (the captures report the closest approach); only v3 in `Assets/Settings` once it is in the game.

## Phases

In [`tracking.md`](tracking.md):

1. Terrain in the simulator: the export from the game, the grid, grounding, starts on water, the rays; tests against the export's check points; throughput.
2. Forts in the simulator: from the export's list, the `Fort` rules; tests against `FortTests`' numbers; the fort in the observation.
3. Train v3: terrain, forts and the station-keeper in the mix; evaluated against v2 in open sea (it should not be worse there) and in the patches (groundings, sink rates); exported.
4. The helm in the game: `LearnedHelm` reads the rays and the fort, v3; EditMode tests on the export's checks; captures in the real terrain (by the start island, by the fixed settled island's fort, chasing toward an island) beside the simulator from the same start.
5. In `Game.unity`: the sailing brig on the learned helm as Q1 and Q2 say, its respawned copies too; `ShipsAtSeaTests`; the spec and `combat.md`; a `dev` APK for a fight on your phone.

## Open questions

- Q1: Which ship in `Game.unity` gets the learned helm?
  - a. The sailing brig: its `CircleHelm` is replaced (or kept for the idle circle, Q2); its respawned copies come back with it.
  - b. The brig at anchor: it gains a `ShipController` and the helm, the sailing brig stays on its circle.
  - c. A new third brig.
  - Recommended: a, because it is the ship the captures already put the helm on, and two hunting pirates at the start would be a different game.
  - ANS: as recommended (2026-12-09).
- Q2: When does the learned brig fight?
  - a. Always: it comes for the nearest enemy within 400 m, the player from the first second of a game (160 m off); with none it holds still.
  - b. On its circle until an enemy comes within an engage range (proposed 150 m) or it is hit, then the learned helm; back on its circle when no enemy has been within a leave range (proposed 300 m) for 10 s.
  - c. As b, and once it has engaged it hunts the player to any distance until one of them sinks.
  - Recommended: b, because the player then chooses the fight, as with the circling brig now, and a brig coming back to its circle does not chase the player into the archipelagos where the terrain is least like its training.
  - ANS: as recommended (2026-12-09).
- Q3: How does the simulator get the terrain?
  - a. A grid exported from the game's `HeightAt` and `PierAt` by a batch method beside `WorldSurvey`.
  - b. `WorldGenerator` ported to Python/JAX: any seed, any place, but a second copy of a few hundred lines of generator to keep in step.
  - c. Islands of its own (random ellipses): cheap, but not the game's shapes, shelves and piers.
  - Recommended: a, because the game keeps one height function and the simulator reads it, and the patches cover where the brig is met.
  - ANS: as recommended (2026-12-09).
- Q4: The exported grids: commit them or regenerate them?
  - a. Gitignored, regenerated from the committed seed list by the batch method (a Unity run of a minute or two), with a check of their check points before training.
  - b. Committed (about 16 MB at the proposed size), so training needs no Unity.
  - Recommended: a, because they are derived data and would grow the repo on each regeneration; the batch method is already the way `WorldSurvey` works.
  - ANS: as recommended (2026-12-09).
- Q5: How does the brig see the land?
  - a. 8 rays every 45 degrees from the bow, each the distance to ground shallower than its draft or a pier out to 120 m, sampled every 4 m.
  - b. 16 rays: finer, twice the cost in the game's helm (still about 500 `HeightAt` calls a decision).
  - c. A small grid of depths around the ship as inputs (for example 9 x 9): more input, and the dense network has to learn the geometry from it.
  - Recommended: a, because rays are the usual compact form, mirror cleanly, and keep the network dense (`22_rl_pirates/00_start.md` Q11); b if the captures show it grazing shores between rays.
  - ANS: as recommended (2026-12-09).
- Q6: Does the brig see forts?
  - a. Yes: the nearest fort that can fight within 240 m, its range, bearing sine and cosine, and a flag; so it can learn to fight under a fort's guns.
  - b. No: forts are in the simulator and fire at the sloop, but the brig is not told where they are.
  - Recommended: a, because a fort is an ally whose fire decides fights near villages, and four inputs are cheap; whether the brig uses them is a finding.
  - ANS: as recommended (2026-12-09).
- Q7: The opponents in training.
  - a. `VARIED_DUEL`'s circles and straight sloops, plus a share (proposed 0.4) of sloops steered by the station-keeper, which comes for the brig.
  - b. As now, circles and straight sloops only.
  - c. Self-play: the sloop learns too (two learners), now.
  - Recommended: a, because the player comes for the brig and no opponent does now, and the station-keeper is already written; c is the later folder's.
  - ANS: as recommended (2026-12-09).
- Q8: The firing-while-turning study from `22_rl_pirates/00_start.md` Q17.
  - a. No phase of its own: the captures in phase 4 are compared with the simulator from the same start, and a gap seen there is chased then.
  - b. A phase of volleys fired in hard swings over many starts, game against simulator, first.
  - Recommended: a, because after `25_aim_above_water` the volley in question lands 8 or 9 of 9 and the capture sits inside the simulator's spread.
  - ANS: as recommended (2026-12-09).
- Q9: Ship against ship contact and ramming in the simulator.
  - a. Not in this folder: the captures report how close the ships come and any contact; it is raised if the brig or the station-keeper sloop is seen sitting inside a hull.
  - b. In this folder, before the training: 2D boxes, the push-out, the mass split and the ram damage of `HullContact`.
  - Recommended: a, because the station-keeper holds 60 m and v1 came no closer than 56 m in its captures (v2 was not measured); b costs a phase and the player's rams are untested either way until a person plays it.
  - ANS: as recommended (2026-12-09).
- Q10: The player's ship type.
  The player sails the sloop; development builds can choose the brig, frigate or giant, and the brig only ever trained against sloops (the observation scales the enemy's speed by its type's top speed, so it runs, but untrained).
  - a. Train and judge against the sloop only; other types noted as untested in `combat.md`.
  - b. Add the brig as an opponent type and a one-hot of the enemy's type in the observation now; frigate and giant later.
  - Recommended: a, because the sloop is what every player meets, and the type is its own item on the fidelity list.
  - ANS: as recommended (2026-12-09).
- Q11: The older weights in the game.
  `brig_helm_v1.json` and `v2` are in `Assets/Settings`; v1 is used by nothing.
  - a. Only v3 in `Assets/Settings` once it is in the game; v1 and v2 stay in `Tools/sim/weights` for comparison.
  - b. Keep all three in the game's settings.
  - Recommended: a, because the game ships what it uses, and the simulator's folder is where comparisons run.
  - ANS: as recommended (2026-12-09).

### From phase 3's code (2026-12-20)

- Q12: The brig almost never fights near a fort in training.
  In the 2M-step smoke run of `TERRAIN_MIXED_DUEL`, the sloop was within a fort's range and arc in about 0.5 % of decisions, for every policy: the starts are drawn round the patch's centre, 400 m across, and a patch's 1 to 4 forts are usually farther off.
  So the 4 fort inputs (Q6) would stay at "none" almost all the time, and v3 could not learn anything about fighting under a fort's guns.
  In the game the sailing brig's circle is about 400 m from the fixed settled island's fort, so a chase may still lead there.
  - a. A fort share: a quarter of the land episodes start round a point 60 to 150 m out to sea in front of one of the patch's forts (drawn on a key of its own), the rest as now; the starts still checked on water. The same training time.
  - b. Train as is: forts in the world but rare, a finding for phase 4; the fort inputs mostly unused.
  - c. Drop the fort inputs from v3's observation (back to 22), forts still in the simulator.
  - Recommended: a, because Q6 chose to show the brig the fort so it can learn to use it, and that needs fights near forts to learn from; a quarter keeps most episodes like the game's.
  - ANS: a (given in chat as "Q1 a", read as Q12, the only open question).

### From phase 3's training (2026-12-20)

- Q13: v3 misses two of phase 3's "Done when" lines; what now?
  The details are in `03_train_v3.md`, "What the implementation found".
  Against v2, v3 is much stronger against the station-keeper (damage taken 0.004 against 0.150), grounds half as often, and takes about half the damage on the terrain mix.
  But it ties v2 on the terrain mix's return (1.822 against 1.821) instead of beating it, and on the open-sea varied duel it sinks fewer sloops (0.897 against 0.950), almost all of the gap against the sloop sailing straight away.
  The game's sloop today circles (`CircleHelm`), where v3 and v2 are level.
  - a. Accept v3 and go on to phase 4, recording the misses as findings; the in-game run in phase 5 judges it. Export seed 2 instead of seed 1: the same on terrain (1.820 against 1.822), better on the open sea (sunk 0.927 against 0.897).
  - b. One more training of 3 x 200M (about 40 min) with the mix moved towards the straight sailer, e.g. circles 0.4, straight 0.3, station-keeper 0.3, then compare again.
  - c. Accept v3 as exported (seed 1) and go on.
  - Recommended: a, because the game's sloops circle, where v3 matches v2, and v3 adds what v2 lacks (the station-keeper, the land); seed 2 is the better all-rounder of the two tied seeds.
  - ANS: a. Seed 2 was not saved by the run (train.py keeps only the exported seed), so it is retrained alone with the same settings and exported.
