---
status: done
priority: 0
description: |
  Learned pirate captains. The first piece is a headless simulator of the game's ships, guns and damage,
  in JAX or C, fast enough to train with PPO and MAPPO, and checked against the game's own code.
comment: |
  Research behind it: 00.1_rl_since_2021.md and 00.2_naval_enemy_ai.md (2026-12-03).
---

# RL pirates: the simulator

## The note

From the user, 2026-12-05: "Plan the simulator in Jax/c in the meantime, brainstorm that."

The research reports name a fast vectorised re-implementation of the game as the largest practical gain for training (`00.1_rl_since_2021.md`, "Option B"), and warn that its cost is writing it and keeping it faithful (`00.2_naval_enemy_ai.md`, "Cost and ceiling").
This file is the brainstorm for that simulator only.
Training, the reward, the observation, export to the phone and the hybrid design (scripted layer above a learned helm) come after it and are not planned here.

## What the game does today, read from the code

Read on 2026-12-05 from `Assets/Scripts/Gameplay` and the `SO_*` assets in `Assets/Settings`.
These are the rules the simulator has to copy.

### Movement, `ShipController.Tick`

- Input `SetInput(throttle, steering)`, each clamped to [-1, 1].
- Target speed: `MaxSpeed * SpeedFactor * throttle` ahead, `* ReverseFactor (0.3)` astern.
  Speed moves toward it by `Acceleration * dt` (`MoveTowards`).
- Steering is smoothed: `s = Lerp(s, input, SteeringResponseLerp * dt)` with a rate of 6 per second, so it depends on the frame time.
- Position moves along the bow by `speed * dt`, then the ship yaws by `YawRateDeg * s * dt`.
  **The turn does not depend on speed**: a stopped ship turns on the spot.
- Then hull contact (ships) and grounding (terrain, piers), below.
- A sinking ship gets zero input.

Per type, from the assets (the `SO_ShipType` defaults of 8 m/s, 4 m/s² and 60°/s are overridden by every asset):

| Type | Half length, beam (m) | Draft, freeboard (m) | Max speed (m/s) | Accel (m/s²) | Yaw (°/s) | Hull strength |
| ---- | --------------------- | -------------------- | --------------- | ------------ | --------- | ------------- |
| sloop | 10.15, 3.1 | 2.4, 2.5 | 8 | 4 | 30 | 1 |
| brig | 16.85, 4.9 | 3.4, 3 | 7 | 2 | 20 | 1.6 |
| frigate | 22.1, 5.6 | 5.4, 5 | 7.5 | 1.6 | 15 | 2.4 |
| giant | 41.6, 7.75 | 7, 10 | 6.5 | 1 | 9 | 4 |

All types: reverse 0.3, harmless ram speed 1.5 m/s, sinking ram speed 14 m/s, damaged speed floor 0.6, sinking 8 s, ball damage 0.06.

### Guns, `Broadside`

- Every 0.25 s (`LookSeconds`) each battery picks the nearest enemy that can fight within 90 m and within its arc: 20° either side of the beam, 30° of dead ahead or astern for chasers.
  Distance and arc are measured between ship origins, flat.
- A battery whose reload timer is out and has a target starts a volley: one gun per row every 0.12 s, then a 5 s reload.
  The volley stops early when the target leaves the arc or stops fighting.
  Gun counts and rows come from the type's muzzle list (`SO_ShipType.Gun`).
- Each shot: an aim point on the target's centreline at half freeboard, scattered along its length by up to 0.6 of the half length;
  a lead solved in 3 iterations on the target's velocity (finite difference of its position, so it includes ram drift), on the flat arc of a 60 m/s ball under gravity;
  the direction clamped into the arc; then scattered in yaw and pitch by up to `2.5° * distance / 90 m`, uniform.
- The scatter uses one `System.Random` per ship, seeded.

### Balls, `Cannonballs`

