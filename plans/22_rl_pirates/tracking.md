# implementation tracking

A headless simulator of the game's ships, guns and damage, written in JAX, good enough to train a learned captain on, and the first test of whether such a captain works in the game.
Analysis and decisions in [`00_start.md`](00_start.md); research in [`00.1_rl_since_2021.md`](00.1_rl_since_2021.md) and [`00.2_naval_enemy_ai.md`](00.2_naval_enemy_ai.md).

## Key decisions

- About 90% of the game is enough: cheap wins first, then the harder gaps ranked by what the game run shows (Q10).
- JAX on this box's GPU; C is the fallback if the step is slow (Q1).
- First version: sloop and brig, open sea, no ship contact, no forts, flying balls on a flat sea, 1/30 s physics, 10 decisions a second (Q2 to Q5).
- The code lives in `Tools/sim/`, run with `uv` (Q6).
- The judge is a policy trained in the simulator and run in the game against scripted sloops, not a trace-by-trace parity test (Q13).
- The network runs in C# by hand while it is dense layers only; anything more goes through the Inference Engine rather than re-implementing it (Q11).
- Terrain, forts and the brig in `Game.unity` go to [`23_learned_brig_in_game`](../23_learned_brig_in_game/00_start.md) after phase 5 (Q15).
- Broadsides lost into the waves at a damaged ship are a game bug, fixed in [`25_aim_above_water`](../25_aim_above_water/00_start.md) (Q18).

## Phases

| #  | Phase                    | Plan                                             | Status  |
| -- | ------------------------ | ------------------------------------------------ | ------- |
| 1  | The simulator core       | [`01_sim_core.md`](01_sim_core.md)               | done    |
| 2  | PPO smoke run on the helm | [`02_helm_smoke_run.md`](02_helm_smoke_run.md)  | done    |
| 3  | The policy in the game   | [`03_policy_in_game.md`](03_policy_in_game.md)   | done    |
| 4  | The fidelity review      | [`04_fidelity_review.md`](04_fidelity_review.md) | done    |
| 5  | Varied opponents         | [`05_varied_opponents.md`](05_varied_opponents.md) | done        |
| 6  | The lost volley          | [`06_lost_volley.md`](06_lost_volley.md)         | done        |

Status values: draft / planned / in progress / done / superseded / discarded.

## Log

Append-only. Newest at the bottom.

