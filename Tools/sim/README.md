# sim

A headless simulator of the game's ships, guns and damage, in JAX, for training learned captains.
It copies the rules of the C# under `ArtificialPirate/Assets/Scripts/Gameplay/` to about 90%, and reads the numbers from the `SO_Ship_*` and `SO_Gunnery` assets at import.

## What it has

- Sloop and brig; movement, batteries, volleys, aim, lead and scatter, balls against hull boxes, damage, masts, sinking.
- `CircleHelm` for the ships that do not learn, either way round, or sailing straight on; and a station-keeper, a helm the game does not have, that comes for the brig and sails abeam of it.
- The game's ground, exported from real worlds: grounding as `HullContact` does it, starts on water, and land rays in the observation; balls end at the ground.
- The forts of those patches, firing as `Fort` does at the ships of the other side, targets for those ships' guns, and the nearest in the brig's observation.
- No ship contact, a flat sea.
- PPO for one learner, with the environment and the update in one compiled function, and the export of its policy for the game.

## Layout

- `sim/types.py`: the type and gunnery tables, read from the assets.
- `sim/state.py`: the state, a struct of arrays; the step of 1/30 s.
- `sim/movement.py`, `sim/guns.py`, `sim/balls.py`, `sim/damage.py`: one file per part of the game.
- `sim/helms.py`: `CircleHelm`, and the station-keeper (`helms.station`), which any ship can sail; `sail` picks each ship's.
- `sim/forts.py`: `Fort.Tick` for the fort slots of an environment, and the forts of a patch.
- `sim/terrain.py`: the exported ground read as a grid, grounding on it, the land rays.
- `sim/env.py`: the physics step, and `PirateEnv`, an environment with JaxMARL's interface, 3 physics steps per decision: random starts from a `Scenario`, the observation, the reward.
- `sim/ppo.py`: PPO adapted from PureJaxRL's `ppo_continuous_action.py`; the networks as plain dicts of arrays.
- `sim/evaluate.py`: whole episodes under a fixed policy, with the hits from each broadside, how the enemy sailed, the groundings, the forts' reach and the closest approach; the baselines (random, holding still, a station-keeper).
- `sim/export.py`: the trained actor as JSON, and a numpy forward pass of it.
- `sim/parity.py`: writes `fixtures/helm_parity.json`, hand-placed ships and forts on an exported patch with the observation `observe_ship` gives, which the C# helm's `LearnedHelmTests` checks against.
- `fixtures/`: that fixture, committed.
- `weights/`: exported policies.
- `tests/`: tests against numbers worked out by hand from the C#.
- `bench.py`: steps per second for 1, 256 and 4096 environments of the varied duel, on the open sea and on terrain (with its forts).
- `terrain/`: the export's patches, gitignored (see "The terrain").
- `hit_rate.py`: the hit rate against range, as a PNG.
- `replay.py`: a capture's `start.json` (written by `LearnedHelmCaptureTests`) replayed over random streams, with the capture's counts: sinking times, hits, groundings, closest approach.
- `train.py`: trains several seeds on one scenario, evaluates them beside the baselines and earlier exports on the varied sloops, the terrain mix and the station-keeper alone, plots the learning curves, exports the best.

## Running

From this folder:

    uv run pytest -q
    uv run python bench.py
    uv run python hit_rate.py [OUT.png]
    uv run python train.py [--steps N] [--seeds 0 1 2] [--scenario terrain|varied|duel|station] [--mirror] [--dual-clip C] [--out DIR] [--weights FILE] [--compare FILE ...] [--no-export]

The first `uv run` installs JAX with CUDA 12, about 3 GB.
`JAX_PLATFORMS=cpu` runs on the CPU.

## The duel

A brig that learns against a sloop that does not. The `Scenario` sets how the sloop sails, drawn per environment at reset and kept in the state (`EnvState.circle`):

