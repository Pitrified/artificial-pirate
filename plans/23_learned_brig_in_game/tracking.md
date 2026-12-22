# implementation tracking

The learned brig captain from `22_rl_pirates` goes into `Game.unity` against the player.
First the simulator gains the game's terrain, grounding and forts and a sloop that comes for the brig, the brig is retrained on them (v3), checked in the game beside the simulator, and then put on the sailing brig.
Analysis and decisions in [`00_start.md`](00_start.md).

## Key decisions

- The simulator reads the game's ground: `HeightAt` and `PierAt` exported on grids by a batch method beside `WorldSurvey`, regenerated from a committed seed list, the grids gitignored (`00_start.md` Q3 a, Q4 a).
- The brig sees land through 8 rays to 120 m and the nearest friendly fort within 240 m (Q5 a, Q6 a).
- Training: `VARIED_DUEL`'s sloops plus the station-keeper sloop that comes for the brig; the sloop is the only enemy type (Q7 a, Q10 a).
- No firing-while-turning phase, no ship contact in the simulator; the captures compare with the simulator and report the closest approach (Q8 a, Q9 a).
- In the game: the sailing brig, on its circle until an enemy comes within 150 m or it is hit, back after 10 s with no enemy within 300 m; only v3 in `Assets/Settings` (Q1 a, Q2 b, Q11 a).

## Phases

| #  | Phase                          | Plan                                          | Status |
| -- | ------------------------------ | --------------------------------------------- | ------ |
| 1  | Terrain in the simulator       | [`01_terrain.md`](01_terrain.md)              | done |
| 2  | Forts in the simulator         | [`02_forts.md`](02_forts.md)                  | done |
| 3  | Train v3                       | [`03_train_v3.md`](03_train_v3.md)            | done        |
| 4  | The helm in the game           | [`04_helm_in_game.md`](04_helm_in_game.md)    | done        |
| 5  | The brig in `Game.unity`       | [`05_in_game_scene.md`](05_in_game_scene.md)  | done        |

Status values: draft / planned / in progress / done / superseded / discarded.

## Log

Append-only. Newest at the bottom.

- 2026-12-07 : picked up on `feat/23_learned_brig_in_game`; read the pirates in `Game.unity`, `LearnedHelm`, `HullContact`, `Fort`, the world generator and the simulator; analysis and Q1 to Q11 in `00_start.md`.
- 2026-12-09 : Q1 to Q11 answered, all as recommended, and folded in; five phases planned.
- 2026-12-20 : phase 1 done - `TerrainExport` writes 16 seeds x 2 patches; the simulator grounds on them as the game does, starts on water, and sees 8 land rays (22 inputs, v1 and v2 read the first 14); pytest 126 passed, the check against the export included; GPU bench 463k env steps/s on terrain at 4096 envs against 1.25M on open sea; gates all pass (EditMode 390, PlayMode 40).
- 2026-12-20 : phase 2 review - claims checked against `Fort.cs`, `SO_Fort.asset`, `PF_Fort` and `fort.py`: the plan left out the guns' rest bearings (barrels, radial at -75 to 75 degrees) and the fort's aim point, and the simulator's balls never end at the ground as `Cannonballs.StrikeGround` does (missed in phase 1, matters for forts on the shore); all three added to `02_forts.md`. Fort slots 4 confirmed (patches hold 1 to 4), reward needs no change.
- 2026-12-20 : phase 2 done - forts from the export fight on the brig's side as `Fort.Tick` does, ships fire at them, balls end at the ground on terrain; observation 26 inputs (nearest own fort within 240 m); pytest 195 passed; open sea bit-identical; bench 424k env steps/s on terrain with forts at 4096 envs.
- 2026-12-20 : phase 3 review - `station_keeper` is in `evaluate.py` as the learner's baseline; the open-sea share fits as patch `NO_PATCH` (seabed everywhere, no forts); old exports read their first 14 inputs; the circle starts are already checked on water (phase 1), the straight sailers and the station-keeper do not avoid land, as the game's helms do not. Training cost estimated at about 20 minutes a seed (v2 took 7, terrain steps about 3 times slower). No change to the plan.
- 2026-12-20 : phase 3 code in `eeb445b` (station-keeper helm, `TERRAIN_MIXED_DUEL`, evaluation metrics; pytest 212, open sea bit-identical). The smoke run showed the sloop under a fort in 0.5 % of decisions; Q12 raised in `00_start.md` before the 3 x 200M training.
- 2026-12-20 : Q12 answered a; fort share in `a23d9fb`: a quarter of land episodes start 60 to 150 m in front of a fort, within its arc, on `fold_in(key, 6)`. On the export the sloop starts in a fort's reach in 41 % of fort starts (0.9 % of others); 0.35 % of fort starts found no water start. pytest 214, reference bit-identical. Training 3 x 200M started.
- 2026-12-20 : v3 trained (3 x 200M, about 12 min a seed). Seeds 1 and 2 settled, seed 0 went passive. v3 beats v2 against the station-keeper and grounds half as often, ties it on the terrain mix and trails it on the open-sea varied duel (the straight sailer); two "Done when" lines missed. Findings in `03_train_v3.md`, Q13 raised; the export stays uncommitted until the answer.
- 2026-12-20 : phase 3 done - Q13 a: v3 accepted with its misses (open-sea varied duel behind v2, terrain mix a tie), seed 2 exported after a retrain that repeated the first run exactly. Phase 4 review: its claims hold (`HullContact.UseGround`, the `Fort` layer, `Fort.Side`; v1/v2 weights referenced only by the two helm tests); no C# station-keeper helm for the captures, since the game's sloops circle and the simulator covers it.
- 2026-12-21 : phase 4 done - `cf31506` the helm observes the 26 inputs (parity with the simulator, 9 cases, 2.4e-7), v3 replaces v1 and v2 in `Assets/Settings`; `a7a0c0f` captures by the start island, the fort and a chase to land, each replayed in the simulator by `replay.py`: every game number within the simulator's range over 20 streams, the brig never grounds. Gates: compile 0/0, EditMode 393/393, PlayMode 43/43; pytest 230.
- 2026-12-21 : phase 5 review - `ShipDamage.Damaged` cannot tell a ball from a ram or a grounding, so a hit engages only with an enemy within the search radius (an engaged helm with no enemy would stop the ship); the scene edit as a one-off editor method deleted before the commit. Otherwise the plan holds.
- 2026-12-21 : phase 5 code in `5385023` (the switch in `LearnedHelm`, the scene's SailingBrig template, spec and combat.md; gates: compile 0/0, EditMode 402/402, PlayMode 45/45); `dev` APK built from it (84.8 MB). Waiting for the fight on the phone.
- 2026-12-22 : phase 5 done - the user's fight on the phone: sailing a brig, sunk by the learned brig in 12.5 s from the first hit, 27 hits against 16; 60 fps held. The return to the circle and a fight close to a shore were not seen on the phone. All phases done; the branch waits for the merge.
