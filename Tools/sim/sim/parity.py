"""
The observation fixture for the C# helm's parity test (`LearnedHelmTests`): hand-placed ships and forts
on one exported patch, with the 26 numbers `env.observe_ship` gives for each, written to a JSON file
that the EditMode test reads. The expected numbers are the simulator's, never derived in C#.

The file is committed, so the EditMode gate needs no export; regenerate it after a change to the
observation or the world's ground: `PYTHONPATH=. uv run python -m sim.parity`, in Tools/sim, after the terrain export.
"""

from __future__ import annotations

import itertools
import json
import sys
from pathlib import Path
from typing import NamedTuple

import jax
import jax.numpy as jnp
import numpy as np

from . import terrain as terrain_mod
from .env import FORT_SEE_M, OBSERVATION, observe_ship
from .state import make_forts, make_state
from .terrain import LAND_RAY_M, Terrain
from .types import BRIG, GUNNERY, SLOOP, TYPE_NAMES, TYPES

FIXTURE = Path(__file__).resolve().parents[1] / "fixtures" / "helm_parity.json"
SEED = 1
KIND = "origin"
# The search grid for open water and a shore: every GRID_STEP_M within +-GRID_EXTENT_M of the patch's centre.
GRID_STEP_M = 20.0
GRID_EXTENT_M = 800.0
# A hand-placed observer's heading, so no ray is along an axis.
OBSERVER_YAW_DEG = 37.0
# A ray must read the same with the draft this much (m) more or less: the C# ground is the game's exact
# height, the simulator's a bilinear read of the 4 m grid, so a sample too close to the draft could differ.
DRAFT_MARGIN_M = 0.3
# A start is at least this deep (m) beyond the draft, as the training starts are.
START_DEPTH_M = 2.0
# The enemy (a sloop at rest) stands this far (m) from the observer, at this bearing off its bow.
ENEMY_DISTANCE_M = 80.0
ENEMY_BEARING_DEG = 120.0
ENEMY_YAW_DEG = 200.0
# Open water has no fort within this (m); a shore case at least FAR_FROM_FORT_M too.
FAR_FROM_FORT_M = FORT_SEE_M + 60.0
# The cases beside the fort stand this far (m) in front of it, within its arc, or out of its sight.
FORT_IN_RANGE_M = 120.0
FORT_OUT_OF_RANGE_M = FORT_SEE_M + 60.0
# A second fort for the nearest-fort case, this far (m) along the first fort's front, further out.
SECOND_FORT_M = 200.0
# The most short rays asked of the shore case.
SHORE_RAYS = 3
# The pier case's bow ray ends on a pier, this many samples out, the observer heading one of these ways.
PIER_STEPS = (10, 5, 15, 20)
PIER_YAWS_DEG = tuple(range(0, 360, 15))


class NoCaseFound(ValueError):
    """The patch has no place for a case of the fixture."""


class Candidates(NamedTuple):
    """The search grid's places, each with its rays for the brig (as sailed, and a draft more and less) and the fort's distance."""

    x: np.ndarray
    z: np.ndarray
    rays: np.ndarray  # (places, 8)
    robust: np.ndarray  # (places,): the rays do not change with the draft's margin
    on_water: np.ndarray  # (places,): deeper than the draft plus START_DEPTH_M and off the piers
    fort_m: np.ndarray  # (places,): the distance to the fort


def load_patch(folder: Path = terrain_mod.FOLDER):
    """The patch of SEED and KIND as a one-patch Terrain, and the patch."""
    patch = terrain_mod.read_patch(folder / f"{SEED}_{KIND}.json")
    args = (patch.heights[None], patch.piers[None], patch.centre[None], patch.spacing, patch.seabed, [patch.forts])
    return terrain_mod.make_terrain(*args), patch


def search(terrain: Terrain, fort_xz: np.ndarray, draft: float) -> Candidates:
    """The rays of the brig at every place of the grid."""
    side = np.arange(-GRID_EXTENT_M, GRID_EXTENT_M + 1e-3, GRID_STEP_M, dtype=np.float32)
    gx, gz = np.meshgrid(side, side)
    x, z = jnp.asarray(gx.ravel()), jnp.asarray(gz.ravel())
    yaw = jnp.full(x.shape, np.radians(OBSERVER_YAW_DEG), dtype=jnp.float32)

    def rays(t, d):
        return np.asarray(jax.vmap(lambda a, b, c: terrain_mod.land_rays(t, 0, a, b, c, d))(x, z, yaw))

    here = rays(terrain, draft)
    robust = np.all(rays(terrain, draft - DRAFT_MARGIN_M) == here, axis=1) & np.all(
        rays(terrain, draft + DRAFT_MARGIN_M) == here, axis=1
    )
    deep = np.asarray(terrain_mod.deeper_than(terrain, 0, x, z, draft + START_DEPTH_M))
    return Candidates(
        x=np.asarray(x),
        z=np.asarray(z),
        rays=here,
        robust=robust,
        on_water=deep,
        fort_m=np.hypot(np.asarray(x) - fort_xz[0], np.asarray(z) - fort_xz[1]),
    )