- `DUEL`, `PirateEnv()`: the sloop sails a circle (`CircleHelm`) of a radius of 45 to 90 m, at throttle 0.5, turning to starboard. `brig_helm_v1` was trained on it.
- `VARIED_DUEL`, `PirateEnv(VARIED_DUEL)`: the circle turns to starboard or to port at even odds, its radius 30 to 120 m, the throttle 0.3 to 1.0; and with a chance of 0.3 the sloop sails straight on instead, its heading and throttle held, the rudder amidships. `brig_helm_v2` was trained on it, with `--mirror --dual-clip 3`.
- `TERRAIN_DUEL`, `PirateEnv(TERRAIN_DUEL)`: `VARIED_DUEL` on the game's ground (`Scenario.terrain`), a patch drawn per environment at reset, the circles' centres within 400 m of the patch's centre (`Scenario.centre_m`) so the starts reach the islands; the patch's forts stand there and fire at the sloop. See "The terrain" and "The forts".
- `MIXED_DUEL`: `VARIED_DUEL` with a third kind of sloop, the station-keeper (`Scenario.station_share`): circles 0.4, straight on 0.2, station-keeper 0.4.
  The station-keeper starts as the others do, on its circle and heading along it, then steers for the point 60 m abeam of the brig, on the side of it the sloop is on, at full throttle until 30 m from that point and from there down to 0.2 (`helms.station`, as `evaluate.station_keeper` always sailed for the learner); it fires as any sloop does.
  Like `CircleHelm` it does not steer round land.
  `STATION_DUEL`: the station-keeper alone, in open sea.
- `TERRAIN_MIXED_DUEL`: `MIXED_DUEL` on the terrain as `TERRAIN_DUEL`, and the one `brig_helm_v3` trains on (`--scenario terrain`).
  Its patch is drawn uniformly over the export, so half the episodes are on the origin patches and half on the others; with the chance 0.2 (`Scenario.open_sea_share`) the episode is on patch -1 instead, the open sea of the same terrain: no ground, no forts, the circles' centres round the origin, so one compiled environment holds both.
  With the chance 0.25 (`Scenario.fort_share`) an episode on a patch with forts starts in front of one instead: the circles centred 60 to 150 m from a fort of the patch, within its arc (`FORT_START_M`), drawn on `fold_in(key, 6)`, so the brig fights near forts often enough to learn from it.

The rest is the same in all:

- Starts: the sloop's circle has a centre within `centre_m` (100 m on the open sea) of the origin on each axis; the sloop is at a random place on it, heading along it (a straight sloop starts there, on that heading). The brig is 100 to 200 m from the sloop, on a random bearing and heading.
- Action: throttle and steering, each in [-1, 1], held for one decision of 0.1 s (3 physics steps).
- Reward per decision: the health the sloop lost less the health the brig lost (each 0 to 1), plus 1 when the sloop starts to sink and less 1 when the brig does.
- An episode ends when either starts to sink, or after 1200 decisions (120 s).
- `infos["overlap"]`: whether the two hulls' boxes overlap after the step, by the separating axis test on the boxes on the water (exact for two rectangles). Ships pass through each other in the simulator; this measures how often.

## The terrain

The game's ground comes from the game: an editor method samples `WorldGenerator.HeightAt` and `PierAt` of real worlds on a grid, and the simulator reads the grid, so the game keeps the one height function.
Export it into `terrain/` (gitignored, regenerated from the seed list in `Game.Editor.TerrainExport`) with the headless command of `docs/headless-unity.md`, from the repo's root:

    -executeMethod Game.Editor.TerrainExport.ExportFromCommandLine -terrainOut Tools/sim/terrain [-terrainSeeds 1,2,...]

Per seed two patches, `origin` (centred on the start: the start clearing, the start island, the fixed settled island and its fort) and `away` (centred on a drawn point of water with land in the patch), each three files named `<seed>_<kind>`:

- `.json`: `seed`, `kind`, `centreX`, `centreZ`, `size` (2000 m), `spacing` (4 m), `samples` (501), `seabed` (-20 m); the forts in the patch as `{x, z, facingDeg}`; 512 `checks` `{x, z, height, pier}`, the game's `HeightAt` and `PierAt` at points off the grid.
- `.heights`: 501 x 501 float32, little-endian, row-major `[iz][ix]`; sample (ix, iz) at (`centreX - 1000 + 4 ix`, `centreZ - 1000 + 4 iz`).
- `.piers`: the same grid, a byte per sample, 1 on a pier.

