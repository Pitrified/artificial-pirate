"""Ship types and gunnery, read from the game's assets at import, so no number is copied by hand.

Sources:
- `ArtificialPirate/Assets/Settings/SO_Ship_<Type>.asset`: the `SO_ShipType` fields.
- `ArtificialPirate/Assets/Settings/SO_Gunnery.asset`: the `SO_Gunnery` fields.
- `ArtificialPirate/Assets/Settings/SO_Fort.asset`: the `SO_Fort` fields, and `PF_Fort.prefab`'s `BoxCollider`, the box balls strike.
- `ArtificialPirate/Assets/Prefabs/PF_Ship_<Type>.prefab`: the mast count, the size of the
  `ShipMasts._masts` array the prefab variant sets.
- `ArtificialPirate/ProjectSettings/DynamicsManager.asset`: gravity.

The tables are indexed by type: `SLOOP` and `BRIG`.
Batteries are indexed as `Battery.cs` lists them: starboard, port, bow, stern.
"""

from __future__ import annotations

import re
from pathlib import Path
from typing import NamedTuple

import jax.numpy as jnp
import numpy as np
import yaml

REPO = Path(__file__).resolve().parents[3]
PROJECT = REPO / "ArtificialPirate"
SETTINGS = PROJECT / "Assets" / "Settings"
PREFABS = PROJECT / "Assets" / "Prefabs"

TYPE_NAMES = ("Sloop", "Brig")
SLOOP = 0
BRIG = 1

# Battery order and bearings off the bow (degrees), as Broadside.cs builds its batteries.
STARBOARD, PORT, BOW, STERN = 0, 1, 2, 3
BEARINGS_DEG = (90.0, 270.0, 0.0, 180.0)


class AssetFieldMissing(KeyError):
    """A field the simulator needs is not in the asset it reads."""


class MastsNotFound(ValueError):
    """The prefab does not set the size of its ShipMasts array."""


class BoxNotFound(ValueError):
    """The prefab has no BoxCollider with a size and a centre."""


def read_unity_yaml(path: Path) -> dict:
    """The one object of a Unity YAML file: the `%` directives and `--- !u!` lines dropped, then parsed."""
    lines = [line for line in path.read_text().splitlines() if not line.startswith(("%", "--- "))]
    document = yaml.safe_load("\n".join(lines))
    (body,) = document.values()
    return body


def field(body: dict, name: str, path: Path):
    """A field of an asset by name; AssetFieldMissing when it is not there."""
    if name not in body:
        raise AssetFieldMissing(f"{path.name} has no field {name}")
    return body[name]


def vectors(items: list) -> np.ndarray:
    """A list of `{x, y, z}` as an (n, 3) array."""
    return np.array([[v["x"], v["y"], v["z"]] for v in items], dtype=np.float32).reshape(-1, 3)


def mast_count(prefab: Path) -> int:
    """
    The masts of a ship prefab: the `_masts.Array.size` its ShipMasts sets.
    ShipMasts is found as the component whose overrides set a mast's `_alongZ`
    (ShipSails also has a `_masts` array, without that field).
    """
    text = prefab.read_text()
    override = r"- target: \{{fileID: {target},[^}}]*\}}\s*\n\s*propertyPath: {path}\s*\n\s*value: (\S*)"
    along = re.search(override.format(target=r"(\d+)", path=r"_masts\.Array\.data\[\d+\]\._alongZ"), text)
    if along is None:
        raise MastsNotFound(f"{prefab.name} sets no ShipMasts mast")
    size = re.search(override.format(target=along.group(1), path=r"_masts\.Array\.size"), text)
    if size is None:
        raise MastsNotFound(f"{prefab.name} does not set the size of its ShipMasts array")
    return int(size.group(1))


