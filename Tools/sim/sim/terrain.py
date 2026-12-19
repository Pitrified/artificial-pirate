"""The game's ground, as the terrain export samples it; HullContact's grounding on it; the land rays.

The export (`Game.Editor.TerrainExport`, see EXPORT_COMMAND) writes square patches of real worlds,
three files per patch, named `<seed>_<kind>`:
- `.json`, the header (`JsonUtility`): seed, kind, centreX, centreZ, size, spacing, samples, seabed;
  the forts whose point is in the patch, `{x, z, facingDeg}`; check points `{x, z, height, pier}`,
  the game's HeightAt and PierAt at points off the grid;
- `.heights`: samples x samples float32, little-endian, row-major [iz][ix], WorldGenerator.HeightAt;
- `.piers`: the same grid, a byte each, 1 where WorldGenerator.PierAt.
Sample (ix, iz) is at (centreX - size / 2 + spacing ix, centreZ - size / 2 + spacing iz).

The simulator reads the height bilinearly between samples and the pier at the nearest sample.
Outside a patch, and on patch NO_PATCH (the open sea), it finds the seabed and no pier.
"""

from __future__ import annotations

import json
from pathlib import Path
from typing import NamedTuple

import jax.numpy as jnp
import numpy as np

from . import damage
from .state import Ships, forward
from .types import TYPES

FOLDER = Path(__file__).resolve().parents[1] / "terrain"
EXPORT_COMMAND = (
    "-executeMethod Game.Editor.TerrainExport.ExportFromCommandLine -terrainOut Tools/sim/terrain"
    " (the headless Unity command of docs/headless-unity.md)"
)

# An environment's patch on the open sea: no ground anywhere.
NO_PATCH = -1
# HullContact.MinPush: a ship slower than this (m/s) runs aground on nothing.
MIN_PUSH = 1e-4

# The land rays: LAND_RAYS of them clockwise from the bow, each sampled every LAND_RAY_STEP_M
# from LAND_RAY_STEP_M out to LAND_RAY_M.
LAND_RAYS = 8
LAND_RAY_M = 120.0
LAND_RAY_STEP_M = 4.0


class TerrainNotFound(FileNotFoundError):
    """The export's folder, or a file of a patch, is missing."""


class PatchMismatch(ValueError):
    """A patch's files do not match its header, or the patches do not share one grid."""


class Patch(NamedTuple):
    """One exported patch as read, in numpy."""

    seed: int
    kind: str
    centre: np.ndarray  # (2,): x, z
    spacing: float
    seabed: float
    heights: np.ndarray  # (samples, samples), [iz][ix]
    piers: np.ndarray  # (samples, samples), bool
    forts: np.ndarray  # (forts, 3): x, z, facing degrees
    check_points: np.ndarray  # (checks, 2): x, z
    check_heights: np.ndarray  # (checks,): HeightAt there
    check_piers: np.ndarray  # (checks,): PierAt there


class Terrain(NamedTuple):
    """Every patch on one grid, as device arrays; a patch is an index into the first axis."""

    heights: jnp.ndarray  # (patches, samples, samples), [iz][ix]
    piers: jnp.ndarray  # (patches, samples, samples), bool
    origin: jnp.ndarray  # (patches, 2): the place (x, z) of sample (0, 0)
    centre: jnp.ndarray  # (patches, 2)
    forts: jnp.ndarray  # (patches, forts, 3): x, z, facing degrees; padded with zeros
    fort_mask: jnp.ndarray  # (patches, forts): the forts that are there
    spacing: float
    seabed: float


def patch_files(folder: Path = FOLDER) -> list[Path]:
    """Each patch's header in `folder`, sorted by name; TerrainNotFound when there is none."""
    files = sorted(folder.glob("*.json")) if folder.is_dir() else []
    if not files:
        raise TerrainNotFound(f"no terrain patch in {folder}: export it from the game with {EXPORT_COMMAND}")
    return files


def read_grid(path: Path, dtype, samples: int) -> np.ndarray:
    """A patch's grid file as (samples, samples)."""
    if not path.is_file():
        raise TerrainNotFound(f"{path} is missing: export the terrain again with {EXPORT_COMMAND}")
    grid = np.fromfile(path, dtype=dtype)
    if grid.size != samples * samples:
        raise PatchMismatch(f"{path.name} holds {grid.size} samples, its header says {samples} x {samples}")
    return grid.reshape(samples, samples)