`sim.terrain.load()` reads every patch into one `Terrain` of device arrays, the forts padded per patch with a mask (`sim/forts.py` takes them from there); a missing folder raises `TerrainNotFound`, naming the command.
The height is bilinear between the samples, the pier the nearest sample's; off a patch, and on patch -1 (the open sea: `EnvState.patch` of `DUEL` and `VARIED_DUEL`, and of the open-sea share of `TERRAIN_MIXED_DUEL`), the seabed and no pier.
`tests/test_terrain.py` checks the grid against the check points of every exported patch: the same aground verdict as `HeightAt` for the brig's and the sloop's drafts, and the same pier verdict, at 99% of the points or more; it is skipped while `terrain/` is missing.

- Grounding, after each move, as `ShipController.Tick` and `HullContact.RunAground`: a ship moving at 1e-4 m/s or more tests the end of its hull leading along its velocity, `HalfLength` from its origin (the stern going astern).
  Where the ground there is shallower than its draft, or on a pier, it goes back to where it was before the step, keeping the turn, and stops.
  The blow at speed v takes `(v^2 - h^2) / s^2` of the health when v > h (`HarmlessSpeed` 1.5, `SinkingSpeed` 14, from the assets), not divided by the hull's strength, with a mast draw as a ball's hit.
  Every ship grounds, the sloop too: `CircleHelm` does not steer round land.
  `SimState.groundings` counts the steps each ship ran aground, `SimState.ground_damage` the health each lost to those blows.
- Starts on water: 16 starts drawn per environment, the first kept where the sloop's place and 16 points round its circle, and the brig's origin and its hull's four corners, are deeper than the ship's draft plus 2 m and off the piers; the first of all if none is, flagged in `infos["no_water_start"]`.
- The land rays: see the observation below.
- Balls end at the ground, as `Cannonballs.StrikeGround` does, after the hulls and the forts' boxes and before the water: a ball over land (the patch's height above 0) that is not above that height is gone.
  The open-sea scenarios have no ground, so none ends there.

## The forts

A terrain scenario stands the patch's forts in `SimState.forts`, 4 slots (`N_FORTS`) per environment, masked: the export's patches hold 1 to 4 (`forts.TooManyForts` for more).
Each fort stands at y 0, its `facingDeg` the yaw (clockwise from north), whole and loaded at reset.
Every fort fights on the brig's side (`FORT_SIDE`, side 0 in every scenario): it fires at the other side and the brig never targets one.
Its numbers are read at import from `SO_Fort.asset` (`types.FORT`), the box from `PF_Fort.prefab`'s `BoxCollider` (31.2 x 10.2 x 28 m, centre (0, 5.1, -14) in the fort's space).

- `forts.tick`, as `Fort.Tick`: every 0.25 s the nearest afloat ship of another side within 120 m of its root and within 90 degrees either side of its facing; the target is dropped at once when it sinks or leaves the arc.
  While it has a target it fires, every `GunGap` (1.7 s), the next loaded gun after the last one fired (left to right) whose own arc holds the target, seen from its mouth; that gun reloads for 10 s.
  A gun bears 45 degrees either side of its rest direction: the line from (0, -15.6) in the fort's space, the centre of the front's arc, out through its mouth, which is -75, -45, -15, 15, 45, 75 degrees off the facing, gun 0 on the left.
  A ship dead ahead is fired at by guns 2 and 3 only, one 50 degrees to starboard by 3, 4 and 5.
  A shot is aimed at the ship's aim point (the ships' own, led), held within the gun's arc, and scattered up to 2.5 degrees at the fort's full range 120 m (not the ships' 90 m); at most one gun fires in a step.
  The mouth is at rest: the game turns the barrel toward the target, which moves the mouth by a metre or so, and the sim does not.
- Its balls go through `balls.launch` like a ship's, with the firer the ships' count plus the fort's slot, and ball damage 0.06.
- A fort is a target: a ship's `guns.look` takes the nearest target of another side among the ships and the afloat forts, measured to the fort's root, within the ship's range (90 m) and the battery's arc; a silenced fort is none.
  The ball is aimed at `Fort.AimPoint`: across the box's width (`AimAlongLength` of the half width, 15.6 m, off the middle) at 5 m, 14 m inland of the root; a fort does not move, so no lead.
- A ball strikes a fort's box (the same slab test as a hull's; a fort that is there is solid even silenced) for the firer's damage over 2.4 off a health of 1, and the fort is silenced at 0 (`forts.take_hits`).
  A fort's own balls pass through its box.
  A hit on a fort is not a ship's hit (`SimState.hits` counts balls that struck a ship); the health a ship loses to a fort counts in the reward as any damage to the enemy does.