class ShipTable(NamedTuple):
    """The ship types' numbers, each an array indexed by type; the guns per type, battery and gun."""

    half_length: jnp.ndarray
    half_beam: jnp.ndarray
    draft: jnp.ndarray
    freeboard: jnp.ndarray
    max_speed: jnp.ndarray
    acceleration: jnp.ndarray
    reverse_factor: jnp.ndarray
    yaw_rate_deg: jnp.ndarray
    steering_lerp: jnp.ndarray
    damaged_speed_floor: jnp.ndarray
    sink_seconds: jnp.ndarray
    mast_break_whole: jnp.ndarray
    mast_break_ruined: jnp.ndarray
    mast_breaking_hit: jnp.ndarray
    ball_damage: jnp.ndarray
    hull_strength: jnp.ndarray
    harmless_speed: jnp.ndarray  # m/s: a blow on the hull at or below it does no harm
    sinking_speed: jnp.ndarray  # m/s: a blow at it takes the whole health
    masts: jnp.ndarray
    # (types, 4 batteries, guns): muzzles in the hull's space, padded with zeros.
    guns: jnp.ndarray
    gun_mask: jnp.ndarray
    # Each gun's place in its row: the volley step it fires at (Broadside.KeepRows).
    gun_step: jnp.ndarray
    # (types, 4 batteries): steps of a volley, the longest row.
    volley_steps: jnp.ndarray


class Gunnery(NamedTuple):
    """SO_Gunnery's numbers, and gravity."""

    range: float
    arc_deg: float
    chase_arc_deg: float
    muzzle_speed: float
    spread_deg: float
    aim_along_length: float
    volley_gap: float
    reload_seconds: float
    look_seconds: float
    gravity: float


class FortTable(NamedTuple):
    """SO_Fort's numbers, and the box its prefab's BoxCollider gives, in the fort's space."""

    range: float
    arc_deg: float
    gun_arc_deg: float
    gun_gap: float
    reload_seconds: float
    strength: float
    ball_damage: float
    aim_height: float
    guns: jnp.ndarray  # (guns, 3): the mouths in the fort's space
    box_centre: jnp.ndarray  # (3,)
    box_size: jnp.ndarray  # (3,)


def battery_muzzles(body: dict, path: Path) -> list[np.ndarray]:
    """Each battery's muzzles in the hull's space, as SO_ShipType.Gun gives them: port mirrors starboard in x."""
    starboard = vectors(field(body, "_guns", path))
    port = starboard * np.array([-1.0, 1.0, 1.0], dtype=np.float32)
    bow = vectors(field(body, "_bowGuns", path))
    stern = vectors(field(body, "_sternGuns", path))
    return [starboard, port, bow, stern]


def row_steps(muzzles: np.ndarray) -> np.ndarray:
    """Each gun's place in its row, as Broadside.KeepRows: a new row wherever the next gun is farther aft."""
    steps = np.zeros(len(muzzles), dtype=np.int32)
    for k in range(1, len(muzzles)):
        steps[k] = 0 if muzzles[k, 2] < muzzles[k - 1, 2] else steps[k - 1] + 1
    return steps


def load_types() -> ShipTable:
    """Reads every type of TYPE_NAMES."""
    scalars = {
        "half_length": "_halfLength",
        "half_beam": "_halfBeam",
        "draft": "_draft",
        "freeboard": "_freeboard",
        "max_speed": "_maxSpeed",
        "acceleration": "_acceleration",
        "reverse_factor": "_reverseFactor",
        "yaw_rate_deg": "_yawRateDeg",
        "steering_lerp": "_steeringResponseLerp",
        "damaged_speed_floor": "_damagedSpeedFloor",
        "sink_seconds": "_sinkSeconds",
        "mast_break_whole": "_mastBreakChanceWhole",
        "mast_break_ruined": "_mastBreakChanceRuined",
        "mast_breaking_hit": "_mastBreakingHit",
        "ball_damage": "_ballDamage",
        "hull_strength": "_hullStrength",
        "harmless_speed": "_harmlessSpeed",
        "sinking_speed": "_sinkingSpeed",
    }
    values: dict[str, list] = {key: [] for key in scalars}
    masts = []
    batteries = []
    for name in TYPE_NAMES:
        path = SETTINGS / f"SO_Ship_{name}.asset"
        body = read_unity_yaml(path)
        for key, asset_key in scalars.items():
            values[key].append(float(field(body, asset_key, path)))
        masts.append(mast_count(PREFABS / f"PF_Ship_{name}.prefab"))
        batteries.append(battery_muzzles(body, path))

    most = max(1, max(len(m) for type_batteries in batteries for m in type_batteries))
    shape = (len(TYPE_NAMES), len(BEARINGS_DEG))
    guns = np.zeros((*shape, most, 3), dtype=np.float32)
    gun_mask = np.zeros((*shape, most), dtype=bool)
    gun_step = np.zeros((*shape, most), dtype=np.int32)
    volley_steps = np.zeros(shape, dtype=np.int32)
    for t, type_batteries in enumerate(batteries):
        for b, muzzles in enumerate(type_batteries):
            n = len(muzzles)
            guns[t, b, :n] = muzzles
            gun_mask[t, b, :n] = True
            steps = row_steps(muzzles)
            gun_step[t, b, :n] = steps
            volley_steps[t, b] = steps.max() + 1 if n else 0

    as_f32 = {key: jnp.asarray(v, dtype=jnp.float32) for key, v in values.items()}
    return ShipTable(
        **as_f32,
        masts=jnp.asarray(masts, dtype=jnp.int32),
        guns=jnp.asarray(guns),
        gun_mask=jnp.asarray(gun_mask),
        gun_step=jnp.asarray(gun_step),
        volley_steps=jnp.asarray(volley_steps),
    )