- Analytic ballistic path from the muzzle; each frame a ray from the last point to the new one.
- First hit wins, in this order: a ship's hull box (not the firer's own), the ground (`HeightAt` above sea and above the ball), the water surface (waves, `WaterSurface.HeightAt`).
  A ball older than 6 s is dropped. The scene's pool holds 96 balls in flight (`Game.unity`; 32 is the field default); a shot past that is dropped with a warning.
- A hull hit costs `0.06 / HullStrength` (forts `0.06 / 2.4`).

### Damage, `ShipDamage` and `ShipMasts`

- Health from 1 down; at 0 the ship sinks over 8 s, then the object is disabled; `ShipRespawn` brings pirates back after 60 s.
- `SpeedFactor = max(0.6, Lerp(0.6, 1, health) - 0.4 * lostMastShare)`.
- A hit can break a mast: chance `Lerp(0.5, 0.05, health) * min(1, amount / 0.15)`, drawn from a random generator.
- List, settle and sink pitch move the hull's transform (`WaveRider`), and the hull's box and muzzles sit on it: a ruined ship's box rides lower, a sinking ship's goes under. The simulator keeps the box at the waterline.

### Contact and grounding, `HullContact`

- Ship against ship: box overlap and penetration (`Physics.ComputePenetration`), pushed apart in the plane.
  The closing speed is shared by mass (`length * beam * draft * 0.45 * water density`); the other ship gets a drift that fades at 0.5 per second.
  Each side is hit for `share * (v² - 1.5²) / 14²`.
- Grounding: the point half a length ahead along the velocity is tested against the terrain (`HeightAt > -draft`) and piers.
  Aground, the ship is put back where it was, its speed set to 0, and it is hit as a ram at its speed.

### Forts, `Fort`

Static: range 120 m, targets within 90° either side of its facing, guns of 45° arc each, one gun every 1.7 s, each reloading 10 s, strength 2.4, silenced at 0 health.

### The terrain

`WorldGenerator.HeightAt(x, z)`: procedural islands per cell of a grid, the highest island under the point, else the seabed.
`PierAt(x, z)`: rectangles by settled islands.

### Errata found on the way

- `docs/systems/ship-controller.md` says the yaw rate is 60°/s, "the sloop has 30". That is the `SO_ShipType` default; the assets give 30, 20, 15 and 9. The doc is the bug.
- The flight guide (`~/Documents/books/marl-pirates`) copied that number and the 8 m/s and 4 m/s² defaults as if every type had them.
  It says the brig out-turns the sloop (chapter 5, chapter 10 On deck boxes); the assets say the opposite, 20°/s against 30°/s.
  Both are outside this plan; see Q9.
- Fixed 2026-12-05 (Q9): the doc in `99c2163`; the guide's chapters 0, 1, 5, 8 and 10 and its plan, rebuilt to epub and mobi.

## The proposal

A headless simulator of the rules above, written once, used by every later training run.

### Good enough, not exact

From the user, 2026-12-05 (Q10): "we do not need to be obsessive about the perfect matching of the simulator and the game. We can have a 90% approximation of the game physics and mechanics, train on that, and see if it is good enough in the game. So take the cheap wins and then assess which of the harder ones will bring the highest value to invest on."

So the test of the simulator is a policy trained in it and run in the game, not a trace-by-trace comparison.
The first version takes what is cheap to copy from the code; the rest waits until the game run shows which gap hurts.

### What it reproduces

| Part | First version | Later, if the game run shows it matters |
| ---- | ------------- | --------------------------------------- |
| Movement | the same formulas, fixed dt of 1/30 s | |
| Ship types | sloop and brig, numbers and muzzles read from the `SO_Ship_*` assets | frigate and giant, chasers and stern guns, the giant's two rows |
| Batteries, targeting, volleys, reload | the same timers and arcs | |
| Aim, lead, scatter | the same formulas, the simulator's own random stream | |
| Balls | ballistic particles, the segment of each step against each ship's box, flat sea | waves |
| Damage, speed factor, sinking | the same formulas | respawn |
| Masts | the break draw, one lost share per ship | |
| Ship contact and ramming | none: ships pass through each other | 2D boxes, the mass split and ram damage of `HullContact` |
| Terrain, grounding, piers | none: open sea | a height grid saved from `HeightAt` |
| Forts | none | static, the same timers |
| Wind | none, as in the game | |
| Visual effects, list, settle | dropped | |