def read_patch(path: Path) -> Patch:
    """One patch from its header's path, with its `.heights` and `.piers` beside it."""
    header = json.loads(path.read_text())
    samples = int(header["samples"])
    spacing = float(header["spacing"])
    if abs(float(header["size"]) - spacing * (samples - 1)) > 1e-3:
        raise PatchMismatch(f"{path.name}: size {header['size']} is not {samples - 1} spacings of {spacing}")
    checks = header.get("checks", [])
    return Patch(
        seed=int(header["seed"]),
        kind=str(header["kind"]),
        centre=np.array([header["centreX"], header["centreZ"]], dtype=np.float32),
        spacing=spacing,
        seabed=float(header["seabed"]),
        heights=read_grid(path.with_suffix(".heights"), np.dtype("<f4"), samples),
        piers=read_grid(path.with_suffix(".piers"), np.uint8, samples) != 0,
        forts=np.array([[f["x"], f["z"], f["facingDeg"]] for f in header.get("forts", [])], dtype=np.float32).reshape(
            -1, 3
        ),
        check_points=np.array([[c["x"], c["z"]] for c in checks], dtype=np.float32).reshape(-1, 2),
        check_heights=np.array([c["height"] for c in checks], dtype=np.float32),
        check_piers=np.array([bool(c["pier"]) for c in checks], dtype=bool),
    )


def make_terrain(heights, piers, centres, spacing: float, seabed: float, forts=None) -> Terrain:
    """
    A Terrain from numpy arrays: `heights` and `piers` (patches, samples, samples) as [iz][ix],
    `centres` (patches, 2); `forts` a list per patch of (forts, 3) arrays, or None for none.
    """
    heights = np.asarray(heights, dtype=np.float32)
    patches, samples = heights.shape[0], heights.shape[-1]
    centres = np.asarray(centres, dtype=np.float32).reshape(patches, 2)
    forts = [np.zeros((0, 3), dtype=np.float32)] * patches if forts is None else forts
    most = max(1, max(len(f) for f in forts))
    padded = np.zeros((patches, most, 3), dtype=np.float32)
    mask = np.zeros((patches, most), dtype=bool)
    for p, patch_forts in enumerate(forts):
        padded[p, : len(patch_forts)] = patch_forts
        mask[p, : len(patch_forts)] = True
    return Terrain(
        heights=jnp.asarray(heights),
        piers=jnp.asarray(np.asarray(piers, dtype=bool)),
        origin=jnp.asarray(centres - spacing * (samples - 1) / 2.0),
        centre=jnp.asarray(centres),
        forts=jnp.asarray(padded),
        fort_mask=jnp.asarray(mask),
        spacing=float(spacing),
        seabed=float(seabed),
    )


def load(folder: Path = FOLDER) -> Terrain:
    """Every patch in `folder`, in patch_files order."""
    patches = [read_patch(path) for path in patch_files(folder)]
    first = patches[0]
    for patch in patches[1:]:
        if (patch.heights.shape, patch.spacing, patch.seabed) != (first.heights.shape, first.spacing, first.seabed):
            raise PatchMismatch(f"patch {patch.seed}_{patch.kind} is not on the grid of {first.seed}_{first.kind}")
    return make_terrain(
        np.stack([p.heights for p in patches]),
        np.stack([p.piers for p in patches]),
        np.stack([p.centre for p in patches]),
        first.spacing,
        first.seabed,
        [p.forts for p in patches],
    )


def grid_place(terrain: Terrain, patch, x, z):
    """The patch's row to read (0 for NO_PATCH), (x, z) in samples from sample (0, 0), and whether it is on the grid."""
    p = jnp.maximum(patch, 0)
    fx = (x - terrain.origin[p, 0]) / terrain.spacing
    fz = (z - terrain.origin[p, 1]) / terrain.spacing
    last = terrain.heights.shape[-1] - 1
    inside = (patch >= 0) & (fx >= 0.0) & (fx <= last) & (fz >= 0.0) & (fz <= last)
    return p, fx, fz, inside