- 2026-12-03 : the two research reports written (`00.1`, `00.2`), committed on this branch in `16efa56`.
- 2026-12-05 : brainstorm of the simulator in `00_start.md`, from a read of `ShipController`, `Broadside`, `Cannonballs`, `ShipDamage`, `ShipMasts`, `HullContact`, `CircleHelm`, `Fort`, `WorldGenerator` and the `SO_*` assets. Found the yaw-rate error (assets 30, 20, 15, 9 °/s against the doc's 60); doc fixed in `99c2163`, the flight guide fixed and rebuilt outside the repo.
- 2026-12-05 : Q1 to Q9 answered as recommended. JAX check: jax 0.12.1 with CUDA 12 runs on the Quadro RTX 3000, a 4096 matmul in 0.033 s; about 3 GB of CUDA wheels in uv's cache.
- 2026-12-05 : Q10 from the user, 90% is enough: the Unity parity harness dropped, contact, terrain and forts moved to the fidelity review; phases 1 to 4 written, 3 and 4 as drafts until Q11 to Q13 are answered.
- 2026-12-05 : Q11 to Q13 folded in: hand-written forward pass with a limit (more than dense layers means the library), no build question (only `dev` exists), captures against one or more scripted sloops instead of a phone fight. Phase 3 planned.
- 2026-12-05 : phase 1 review against the code before starting: the plan's numbers match the assets; no changes.
- 2026-12-05 : phase 1 done, `Tools/sim/` in `5128a0d`. `uv run pytest` 25 passed (37 s). Bench on the Quadro RTX 3000, jit: 1 env 2.5k decisions/s, 256 envs 0.44M to 0.56M, 4096 envs 1.31M decisions/s (3.9M physics steps/s); compile about 4 s; no jit 0.4 decisions/s.
  Hit rate against range, one brig volley at a sloop, 4096 volleys per case (still, straight, turning): 10-20 m 0.82/0.77/0.76, 20-30 0.92/0.90/0.89, 40-50 0.96/0.94/0.93, 60-70 0.97/0.94/0.92, 80-90 0.97/0.92/0.87. High at every range, as the game's own scatter formula gives; see "What the implementation found" in `01_sim_core.md`.
- 2026-12-05 : phase 2 review against `Tools/sim/`: the observation keeps only the broadsides (the brig has no chasers); libraries named per Q11 (optax, PureJaxRL's PPO file adapted, networks in plain JAX); a time budget and a 1024-episode evaluation added; `reset` gets the random starts.
- 2026-12-05 : phase 2 done in `9b08ec9`: PPO (PureJaxRL's file adapted, optax), 2048 envs x 16 steps, gamma 0.995, 200M env steps per seed, 3 seeds in about 15 minutes. Eval over 1024 starts, return / sloop sunk / brig sunk: random 0.36 / 21% / 0.7%, hold still 0.34 / 21% / 0.3%, station-keeper -0.04 / 44% / 41%, PPO 1.90 / 100% / 0%. Overlap 0 to 0.2%. Curve looked at; seed 2 dipped to random between 3M and 10M and recovered. Exported seed 1 to `Tools/sim/weights/brig_helm_v1.json`; `uv run pytest` 40 passed.
- 2026-12-06 : phase 3 review raised Q14 (where the learned brig sails); answered a, for now: capture tests only, `Game.unity` unchanged.
- 2026-12-06 : phase 3 done: `LearnedHelm` and `MlpPolicy` in `6e70070`, the fixes (JsonUtility-friendly export, citations) with this log line. Gates: spec PASS, compile 0 errors 0 warnings, EditMode 376/376, PlayMode 37/37; `uv run pytest` 40 passed. Captures against one and two circling sloops looked at: sloop sunk at 17.2 s in the game and 17.3 s in the simulator from the same start, 17 hits dealt, 0 taken in both; two sloops, 34 dealt, 0 taken. No APK (no scene or build change).
- 2026-12-06 : phase 4: the ranked list written in `04_fidelity_review.md` (the opponents first, then terrain); Q15 raised for the next investment.
- 2026-12-06 : Q15 answered b with forts: phase 4 done; phase 5 (varied opponents) written and started; terrain, forts and `Game.unity` to a new folder.
- 2026-12-06 : spun off `23_learned_brig_in_game` (draft) for terrain, forts and the brig in `Game.unity`; number 23 confirmed by the user.
- 2026-12-06 : phase 5 first run in `51e5b4c`: varied starts, v2 trained and captured; every seed keeps to one battery, v2 worse than v1 on phase 2's starts; two done-when fail. Q16 raised; phase stays in progress.
- 2026-12-06 : Q16 answered b. Mirrored batches in `249c96e`: the first form (log-prob recomputed) went NaN, the original log-prob plus dual-clip 3 trained; 3 seeds of 200M all use both batteries, seed 0 is the new `brig_helm_v2.json` (1.922 on phase 2's starts, 1.797 on the varied ones, against v1's 1.908 and 1.605). Gates green, no test changed. Captures: port battery against both circles; the game loses the port-circle fight (16 dealt, 27 taken) that the simulator wins in 100 of 100 streams, after a 1-of-9 volley fired in a hard swing. Phase 5 done; Q17 raised on that volley and what comes next.
- 2026-12-06 : Q17 answered c: phase 6 replays the port-circle capture's 1-of-9 volley; the wider study of firing while turning noted in `23_learned_brig_in_game`.
- 2026-12-06 : phase 6 done: the 1-of-9 volley is a gap, not chance (0 of 1000 simulator streams). Damaged hulls settle and heave into the game's waves, the guns aim at the sunken hull and the balls hit a wave crest; the simulator has a flat sea and the hull on the waterline. The capture is not deterministic (the volley gave 1 to 8 hits over five runs). Ball log capture in `9968c69`. Q18 raised: the game's aim, and the sea in the simulator.
- 2026-12-06 : Q18 answered a: the aim fix spun off as `25_aim_above_water` (draft). All six phases done; folder closed.