Ships passing through each other is the largest known gap: a learner could find that sitting inside the sloop is safe.
The first rewards and scenarios must not depend on it, and the game run will show whether it does.

### Checking it

- Unit tests against numbers worked out by hand from the code: hits to sink (17 and 27), speed after n seconds, turn rate, volley length, reload.
- A histogram of hit rate against range from the simulator, looked at for sense (near shots mostly hit, far ones splash), not matched to the game.
- The real check: a policy trained in the simulator, run in the game (phase 3).
  A Unity trace harness for exact parity is not built unless the game run points at a gap it would find.

### JAX or C

| | JAX | C |
| - | --- | --- |
| Training loop | env and PPO in one jitted function on the GPU (PureJaxRL, JaxMARL) | env on CPU cores, trainer in PyTorch (PufferLib style) |
| MARL baselines | JaxMARL ships IPPO and MAPPO | write or adapt |
| Branchy logic (volleys, ball hits, contacts) | everything computed and masked: no early exit, fixed array sizes | plain `if`, early exit, cheap |
| Debugging | harder: traced code, shape errors at compile | gdb, prints |
| This box | Quadro RTX 3000 Max-Q, 6 GB: JAX 0.12.1 runs on it (Q1) | 16 cores, 30 GB |
| Speed | JaxMARL reports about 14x wall clock, up to 12500x with many runs vectorised (its numbers, other envs) | PufferLib reports millions of steps per second on one big GPU (its numbers) |

Decided: **JAX** (Q1).
The reason is the trainer, not the physics: JaxMARL gives IPPO and MAPPO for the squadron with no glue, and the whole loop stays on one device.
The cost is masking every branch; the simulator is small (a handful of ships, a few dozen balls), so computing everything and masking stays cheap.
If the step turns out slow, C is the fallback.

### Shape of the JAX simulator

- State as a struct of arrays, one row per ship, fixed `N_SHIPS` per scenario; `alive` masks.
  Ship: x, z, yaw, speed, smoothed steering, health, mast share, sinking timer, type index, side.
  Battery: reload timer, firing flag, next step, step timer, target index, per battery per ship.
  Balls: a fixed pool per environment, launch point, velocity, age, firer, live.
- Type constants as a small table indexed by type, generated from the assets by a reader of the Unity YAML.
- `step(state, actions, key) -> state, obs, reward, done, info`, pure, `jax.vmap` over environments.
- Physics at 1/30 s (Q4); the policy acts every 3 physics steps, 10 decisions a second.
- Ball against hull: the step's segment against each ship's box (half length, half beam, draft to freeboard).
- API in the JaxMARL style (dicts by agent name), so its trainers work unchanged.

### Where it lives

`Tools/sim/` in this repo, a Python package run with `uv` (Q6).

### Phases

1. The simulator core: the first version above, its tests, a throughput number.
2. A PPO smoke run on the helm: one learning brig against a sloop on `CircleHelm`, weights exported.
3. The policy in the game: a C# helm that runs the exported network, judged in a capture and on the phone.
4. The fidelity review: what the game run showed, the harder items ranked by value, the next investment chosen.

The rest of the learning work (rewards for the duel, MAPPO for the squadron, curricula, difficulty) is a later folder, shaped by phase 4.

## Open questions