def load_gunnery() -> Gunnery:
    """Reads SO_Gunnery and the project's gravity."""
    path = SETTINGS / "SO_Gunnery.asset"
    body = read_unity_yaml(path)
    physics_path = PROJECT / "ProjectSettings" / "DynamicsManager.asset"
    gravity = field(read_unity_yaml(physics_path), "m_Gravity", physics_path)
    return Gunnery(
        range=float(field(body, "_range", path)),
        arc_deg=float(field(body, "_arcDeg", path)),
        chase_arc_deg=float(field(body, "_chaseArcDeg", path)),
        muzzle_speed=float(field(body, "_muzzleSpeed", path)),
        spread_deg=float(field(body, "_spreadDeg", path)),
        aim_along_length=float(field(body, "_aimAlongLength", path)),
        volley_gap=float(field(body, "_volleyGap", path)),
        reload_seconds=float(field(body, "_reloadSeconds", path)),
        look_seconds=float(field(body, "_lookSeconds", path)),
        gravity=-float(gravity["y"]),
    )


def box_collider(prefab: Path) -> tuple[np.ndarray, np.ndarray]:
    """The centre and the size of the prefab's BoxCollider (the first one, the only one on PF_Fort)."""
    text = prefab.read_text()
    vector = r"\{x: (\S+), y: (\S+), z: (\S+)\}"
    found = re.search(rf"BoxCollider:\n(?:.*\n)*?\s+m_Size: {vector}\n\s+m_Center: {vector}", text)
    if found is None:
        raise BoxNotFound(f"{prefab.name} has no BoxCollider with a size and a centre")
    numbers = [float(g) for g in found.groups()]
    return np.array(numbers[3:], dtype=np.float32), np.array(numbers[:3], dtype=np.float32)


def load_fort() -> FortTable:
    """Reads SO_Fort and the box of PF_Fort."""
    path = SETTINGS / "SO_Fort.asset"
    body = read_unity_yaml(path)
    centre, size = box_collider(PREFABS / "PF_Fort.prefab")
    return FortTable(
        range=float(field(body, "_range", path)),
        arc_deg=float(field(body, "_arcDeg", path)),
        gun_arc_deg=float(field(body, "_gunArcDeg", path)),
        gun_gap=float(field(body, "_gunGap", path)),
        reload_seconds=float(field(body, "_reloadSeconds", path)),
        strength=float(field(body, "_strength", path)),
        ball_damage=float(field(body, "_ballDamage", path)),
        aim_height=float(field(body, "_aimHeight", path)),
        guns=jnp.asarray(vectors(field(body, "_guns", path))),
        box_centre=jnp.asarray(centre),
        box_size=jnp.asarray(size),
    )


TYPES = load_types()
GUNNERY = load_gunnery()
FORT = load_fort()