- The random draws of the forts take `fold_in(key, 3)` (the grounding's take 2), so the open-sea scenarios keep their stream: they are bit-identical to before the forts, from fixed keys.
- The observation: after the land rays, the nearest fort of the own side that can fight within 240 m of the ship's origin: range over 240 m, the sine and cosine of its bearing off the bow, and 1; with none, range 1 and the rest 0.

## The evaluation

`train.py` plays the same 1024 starts for every policy (the baselines, the exports of `--compare`, each seed's deterministic policy) on three scenarios: the varied sloops in open sea (`VARIED_DUEL`, v2's own), the terrain mix (`TERRAIN_MIXED_DUEL`) and the station-keeper alone (`STATION_DUEL`); and on the training scenario when it is none of those.
`v1` and `v2` read the first 14 numbers of the observation, the land rays and the fort left out.
A row of the table, from `evaluate.summary`:

- `return`, `sloop sunk`, `brig sunk`, `dealt` and `taken` (the health each lost), `overlap` (share of decisions the hulls' boxes overlapped).
- `brig aground` and `sloop aground`: the physics steps (30 a second) per episode a ship ran aground, `SimState.groundings`; a ship pressed on the shore counts every step.
  `brig ground loss` and `sloop ground loss`: the health per episode each lost to those blows, `SimState.ground_damage`.
  `summary` also has `own_grounded` and `enemy_grounded` in `eval.json`, the share of episodes with at least one grounding.
- `fort share`: the share of all decisions the sloop was within the range and arc of a fort that can fight (`forts.ranges_and_arcs`; a silenced fort does not count), 0 in open sea.
- `closest m`: the mean over the episodes of the least distance between the two ships' origins.
- `starboard hits` and `port hits`: each broadside's share of the brig's hits; `throttle gap` and `steering gap`: the symmetry gap (see "Mirrored batches").

Under each learned policy's table come the same rows by how the sloop sails (a circle to starboard, to port, straight, station-keeper), and on the terrain mix by where (the open sea, the land patches), for the groups with episodes.
`eval.json` in the output folder holds every number.

## Mirrored batches

The game is left-right symmetric, but a policy trained on one rollout can lock onto one broadside.
`train.py --mirror` (`Config.mirror`) appends to every update's batch the mirror image of its rollout: each observation and action mirrored (`env.mirror_observation`, `ppo.mirror_action`), the same rewards, advantages and value targets, the values recomputed at the mirrored observations by the parameters that made the rollout.
The log-prob is the original sample's: the mirrored action was drawn by the mirror image of the acting policy with that density, so the ratio is the true importance weight.
Recomputed at the mirrored observation instead, it starts at 1 whatever the policy's asymmetry, and training collapsed to NaN once the std was small.
Mirrored samples the policy disagrees with can still give a large ratio on a negative advantage, which PPO's clip does not bound; `--dual-clip 3` (`Config.dual_clip`, dual-clip PPO) caps that term at 3 times the advantage.
Train mirrored runs with both flags: with the mirror alone the return fell over training.
The batch doubles and each minibatch doubles with it; the return and episode metrics count only the real rollout.
The mirror of an observation negates the steering and the sines of the enemy's bearing and heading and of the fort's bearing, swaps the starboard and port reloads and firing flags, and swaps each land ray k with ray (8 - k) mod 8 (the bow's and the stern's stay); of an action, it negates the steering.
`tests/test_mirror.py` checks that the observation of a mirrored state (x and yaw negated, the batteries swapped) is the mirror of the observation, on the open sea and on a terrain mirrored in x.

The tables of `train.py` give each learned policy's symmetry gap per action component: the mean over every decision of the evaluation of |policy(mirror(obs)) - mirror(policy(obs))|, on the squashed actions.
A policy that fights equally well from both sides has a gap near 0; the baselines have none.

## The exported policy

`weights/brig_helm_v2.json` is the trained brig's actor, the one the game uses: a function from the observation to the throttle and steering, run every 0.1 s.
`weights/brig_helm_v1.json`, trained against the sloop circling to starboard only, is kept for comparison; both have the format below.
Both read the first 14 numbers of the observation, all it had then; the land rays and the fort came after them.

Fields:

- `observation`: the inputs in order, each `{name, scale}`; the network's input is the raw value divided by `scale`.
- `layer_sizes`: `[inputs, 64, 64, 2]`, `inputs` the length of `observation`: 14 in v1 and v2, 22 with the land rays, 26 from the fort on.
- `layers`: per layer `inputs`, `outputs`, `weights` and `biases`; `weights` is flat, row-major [in][out] (`weights[i * outputs + o]`), and a layer is `y = x W + b`.
  Unity's `JsonUtility` reads the file, so it has no nested arrays.
- `activation`: `tanh`, after every layer but the last.
- `action_squash`: `tanh`, on the last layer's output; `actions` names the two outputs, throttle then steering.
- `decision_seconds`: 0.1, the time each action is held.
- `trained`: the seed, the environment steps, the scenario trained on (v2 on), the evaluation return on it, and (v2 on) the `mirror` and `dual_clip` settings.
- `checks`: 100 objects `{observation, action}`, an observation met by the trained policy and its action on it; a reimplementation should match them to 1e-5.

The observation, from the brig's own frame; the enemy is the nearest ship of the other side, afloat ones first.
Angles are clockwise from above, as Unity's yaw: a bearing with a positive sine is to starboard.

| # | name | raw value | scale |
| - | ---- | --------- | ----- |
| 0 | `speed` | own speed, m/s (negative astern) | own type's max speed, 7 |
| 1 | `steering` | own smoothed steering, `ShipController._smoothedSteering` | 1 |
| 2 | `health` | own health, 0 to 1 | 1 |
| 3 | `starboard_reload` | starboard battery's timer, s, floored at 0 | reload, 5 |
| 4 | `starboard_firing` | 1 while the starboard battery fires a volley, else 0 | 1 |
| 5 | `port_reload` | as 3, port | 5 |
| 6 | `port_firing` | as 4, port | 1 |
| 7 | `enemy_range` | flat distance between the two ships' origins, m | gun range, 90 |
| 8 | `enemy_bearing_sin` | sine of the enemy's bearing off the bow, `atan2(dx, dz) - yaw` | 1 |
| 9 | `enemy_bearing_cos` | its cosine | 1 |
| 10 | `enemy_heading_sin` | sine of the enemy's yaw less ours | 1 |
| 11 | `enemy_heading_cos` | its cosine | 1 |
| 12 | `enemy_speed` | enemy speed, m/s | enemy type's max speed, 8 |
| 13 | `enemy_health` | enemy health, 0 to 1 | 1 |

| 14 | `land_0` | distance to the first ground shallower than the own draft, or a pier, along the bow, over 120 m; 1 when none is within 120 m | 1 |
| 15 | `land_1` | as 14, 45 degrees to starboard of the bow | 1 |
| 16 | `land_2` | as 14, 90 degrees to starboard | 1 |
| 17 | `land_3` | as 14, 135 degrees to starboard | 1 |
| 18 | `land_4` | as 14, astern | 1 |
| 19 | `land_5` | as 14, 135 degrees to port | 1 |
| 20 | `land_6` | as 14, 90 degrees to port | 1 |
| 21 | `land_7` | as 14, 45 degrees to port | 1 |

Each ray samples the ground every 4 m from 4 m to 120 m out from the ship's origin, and stops at the first sample that is aground for the ship's own draft (the test of grounding); on the open sea every ray is 1.

| # | name | raw value | scale |
| - | ---- | --------- | ----- |
| 22 | `fort_range` | flat distance to the nearest fort of the own side that can fight (there, not silenced) within 240 m, to its root, m; 240 when none | 240 |
| 23 | `fort_bearing_sin` | sine of its bearing off the bow, `atan2(dx, dz) - yaw`; 0 when none | 1 |
| 24 | `fort_bearing_cos` | its cosine; 0 when none | 1 |
| 25 | `fort_seen` | 1 when there is one, else 0 | 1 |

An export reads the first `inputs` numbers of this list: `train.py --compare` feeds v1 and v2 the first 14 (`export.observation_length`), and a reimplementation can do the same.

The deterministic action is `tanh(mean)`; the noise of training is not exported.
`tests/test_export.py` checks a numpy forward pass of each file against its `checks`.