- Q1: JAX or C for the simulator?
  - a. JAX, after checking that `jax[cuda12]` runs on this Quadro RTX 3000 (Turing); C as the fallback.
  - b. C with a PufferLib-style binding, PyTorch trainer.
  - c. NumPy first, port later.
  - Recommended: a, because JaxMARL's IPPO and MAPPO run with no glue and the env is small enough to mask; the check is one `uv run` that writes nothing in the repo.
  - ANS: a, as recommended (2026-12-05).
    Checked the same day: `uv run --no-project --with "jax[cuda12]"` installs jax 0.12.1, which sees the GPU as `CudaDevice(id=0)`;
    a jitted 4096 x 4096 float32 matmul takes 0.033 s, about 4 TFLOP/s. The first install downloads about 3 GB of CUDA libraries into uv's cache.
    JAX stays; C is the fallback only if the simulator's step turns out slow.
- Q2: Balls as flying particles, or resolved at launch?
  Resolving at launch (decide hit or miss from the geometry when the gun fires) is cheaper but lets a target that turns during the 1.5 s flight still be hit.
  - a. Flying particles, as the game does.
  - b. Resolved at launch.
  - Recommended: a, because dodging a broadside in flight is a tactic the learner should be able to find.
  - ANS: a, as recommended.
- Q3: Terrain in the first version?
  - a. Open sea only; the height grid comes in phase 4.
  - b. Islands from the start.
  - Recommended: a, because the duel and the squadron are open-sea fights first, and grounding needs the baked grid which needs the harness.
  - ANS: a, as recommended.
    Changed by Q10: terrain is no longer phase 4; it is one of the items the fidelity review ranks.
- Q4: The physics step.
  The game runs at the phone's frame time (about 1/60 s), and steering smoothing and the volley gaps (0.12 s) depend on it a little.
  - a. 1/30 s, checked against fixtures recorded at 1/60.
  - b. 1/60 s, as on the phone.
  - Recommended: a if the parity test passes within tolerance, else b; half the cost.
  - ANS: a, as recommended.
    Changed by Q10: no fixtures are recorded, so 1/30 s stands unless the game run points at timing.