def pier_observer(terrain: Terrain, patch, draft: float) -> dict:
    """
    A brig whose bow ray ends on a pier sample of the grid, with nothing before it, at the first heading
    of PIER_YAWS_DEG and distance of PIER_STEPS (samples) that gives one on water.
    The simulator reads the pier at the nearest sample of its 4 m grid and the game exactly, so the ray's
    end is put on a sample, where the two agree; the samples before it read no pier.
    """
    samples = patch.piers.shape[0]
    spacing = patch.spacing
    origin = patch.centre - spacing * (samples - 1) / 2.0
    for yaw_deg, steps_out in itertools.product(PIER_YAWS_DEG, PIER_STEPS):
        yaw = np.float32(np.radians(yaw_deg))
        reach = steps_out * terrain_mod.LAND_RAY_STEP_M
        before = terrain_mod.LAND_RAY_STEP_M * np.arange(1, steps_out)
        for iz, ix in zip(*np.nonzero(patch.piers)):
            x = np.float32(origin[0] + ix * spacing - reach * np.sin(yaw))
            z = np.float32(origin[1] + iz * spacing - reach * np.cos(yaw))
            jx = np.rint((x + np.sin(yaw) * before - origin[0]) / spacing).astype(int)
            jz = np.rint((z + np.cos(yaw) * before - origin[1]) / spacing).astype(int)
            if patch.piers[jz, jx].any() or not bool(terrain_mod.deeper_than(terrain, 0, x, z, draft + START_DEPTH_M)):
                continue
            rays = [
                np.asarray(terrain_mod.land_rays(terrain, 0, x, z, yaw, draft + d))
                for d in (0.0, -DRAFT_MARGIN_M, DRAFT_MARGIN_M)
            ]
            if abs(rays[0][0] - reach / LAND_RAY_M) < 1e-6 and all((r == rays[0]).all() for r in rays):
                return ship(BRIG, 0, x, z, yaw_deg)
    raise NoCaseFound(f"the patch {SEED}_{KIND} has no place for a pier in a ray")


def first(mask: np.ndarray, what: str) -> int:
    """The first place of the grid where `mask` holds; NoCaseFound when none does."""
    found = np.flatnonzero(mask)
    if found.size == 0:
        raise NoCaseFound(f"the patch {SEED}_{KIND} has no place for {what}")
    return int(found[0])


def ship(type_: int, side: int, x: float, z: float, yaw_deg: float) -> dict:
    """One ship of a case, at rest."""
    return {
        "type": TYPE_NAMES[type_],
        "side": side,
        "x": float(x),
        "z": float(z),
        "yawDeg": float(yaw_deg),
        "draft": float(TYPES.draft[type_]),
    }


def fort(x: float, z: float, yaw_deg: float, health: float = 1.0) -> dict:
    """One fort of a case, of side 0 (the brig's)."""
    return {"x": float(x), "z": float(z), "yawDeg": float(yaw_deg), "health": health}


def enemy_of(own: dict, type_: int, side: int) -> dict:
    """The sloop (or brig) at rest ENEMY_DISTANCE_M from `own`, off its bow by ENEMY_BEARING_DEG."""
    bearing = np.radians(own["yawDeg"] + ENEMY_BEARING_DEG)
    return ship(
        type_,
        side,
        own["x"] + ENEMY_DISTANCE_M * np.sin(bearing),
        own["z"] + ENEMY_DISTANCE_M * np.cos(bearing),
        ENEMY_YAW_DEG,
    )


