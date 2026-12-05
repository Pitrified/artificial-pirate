# sim

A headless simulator of the game's ships, guns and damage, in JAX, for training learned captains.
It copies the rules of the C# under `ArtificialPirate/Assets/Scripts/Gameplay/` to about 90%, and reads the numbers from the `SO_Ship_*` and `SO_Gunnery` assets at import.
The plan is `plans/22_rl_pirates/`.

## What it has

- Sloop and brig; movement, batteries, volleys, aim, lead and scatter, balls against hull boxes, damage, masts, sinking.
- `CircleHelm` for the ships that do not learn.
- No ship contact, no terrain, no forts, a flat sea.

## Layout

- `sim/types.py`: the type and gunnery tables, read from the assets.
- `sim/state.py`: the state, a struct of arrays; the step of 1/30 s.
- `sim/movement.py`, `sim/guns.py`, `sim/balls.py`, `sim/damage.py`, `sim/helms.py`: one file per part of the game.
- `sim/env.py`: the physics step, and `PirateEnv`, an environment with JaxMARL's interface, 3 physics steps per decision.
- `tests/`: tests against numbers worked out by hand from the C#.
- `bench.py`: steps per second for 1, 256 and 4096 environments.
- `hit_rate.py`: the hit rate against range, as a PNG.

## Running

From this folder:

    uv run pytest -q
    uv run python bench.py
    uv run python hit_rate.py [OUT.png]

The first `uv run` installs JAX with CUDA 12, about 3 GB.
`JAX_PLATFORMS=cpu` runs on the CPU.