- Q5: Which scenarios does the first version support?
  - a. The duel and the squadron: sloop, brig, open sea, up to 4 ships.
  - b. Every type, forts and islands from the start.
  - Recommended: a, with the frigate and giant added once their muzzle rows are read from the assets (the giant's two decks fire as two rows).
  - ANS: a, as recommended.
- Q6: Where does the code live?
  - a. `Tools/sim/` in this repo.
  - b. A sibling repo.
  - Recommended: a, because the fixtures come from this repo's code and should change in the same commit as it.
  - ANS: a, as recommended.
- Q7: Mast breaks: keep the random draw, or drop masts in the first version?
  - Recommended: keep; it is one line, and it changes the top speed by up to 40% of the range above the floor.
  - ANS: keep, as recommended.
- Q8: Should the simulator keep the game's quirks, such as measuring range between ship origins while the giant is 83 m long?
  - Recommended: yes, the simulator copies the game; changing the game is a separate decision, and the fixtures will show it.
  - ANS: yes, as recommended.
- Q9: The yaw-rate error found above, in `docs/systems/ship-controller.md` and in the flight guide.
  - a. Fix the doc on this branch now (a small commit) and correct the guide's chapters 0, 1, 5, 10 and the plan, then rebuild the epub and mobi.
  - b. Fix the doc only.
  - c. Leave both for later.
  - Recommended: a, because the guide's tactics (the brig out-turning the sloop) are backwards, and you are reading it on the flight.
  - ANS: a, as recommended.
- Q10: How close must the simulator match the game?
  Raised by the user after Q1 to Q9, 2026-12-05.
  - ANS: about 90%: take the cheap wins, train, try the policy in the game, then rank the harder gaps by value. Folded into "Good enough, not exact" and the phases.
- Q11: How does the game run the exported network?
  - a. A hand-written forward pass in C# (a few dense layers), weights in a JSON `TextAsset` set on the helm in the Inspector.
  - b. Unity's Inference Engine (Sentis) with an ONNX file; a new package.
  - Recommended: a, because the network is a few thousand weights, the repo rules ask for no new packages unless a plan says so, and the C# is a few dozen lines with no allocations per frame.
  - ANS: a, with a limit from the user: "we do not want to reinvent the wheel, if we start bringing in too much code that is already existing, we just use the other library".
    So the hand-written pass covers dense layers and element-wise activations only; a network that needs more (recurrence, normalisation layers, attention) goes through the Inference Engine instead, and the plan that grows it says so.
- Q12: Does the learned helm ship in the release build, or only in the `dev` build for now?
  - a. `dev` only, until phase 4 says it is worth keeping.
  - b. Both.
  - Recommended: a, because this is an experiment and the anchored and circling pirates stay what players meet.
  - ANS: neither; there is only the `dev` build today, so the helm is wired like `CircleHelm` and the question returns if a release build exists.
- Q13: Who does the learned brig fight in phase 3?
  - a. A scripted sloop in a PlayMode capture (the agent's check), then you on the phone (the verdict).
  - b. You on the phone only.
  - Recommended: a, because the capture catches a broken port before your time is spent, and only a person can judge whether it is fun.
  - ANS: a, changed: one or more scripted sloops in a PlayMode capture, and a check of what the trained captain does there. The phone fight is not part of the phase.

Raised 2026-12-05 by the phase 3 review.

- Q14: Where does the learned brig sail in phase 3: in `Game.unity`, where you meet it, or only in the capture tests?
  Q12's answer says "wired like `CircleHelm`", which could mean on a pirate brig in the game scene.
  That changes what the game is (the circling pirate brig, or a new one, steers itself and hunts the player), so by the repo's rules it also updates `docs/functional-specs.md` and `docs/systems/combat.md`.
  Phase 2's brig was trained only against a sloop sailing a fixed circle; it sinks that sloop every time and is never sunk, so against a player who does not circle it is untested and may look odd.
  - a. Capture tests only: `LearnedHelm` is in `Game.Gameplay` with its tests, and the PlayMode capture puts it on a brig and the scripted sloops; `Game.unity` is unchanged, so `functional-specs.md` is unchanged and `combat.md` describes the helm as not yet in the scene.
  - b. Also in `Game.unity`, replacing `CircleHelm` on the circling pirate brig; the specs say so.
  - c. Also in `Game.unity`, on a new third pirate brig beside the existing ones; the specs say so.
  - Recommended: a, because Q13 made the capture the check of this phase and dropped the phone fight, and a captain trained only against a circle should be judged there before players meet it; b is one scene edit later if the captures look right.
  - ANS: a, for now.

Raised 2026-12-06 by phase 4, from the ranked list in `04_fidelity_review.md`.

- Q15: What is the next investment, after phase 3 showed the game and the simulator agree closely and the brig only knows sloops circling to starboard?
  - a. Opponents first (list item 1): varied sloops in training, then the same captures plus a sloop circling to port and one sailing straight; cheap, and the largest gap seen. As phases 5 and 6 here.
  - b. a, then terrain (item 2) and putting the brig in `Game.unity` against you, as a new folder.
  - c. Terrain first (item 2), to get the brig into the real game sooner.
  - d. Stop here: the experiment answered its question (a captain trained in the simulator works in the game), and the learning work waits for a later folder.
  - Recommended: b, because item 1 is the gap phase 3 actually showed and costs minutes of training, and terrain is what stands between the brig and the real game scene.
  - ANS: b, and forts as well: varied opponents as phase 5 here; terrain, forts and the brig in `Game.unity` in a new folder.

Raised 2026-12-06 by phase 5's verification (`05_varied_opponents.md`, "What the implementation found").

- Q16: Phase 5's brig keeps to one battery, so two of its "Done when" fail. What next?
  Each seed locks onto one side early (seed 1 fires port 97% of the time, seed 2 starboard 100%) and then turns round to put any sloop on that beam, since it always can; the action noise has shrunk to 0.03 by then, with no entropy bonus.
  The exported v2 (seed 2) beats v1 on the varied starts by only 0.05 (all of it against straight sloops) and is worse on phase 2's starts (0.12 less, from more damage taken), and in the game it turns through about 90 degrees against a sloop circling to port, taking a volley as it crosses the sloop's arc.
  - a. Mirror symmetry by construction: the network's steering is made odd and its throttle even under the left-right mirror (run the network on the observation and on its mirror, combine the two), so whatever it learns on one side it does on the other. In C# that is the same dense layers run twice; the export says so. Retrain and redo the captures.
  - b. Mirrored training data instead: each batch also holds its left-right mirror. Simpler network, but symmetry only learned, not guaranteed.
  - c. An entropy bonus: keeps exploring, may still lock onto one side.
  - d. Accept a one-sided brig: keep v1 as the game's helm (better on its starts, equal on circles), log v2 as tried, and change the done-when.
  - Recommended: a, because the game is left-right symmetric, so the right captain is too, and building that in costs one more forward pass and removes the side choice from training altogether.
  - ANS: b, 2026-12-06: "we try option B properly with complete mirrors training batches and we see what happens".
    Asked first whether training from scratch on more varied starts would delay the lock: phase 5's run was already that, from scratch, and every seed still locked, since varying the sloop never makes the other side pay.
    Folded into phase 5: every update's batch is doubled with its left-right mirror; a stays the fallback if the learned symmetry is not good enough.
- Q17: Phase 5 is done: the mirror-trained v2 fights from both sides and beats v1 in the simulator, but in the game it lost the port-circle capture that the simulator wins in 100 of 100 streams.
  The game's path leaves the simulator's at 21 s, and its next volley, fired during a hard swing, struck 1 of 9 where every simulator stream lands at least 8.
  The volley code is the same on both sides; the brig's weave (crossing the sloop's arc each reload) costs it 0.46 health on average from that start even in the simulator.
  - a. A phase 6 here: replay the game's state at 21 s in the simulator over many streams, and fire volleys from a fast-turning brig in both, to tell chance from a gap for firing while turning; fix the simulator if it is a gap. About an hour, a few PlayMode runs.
  - b. Close this folder now and carry the question into `23_learned_brig_in_game`, where the brig is retrained anyway (terrain, forts, other ship types).
  - c. Both: a short replay check now (the state at 21 s only), the rest in folder 23.
  - Recommended: c, because one replay tells whether the simulator is wrong about firing while turning, which every later training run depends on, and costs minutes; the wider study fits folder 23's retraining.
  - ANS: c, 2026-12-06. Phase 6 replays the one volley; the wider study of firing while turning is noted in `23_learned_brig_in_game/00_start.md`.
- Q18: Phase 6 found why the game lost: a damaged hull settles (up to half its freeboard at zero health) and heaves with the waves, the guns aim at half its freeboard over the hull, so at a damaged ship in a trough they aim below the local water and the balls hit a wave crest (1, 4 and 1 of 9 landed on the brig's volleys at a sloop of health 0.46 to 0.16; whole targets take every ball).
  It cuts both ways: the player's guns lose balls at a damaged pirate the same way. The simulator has a flat sea and the hull on the waterline, so it trains a brig that never sees this.
  - a. Treat it as a game bug: a game change, in its own new folder, so the guns aim at the part of the hull above the local water (for example the aim point's height raised to the water at the target plus a margin). The simulator then needs only the hull's height, or nothing, to agree again.
  - b. Keep the game as it is (a damaged ship low in the water is harder to hit, by design) and give the simulator the game's wave field and the hulls' heave and settle, in `23_learned_brig_in_game` before its retraining.
  - c. a now, and b's wave field anyway in folder 23 if the comparison still shows a gap after a.
  - Recommended: a, because a broadside lost into a wave beside a crippled ship reads as a bug to the player and makes damaged ships hard to finish off, and fixing the aim is a small change in one place where modelling the waves in the simulator is a large one; folder 23 rechecks the comparison after it.
  - ANS: a, 2026-12-06, and close this folder. The fix is spun off as [`25_aim_above_water`](../25_aim_above_water/00_start.md).