def observe(terrain: Terrain, case: dict) -> np.ndarray:
    """The simulator's observation of the case's observer."""
    ships = case["ships"]
    types = [TYPE_NAMES.index(s["type"]) for s in ships]
    forts = make_forts(
        [f["x"] for f in case["forts"]], [f["z"] for f in case["forts"]], [f["yawDeg"] for f in case["forts"]]
    )
    health = np.ones(forts.health.shape, dtype=np.float32)
    for k, f in enumerate(case["forts"]):
        health[k] = f["health"]
    forts = forts._replace(health=jnp.asarray(health))
    state = make_state(
        types,
        [s["side"] for s in ships],
        [s["x"] for s in ships],
        [s["z"] for s in ships],
        [s["yawDeg"] for s in ships],
        forts,
    )
    return np.asarray(observe_ship(state, case["observer"], terrain, 0))


def build_cases(terrain: Terrain, patch) -> list[dict]:
    """The fixture's cases: each a name, the ships (the observer's index), the forts, the expected observation."""
    fort_x, fort_z, fort_yaw = (float(v) for v in patch.forts[0])
    draft = float(TYPES.draft[BRIG])
    grid = search(terrain, np.array([fort_x, fort_z]), draft)
    base = grid.on_water & grid.robust & (grid.fort_m > FAR_FROM_FORT_M)
    short = np.sum(grid.rays < 1.0, axis=1)

    def at(i: int) -> dict:
        return ship(BRIG, 0, grid.x[i], grid.z[i], OBSERVER_YAW_DEG)

    def in_front(distance: float, type_: int = BRIG, side: int = 0) -> dict:
        bearing = np.radians(fort_yaw)
        return ship(
            type_, side, fort_x + distance * np.sin(bearing), fort_z + distance * np.cos(bearing), OBSERVER_YAW_DEG
        )

    open_water = first(base & np.all(grid.rays == 1.0, axis=1), "open water")
    shore = first(base & (short >= SHORE_RAYS), "a shore")
    layout = [
        ("open water, no fort", at(open_water), []),
        ("near land, several rays short", at(shore), []),
        ("a pier in a ray", pier_observer(terrain, patch, draft), []),
        ("a fort of its side in range", in_front(FORT_IN_RANGE_M), [fort(fort_x, fort_z, fort_yaw)]),
        ("a fort of its side out of range", in_front(FORT_OUT_OF_RANGE_M), [fort(fort_x, fort_z, fort_yaw)]),
        (
            "a fort of the other side in range",
            in_front(FORT_IN_RANGE_M, SLOOP, 1),
            [fort(fort_x, fort_z, fort_yaw)],
        ),
        ("a silenced fort in range", in_front(FORT_IN_RANGE_M), [fort(fort_x, fort_z, fort_yaw, 0.0)]),
        (
            "two forts, the nearer seen",
            in_front(FORT_IN_RANGE_M),
            [
                fort(
                    fort_x + SECOND_FORT_M * np.cos(np.radians(fort_yaw)),
                    fort_z - SECOND_FORT_M * np.sin(np.radians(fort_yaw)),
                    fort_yaw,
                ),
                fort(fort_x, fort_z, fort_yaw),
            ],
        ),
        (
            "two forts, the nearer silenced, the other seen",
            in_front(FORT_IN_RANGE_M),
            [
                fort(
                    fort_x + SECOND_FORT_M * np.cos(np.radians(fort_yaw)),
                    fort_z - SECOND_FORT_M * np.sin(np.radians(fort_yaw)),
                    fort_yaw,
                ),
                fort(fort_x, fort_z, fort_yaw, 0.0),
            ],
        ),
    ]
    cases = []
    for name, own, forts in layout:
        own_type = TYPE_NAMES.index(own["type"])
        other_type, other_side = (SLOOP, 1) if own_type == BRIG else (BRIG, 0)
        case = {"name": name, "observer": 0, "ships": [own, enemy_of(own, other_type, other_side)], "forts": forts}
        case["expected"] = [float(v) for v in observe(terrain, case)]
        cases.append(case)
    return cases


def write(path: Path = FIXTURE, folder: Path = terrain_mod.FOLDER) -> int:
    """Writes the fixture; returns how many cases it holds."""
    terrain, patch = load_patch(folder)
    cases = build_cases(terrain, patch)
    document = {
        "seed": SEED,
        "observation": list(OBSERVATION),
        "gunneryRange": float(GUNNERY.range),
        "fortSeeM": FORT_SEE_M,
        "landRayM": LAND_RAY_M,
        "cases": cases,
    }
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(document, indent=1) + "\n")
    return len(cases)


if __name__ == "__main__":
    print(f"{write()} cases written to {FIXTURE}", file=sys.stderr)
