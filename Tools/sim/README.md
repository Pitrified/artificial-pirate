# sim

A headless simulator of the game's ships, guns and damage, in JAX, for training learned captains.
It copies the rules of the C# under `ArtificialPirate/Assets/Scripts/Gameplay/` to about 90%, and reads the numbers from the `SO_Ship_*` and `SO_Gunnery` assets at import.

## What it has

- Sloop and brig; movement, batteries, volleys, aim, lead and scatter, balls against hull boxes, damage, masts, sinking.
- `CircleHelm` for the ships that do not learn, either way round, or sailing straight on.
- No ship contact, no terrain, no forts, a flat sea.
- PPO for one learner, with the environment and the update in one compiled function, and the export of its policy for the game.

## Layout

- `sim/types.py`: the type and gunnery tables, read from the assets.
- `sim/state.py`: the state, a struct of arrays; the step of 1/30 s.
- `sim/movement.py`, `sim/guns.py`, `sim/balls.py`, `sim/damage.py`, `sim/helms.py`: one file per part of the game.
- `sim/env.py`: the physics step, and `PirateEnv`, an environment with JaxMARL's interface, 3 physics steps per decision: random starts from a `Scenario`, the observation, the reward.
- `sim/ppo.py`: PPO adapted from PureJaxRL's `ppo_continuous_action.py`; the networks as plain dicts of arrays.
- `sim/evaluate.py`: whole episodes under a fixed policy, with the hits from each broadside and how the enemy sailed; the baselines (random, holding still, a station-keeper).
- `sim/export.py`: the trained actor as JSON, and a numpy forward pass of it.
- `weights/`: exported policies.
- `tests/`: tests against numbers worked out by hand from the C#.
- `bench.py`: steps per second for 1, 256 and 4096 environments.
- `hit_rate.py`: the hit rate against range, as a PNG.
- `train.py`: trains several seeds on one scenario, evaluates them beside the baselines and earlier exports on every scenario, plots the learning curves, exports the best.

## Running

From this folder:

    uv run pytest -q
    uv run python bench.py
    uv run python hit_rate.py [OUT.png]
    uv run python train.py [--steps N] [--seeds 0 1 2] [--scenario varied|duel] [--mirror] [--dual-clip C] [--out DIR] [--weights FILE] [--compare FILE ...] [--no-export]

The first `uv run` installs JAX with CUDA 12, about 3 GB.
`JAX_PLATFORMS=cpu` runs on the CPU.

## The duel

A brig that learns against a sloop that does not. The `Scenario` sets how the sloop sails, drawn per environment at reset and kept in the state (`EnvState.circle`):

- `DUEL`, `PirateEnv()`: the sloop sails a circle (`CircleHelm`) of a radius of 45 to 90 m, at throttle 0.5, turning to starboard. `brig_helm_v1` was trained on it.
- `VARIED_DUEL`, `PirateEnv(VARIED_DUEL)`: the circle turns to starboard or to port at even odds, its radius 30 to 120 m, the throttle 0.3 to 1.0; and with a chance of 0.3 the sloop sails straight on instead, its heading and throttle held, the rudder amidships. `brig_helm_v2` was trained on it, with `--mirror --dual-clip 3`.

The rest is the same in both:

- Starts: the sloop's circle has a centre within 100 m of the origin on each axis; the sloop is at a random place on it, heading along it (a straight sloop starts there, on that heading). The brig is 100 to 200 m from the sloop, on a random bearing and heading.
- Action: throttle and steering, each in [-1, 1], held for one decision of 0.1 s (3 physics steps).
- Reward per decision: the health the sloop lost less the health the brig lost (each 0 to 1), plus 1 when the sloop starts to sink and less 1 when the brig does.
- An episode ends when either starts to sink, or after 1200 decisions (120 s).
- `infos["overlap"]`: whether the two hulls' boxes overlap after the step, by the separating axis test on the boxes on the water (exact for two rectangles). Ships pass through each other in the simulator; this measures how often.

## Mirrored batches

The game is left-right symmetric, but a policy trained on one rollout can lock onto one broadside.
`train.py --mirror` (`Config.mirror`) appends to every update's batch the mirror image of its rollout: each observation and action mirrored (`env.mirror_observation`, `ppo.mirror_action`), the same rewards, advantages and value targets, the values recomputed at the mirrored observations by the parameters that made the rollout.
The log-prob is the original sample's: the mirrored action was drawn by the mirror image of the acting policy with that density, so the ratio is the true importance weight.
Recomputed at the mirrored observation instead, it starts at 1 whatever the policy's asymmetry, and training collapsed to NaN once the std was small.
Mirrored samples the policy disagrees with can still give a large ratio on a negative advantage, which PPO's clip does not bound; `--dual-clip 3` (`Config.dual_clip`, dual-clip PPO) caps that term at 3 times the advantage.
Train mirrored runs with both flags: with the mirror alone the return fell over training.
The batch doubles and each minibatch doubles with it; the return and episode metrics count only the real rollout.
The mirror of an observation negates the steering and the sines of the enemy's bearing and heading, and swaps the starboard and port reloads and firing flags; of an action, it negates the steering.
`tests/test_mirror.py` checks that the observation of a mirrored state (x and yaw negated, the batteries swapped) is the mirror of the observation.

The tables of `train.py` give each learned policy's symmetry gap per action component: the mean over every decision of the evaluation of |policy(mirror(obs)) - mirror(policy(obs))|, on the squashed actions.
A policy that fights equally well from both sides has a gap near 0; the baselines have none.

## The exported policy

`weights/brig_helm_v2.json` is the trained brig's actor, the one the game uses: a function from the observation to the throttle and steering, run every 0.1 s.
`weights/brig_helm_v1.json`, trained against the sloop circling to starboard only, is kept for comparison; both have the format below.

Fields:

- `observation`: the inputs in order, each `{name, scale}`; the network's input is the raw value divided by `scale`.
- `layer_sizes`: `[14, 64, 64, 2]`.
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

The deterministic action is `tanh(mean)`; the noise of training is not exported.
`tests/test_export.py` checks a numpy forward pass of each file against its `checks`.