def height_at(terrain: Terrain, patch, x, z):
    """HeightAt from the grid: bilinear between the four samples round (x, z); the seabed off the patch."""
    p, fx, fz, inside = grid_place(terrain, patch, x, z)
    last = terrain.heights.shape[-1] - 1
    ix = jnp.clip(jnp.floor(fx), 0, last - 1).astype(jnp.int32)
    iz = jnp.clip(jnp.floor(fz), 0, last - 1).astype(jnp.int32)
    tx = fx - ix
    tz = fz - iz
    h = terrain.heights
    near = h[p, iz, ix] * (1.0 - tx) + h[p, iz, ix + 1] * tx
    far = h[p, iz + 1, ix] * (1.0 - tx) + h[p, iz + 1, ix + 1] * tx
    return jnp.where(inside, near * (1.0 - tz) + far * tz, terrain.seabed)


def pier_at(terrain: Terrain, patch, x, z):
    """PierAt from the grid: the nearest sample's; no pier off the patch."""
    p, fx, fz, inside = grid_place(terrain, patch, x, z)
    last = terrain.heights.shape[-1] - 1
    ix = jnp.clip(jnp.floor(fx + 0.5), 0, last).astype(jnp.int32)
    iz = jnp.clip(jnp.floor(fz + 0.5), 0, last).astype(jnp.int32)
    return inside & terrain.piers[p, iz, ix]


def blocked(terrain: Terrain, patch, x, z, draft):
    """HullContact's test of a point: ground shallower than `draft` there, or a pier."""
    return (height_at(terrain, patch, x, z) > -draft) | pier_at(terrain, patch, x, z)


def deeper_than(terrain: Terrain, patch, x, z, depth):
    """Open water deeper than `depth` at (x, z): no ground above -depth and no pier."""
    return (height_at(terrain, patch, x, z) < -depth) & ~pier_at(terrain, patch, x, z)


def ground(key, before: Ships, after: Ships, terrain: Terrain, patch):
    """
    HullContact.RunAground after ShipController's move, for every ship: `before` the step, `after` it.
    A ship that is on and moving at least MIN_PUSH tests the end of its hull leading along its
    velocity, HalfLength ahead of its origin (astern when its speed is negative); aground there, it
    goes back to where it was before the step, keeping the yaw it turned, and stops.
    The blow (ShipDamage.OnStruck, share 1) at speed v takes (v^2 - h^2) / s^2 of the health when
    v > h, h the type's harmless speed and s its sinking speed, not divided by the hull's strength,
    and draws for a mast as a ball's hit does.
    Returns the ships and whether each ran aground.
    """
    t = after.type
    fx, fz = forward(after.yaw)
    along = jnp.sign(after.speed) * TYPES.half_length[t]
    moving = after.alive & (jnp.abs(after.speed) >= MIN_PUSH)
    aground = moving & blocked(terrain, patch, after.x + fx * along, after.z + fz * along, TYPES.draft[t])

    v = jnp.abs(after.speed)
    harmless = TYPES.harmless_speed[t]
    sinking = TYPES.sinking_speed[t]
    blow = jnp.where(v > harmless, (v * v - harmless * harmless) / (sinking * sinking), 0.0)
    ships = after._replace(
        x=jnp.where(aground, before.x, after.x),
        z=jnp.where(aground, before.z, after.z),
        speed=jnp.where(aground, 0.0, after.speed),
    )
    n = ships.x.shape[0]
    struck = jnp.where(aground, jnp.arange(n, dtype=jnp.int32), -1)
    return damage.apply_hits(key, ships, struck, blow), aground


def land_rays(terrain: Terrain, patch, x, z, yaw, draft):
    """
    (LAND_RAYS,): from (x, z), along the bow and every 360 / LAND_RAYS degrees clockwise from it,
    the distance to the first sample where `blocked` (for `draft`), over LAND_RAY_M; 1 when none is.
    """
    angles = yaw + jnp.arange(LAND_RAYS) * (2.0 * jnp.pi / LAND_RAYS)
    distances = LAND_RAY_STEP_M * jnp.arange(1, round(LAND_RAY_M / LAND_RAY_STEP_M) + 1, dtype=jnp.float32)
    px = x + jnp.sin(angles)[:, None] * distances[None, :]
    pz = z + jnp.cos(angles)[:, None] * distances[None, :]
    hit = blocked(terrain, patch, px, pz, draft)
    first = distances[jnp.argmax(hit, axis=1)]
    return jnp.where(jnp.any(hit, axis=1), first, LAND_RAY_M) / LAND_RAY_M
