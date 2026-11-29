"""A horseshoe stone battery on a shore: a half-round seaward front with six embrasures, straight flanks, a
rear wall with a magazine tower and a stair, and six guns on truck carriages.

The objects are `Fort` (the stonework and the carriages) and `FortGun0` to `FortGun5` (the barrels, each with
its origin at its trunnions so the game can aim it). Every object shares the fort's frame: the origin at the
waterline under the middle of the seaward face, -Y out to sea (Unity +Z), +Y inland, Z up.
One material slot, `Palette`: every face sits on a swatch of the palette texture (builders/palette.py).

The walls are battered (they lean in as they rise) from a plinth 4 m under the waterline, so the model
stands on a beach or the ground behind it, up to a gun platform 9 m above it. A cordon runs round the wall's
head; the parapet stands on it, 1.2 m high, notched at each embrasure down to a sill and splayed inward.
The main proportions only, from the research's minor batteries (Fort Louvois's horseshoe, St Mawes's tower);
the fort is seen from sea. The guns bear along the line from the front's centre through each embrasure.
`scale_marks` adds, for the probe only, 1.8 m figures, a brig's box off the front, and the sea and shore.
"""

from __future__ import annotations

import math

import bpy
from mathutils import Vector

from builders import palette
from builders.ship import props
from builders.ship.mesh import MeshParts, axis_box, make_object, pole
from builders.village import flip, preview_material

SLOT = "Palette"
FORT_NAME = "Fort"
MARKS_NAME = "ScaleMarks"
GUN_COUNT = 6  # FortGun0 to FortGun5; the front's segments follow from it
FIGURE_SIDES = 6
SHORE_STEP = 4.0  # m, the probe shore's grid
SEA_EXTENT = (45.0, 45.0)  # m, the probe sea to each side and out to sea


class FortError(Exception):
    """A fort's numbers cannot be built: a gun whose muzzle is not in its embrasure, or barrels under the sill."""


PARAMS = {
    "radius": 15.6,          # m, of the half-round front at the waterline: the fort is about 31 m across
    "depth": 28.0,           # m, from the front's tip to the rear wall, at the waterline
    "platform": 9.0,         # m above the waterline, the gun platform
    "base": -4.0,            # m, the stonework's foot, into the beach
    "batter": 0.12,          # m the wall leans in per m of height
    "plinth": 1.5,           # m, the dark base course up to here
    "cordon": {"z": 8.4, "proud": 0.15},   # the band under the platform, standing out of the wall
    "parapet": {"height": 1.2, "thickness": 1.2, "sill": 0.6},   # m; the sill is the embrasures' floor
    "embrasure": {"throat": 1.0, "inner": 2.2},   # m wide, at the outer face and at the inner one
    "gun_height": 0.85,      # m above the platform, to the trunnions and the barrel's axis
    "gun_gap": 0.15,         # m, between the carriage's front and the parapet's inner face
    "tower": {"width": 8.4, "depth": 8.0, "height": 6.0, "coping": 0.4, "coping_proud": 0.3, "crown": 0.5,
              "door": [1.6, 2.4], "slit": [0.5, 1.0], "slit_z": 3.8},
    "stair": {"x": [7.6, 11.0], "rise": 0.5, "run": 0.55, "steps": 16, "top_below": 0.03},
    "scale_marks": False,    # probe only: figures, a brig's box, the sea and the shore
    "brig": {"length": 34.0, "beam": 9.0, "freeboard": 3.0, "draft": 3.4, "at": [-8.0, -32.0]},
    "figure_height": 1.8,
    "figures": [[-6.0, 12.0, 9.0], [20.0, 12.0, None], [4.0, -4.0, None]],   # x, y and z (None: the shore's)
    "preview_rgb": {"Figure": [0.95, 0.10, 0.85], "Brig": [0.30, 0.38, 0.55], "Sea": [0.10, 0.30, 0.45],
                    "Shore": [0.30, 0.42, 0.22]},
}


def _inset(params: dict, z: float) -> float:
    """How far the battered wall has leaned in at height z."""
    return params["batter"] * z


def _outline(params: dict, d: float, z: float = 0.0) -> list[Vector]:
    """The plan drawn d m inside the waterline's, at height z, counter-clockwise from above: the front's
    arc from the left flank to the right, then the right flank's foot, the rear corners. The arc's
    vertices lie every 180 / (2 guns) degrees; the odd ones are the embrasures'."""
    r, cy = params["radius"] - d, params["radius"]
    n = 2 * GUN_COUNT
    arc = [Vector((r * math.sin(a), cy - r * math.cos(a), z))
           for a in (math.radians(-90 + 180 * i / n) for i in range(n + 1))]
    rear = params["depth"] - d
    return [*arc, Vector((r, rear, z)), Vector((-r, rear, z))]


def _face(parts: MeshParts, points: list[Vector], swatch: str) -> None:
    """One flat face on a swatch, counter-clockwise seen from outside."""
    uv = palette.swatch_uv(swatch)
    start = parts.add_verts(points, [uv] * len(points))
    parts.add_face(tuple(range(start, start + len(points))), SLOT)


def _band(parts: MeshParts, low: list[Vector], high: list[Vector], swatch: str) -> None:
    """The wall between two outlines, outside faces only."""
    for i in range(len(low)):
        j = (i + 1) % len(low)
        _face(parts, [low[i], low[j], high[j], high[i]], swatch)


def _ledge(parts: MeshParts, outer: list[Vector], inner: list[Vector], swatch: str, up: bool) -> None:
    """The flat ring between two outlines at one height, facing up or down."""
    for i in range(len(outer)):
        j = (i + 1) % len(outer)
        quad = [outer[i], outer[j], inner[j], inner[i]]
        _face(parts, quad if up else quad[::-1], swatch)


def _lerp(a: Vector, b: Vector, t: float) -> Vector:
    return a + (b - a) * t


def _piece(parts: MeshParts, outer: list[Vector], inner: list[Vector], k: int, outer_t: tuple[float, float],
           inner_t: tuple[float, float], z: tuple[float, float], swatch: str, top: str) -> None:
    """A stretch of the parapet along edge k, between fractions of the outer and the inner outline's edge.
    The ends at 0 and 1 meet the next stretch and are left open; any other end is a cut and gets a face."""
    n = len(outer)
    a0, a1 = outer[k], outer[(k + 1) % n]
    b0, b1 = inner[k], inner[(k + 1) % n]
    (o0, o1), (i0, i1), (z0, z1) = outer_t, inner_t, z
    ob, oe = _lerp(a0, a1, o0), _lerp(a0, a1, o1)
    ib, ie = _lerp(b0, b1, i0), _lerp(b0, b1, i1)

    def at(p: Vector, zz: float) -> Vector:
        return Vector((p.x, p.y, zz))

    _face(parts, [at(ob, z0), at(oe, z0), at(oe, z1), at(ob, z1)], swatch)
    _face(parts, [at(ie, z0), at(ib, z0), at(ib, z1), at(ie, z1)], swatch)
    _face(parts, [at(ob, z1), at(oe, z1), at(ie, z1), at(ib, z1)], top)
    if o0 > 0.0 or i0 > 0.0:
        _face(parts, [at(ib, z0), at(ob, z0), at(ob, z1), at(ib, z1)], swatch)
    if o1 < 1.0 or i1 < 1.0:
        _face(parts, [at(oe, z0), at(ie, z0), at(ie, z1), at(oe, z1)], swatch)


def _fraction(a: Vector, b: Vector, along: float) -> float:
    """The fraction of edge a to b at `along` m from a."""
    return along / (b - a).length


def _rear_fraction(a: Vector, b: Vector, x: float) -> float:
    """The fraction of the rear edge a to b (parallel to X) where it crosses x."""
    return (a.x - x) / (a.x - b.x)


def _parapet(parts: MeshParts, params: dict) -> None:
    """The parapet round the platform's edge: on the front a course to the sill with a merlon band over it,
    cut at each embrasure; along the flanks and the rear a full-height wall, left open for the tower and the
    stair."""
    para, emb = params["parapet"], params["embrasure"]
    platform = params["platform"]
    d = _inset(params, platform)
    outer = _outline(params, d)
    inner = _outline(params, d + para["thickness"])
    sill, top = platform + para["sill"], platform + para["height"]
    n = 2 * GUN_COUNT
    for k in range(n):
        a, b = outer[k], outer[k + 1]
        c, e = inner[k], inner[k + 1]
        whole = ((0.0, 1.0), (0.0, 1.0))
        _piece(parts, outer, inner, k, *whole, (platform, sill), "stone", "stone_pale")
        # An even vertex k is plain; the odd one at either end of the edge is an embrasure.
        if k % 2 == 0:
            cut = ((0.0, 1 - _fraction(a, b, emb["throat"] / 2)), (0.0, 1 - _fraction(c, e, emb["inner"] / 2)))
        else:
            cut = ((_fraction(a, b, emb["throat"] / 2), 1.0), (_fraction(c, e, emb["inner"] / 2), 1.0))
        _piece(parts, outer, inner, k, *cut, (sill, top), "stone", "stone_pale")

    tower = params["tower"]["width"] / 2
    sx0, sx1 = params["stair"]["x"]
    for k in (n, n + 2):
        _piece(parts, outer, inner, k, (0.0, 1.0), (0.0, 1.0), (platform, top), "stone", "stone_pale")
    rear = n + 1
    a, b, c, e = outer[rear], outer[rear + 1], inner[rear], inner[rear + 1]
    spans = [(a.x, sx1), (sx0, tower), (-tower, b.x)]
    for x0, x1 in spans:
        ts = ((0.0 if x0 == a.x else _rear_fraction(a, b, x0), 1.0 if x1 == b.x else _rear_fraction(a, b, x1)),
              (0.0 if x0 == a.x else _rear_fraction(c, e, x0), 1.0 if x1 == b.x else _rear_fraction(c, e, x1)))
        _piece(parts, outer, inner, rear, *ts, (platform, top), "stone", "stone_pale")


def _body(parts: MeshParts, params: dict) -> None:
    """The battered stonework: a dark plinth, the wall, the cordon standing out of its head, and the platform."""
    z0, plinth, platform = params["base"], params["plinth"], params["platform"]
    cordon = params["cordon"]
    foot, plinth_top = _outline(params, _inset(params, z0), z0), _outline(params, _inset(params, plinth), plinth)
    wall_top = _outline(params, _inset(params, cordon["z"]), cordon["z"])
    d_cordon = _inset(params, cordon["z"]) - cordon["proud"]
    cordon_low, cordon_high = _outline(params, d_cordon, cordon["z"]), _outline(params, d_cordon, platform)
    _band(parts, foot, plinth_top, "stone_dark")
    _band(parts, plinth_top, wall_top, "stone")
    _ledge(parts, cordon_low, wall_top, "stone_pale", up=False)
    _band(parts, cordon_low, cordon_high, "stone_pale")
    _face(parts, cordon_high, "stone")


def _tower(parts: MeshParts, params: dict) -> None:
    """The magazine tower, rising from the platform with its back flush with the parapet's outer face: a
    corbelled coping, a low crown, a door and slits."""
    t = params["tower"]
    platform = params["platform"]
    back = params["depth"] - _inset(params, platform)
    front = back - t["depth"]
    centre_y = (back + front) / 2
    wall_top = platform + t["height"] - t["coping"]
    stone, pale = palette.swatch_uv("stone"), palette.swatch_uv("stone_pale")
    axis_box(parts, Vector((0.0, centre_y, (platform + wall_top) / 2)),
             Vector((t["width"], t["depth"], wall_top - platform)), SLOT, stone)
    proud = t["coping_proud"]
    coping_size = Vector((t["width"] + 2 * proud, t["depth"] + 2 * proud, t["coping"]))
    axis_box(parts, Vector((0.0, centre_y, wall_top + t["coping"] / 2)), coping_size, SLOT, pale)
    roof = platform + t["height"]
    crown = t["crown"]
    half_w, half_d = t["width"] / 2 + proud - crown / 2, t["depth"] / 2 + proud - crown / 2
    for sx in (-1, 1):
        axis_box(parts, Vector((sx * half_w, centre_y, roof + crown / 2)),
                 Vector((crown, coping_size.y, crown)), SLOT, stone)
    for sy in (-1, 1):
        axis_box(parts, Vector((0.0, centre_y + sy * half_d, roof + crown / 2)),
                 Vector((coping_size.x - 2 * crown, crown, crown)), SLOT, stone)
    door_w, door_h = t["door"]
    proud_feature = 0.08
    axis_box(parts, Vector((0.0, front - proud_feature / 2, platform + door_h / 2)),
             Vector((door_w, proud_feature, door_h)), SLOT, palette.swatch_uv("door"))
    slit_w, slit_h = t["slit"]
    window = palette.swatch_uv("window")
    for sx in (-2.4, 2.4):
        axis_box(parts, Vector((sx, front - proud_feature / 2, platform + t["slit_z"])),
                 Vector((slit_w, proud_feature, slit_h)), SLOT, window)
    for sx in (-1, 1):
        axis_box(parts, Vector((sx * (t["width"] / 2 + proud_feature / 2), centre_y, platform + t["slit_z"])),
                 Vector((proud_feature, slit_w, slit_h)), SLOT, window)


def _stair(parts: MeshParts, params: dict) -> None:
    """A flight of steps down the rear wall from the platform, one solid from the foot of the wall: the profile
    (y, z) is extruded across the stair's width."""
    stair = params["stair"]
    platform = params["platform"]
    x0, x1 = stair["x"]
    n, rise, run = stair["steps"], stair["rise"], stair["run"]
    d_top = _inset(params, params["cordon"]["z"]) - params["cordon"]["proud"]
    y_top = params["depth"] - d_top
    top = platform - stair["top_below"]
    y_in = y_top - 0.3
    tread = [top - i * rise for i in range(n)]
    riser = [y_top + i * run for i in range(1, n + 1)]
    profile = [(y_in, params["base"]), (riser[-1], params["base"]), (riser[-1], tread[-1])]
    for i in range(n - 1, 0, -1):
        profile += [(riser[i - 1], tread[i]), (riser[i - 1], tread[i - 1])]
    profile += [(y_in, tread[0])]
    count = len(profile)
    for i in range(count):
        j = (i + 1) % count
        (ya, za), (yb, zb) = profile[i], profile[j]
        swatch = "stone_pale" if za == zb and yb < ya else "stone"
        _face(parts, [Vector((x1, ya, za)), Vector((x0, ya, za)), Vector((x0, yb, zb)), Vector((x1, yb, zb))], swatch)
    _face(parts, [Vector((x1, y, z)) for y, z in profile], "stone")
    _face(parts, [Vector((x0, y, z)) for y, z in reversed(profile)], "stone")


def _gun_angles() -> list[float]:
    """Each gun's bearing off the front's middle, in radians, from +X (+90 degrees) round to -X: FortGun0 has
    the lowest Unity X, which is the greatest X here."""
    step = 180 / GUN_COUNT
    return [math.radians(90 - step / 2 - step * i) for i in range(GUN_COUNT)]


def _gun_line(params: dict, angle: float) -> tuple[Vector, Vector]:
    """The gun's trunnions and the way it points (level, through its embrasure from the front's centre)."""
    para = params["parapet"]
    d = _inset(params, params["platform"])
    inner_radius = params["radius"] - d - para["thickness"]
    pivot_radius = inner_radius - params["gun_gap"] - props.CARRIAGE_AHEAD
    out = Vector((math.sin(angle), -math.cos(angle), 0.0))
    centre = Vector((0.0, params["radius"], params["platform"] + params["gun_height"]))
    return centre + out * pivot_radius, out


def _guns(params: dict) -> list[tuple[str, MeshParts, Vector, Vector]]:
    """Each gun's name, barrel mesh, trunnions and muzzle; its carriage goes into the stonework."""
    made = []
    for i, angle in enumerate(_gun_angles()):
        pivot, out = _gun_line(params, angle)
        muzzle = pivot + out * (props.BARREL_LENGTH * (1 - props.TRUNNIONS))
        parts, _ = props.barrel(muzzle, out)
        made.append((f"FortGun{i}", parts, pivot, muzzle))
    return made


def check_guns(params: dict) -> None:
    """Raise FortError when a gun's muzzle would stand in the parapet's thickness or past its outer face."""
    d = _inset(params, params["platform"])
    para = params["parapet"]
    outer_radius = params["radius"] - d
    centre = Vector((0.0, params["radius"], 0.0))
    problems = []
    for name, _, _, muzzle in _guns(params):
        reach = (Vector((muzzle.x, muzzle.y, 0.0)) - centre).length
        if reach < outer_radius - para["thickness"]:
            problems.append(f"{name}'s muzzle is {outer_radius - para['thickness'] - reach:.2f} m inside the parapet")
        if reach > outer_radius:
            problems.append(f"{name}'s muzzle is {reach - outer_radius:.2f} m outside the parapet's face")
    if params["gun_height"] - props.BARREL_BREECH / 2 < params["parapet"]["sill"]:
        problems.append("the barrels sit lower than the embrasures' sill")
    if problems:
        raise FortError("; ".join(problems))


def _stonework(params: dict) -> MeshParts:
    parts = MeshParts()
    _body(parts, params)
    _parapet(parts, params)
    _tower(parts, params)
    _stair(parts, params)
    for angle in _gun_angles():
        pivot, out = _gun_line(params, angle)
        props.carriage(parts, pivot, out, Vector((-out.y, out.x, 0.0)), params["platform"])
    return parts


def _shore_height(x: float, y: float) -> float:
    """The probe shore: a beach rising from the waterline to ground about 2 m high behind it."""
    inland = 1.9 + 0.5 * math.sin(x / 17.0) * math.cos(y / 21.0)
    blend = min(1.0, max(0.0, (y - 3.0) / 8.0))
    return blend * blend * (3 - 2 * blend) * inland


def _marks(params: dict) -> MeshParts:
    parts = MeshParts()
    brig = params["brig"]
    cx, cy = brig["at"]
    axis_box(parts, Vector((cx, cy, (brig["freeboard"] - brig["draft"]) / 2)),
             Vector((brig["length"], brig["beam"], brig["freeboard"] + brig["draft"])), "Brig")
    height = params["figure_height"]
    for x, y, z in params["figures"]:
        base = Vector((x, y, _shore_height(x, y) if z is None else z))
        pole(parts, base, base + Vector((0.0, 0.0, height * 0.8)), 0.45, 0.4, FIGURE_SIDES, "Figure")
        pole(parts, base + Vector((0.0, 0.0, height * 0.8)), base + Vector((0.0, 0.0, height)), 0.26, 0.26,
             FIGURE_SIDES, "Figure")
    sx, sy = SEA_EXTENT
    sea = parts.add_verts([Vector(c) for c in ((-sx, -sy, 0.03), (sx, -sy, 0.03), (sx, 3, 0.03), (-sx, 3, 0.03))])
    parts.add_face((sea, sea + 1, sea + 2, sea + 3), "Sea")
    xs = [-45 + SHORE_STEP * i for i in range(int(90 / SHORE_STEP) + 1)]
    ys = [3 + SHORE_STEP * j for j in range(int(40 / SHORE_STEP) + 1)]
    grid = parts.add_verts([Vector((x, y, _shore_height(x, y))) for y in ys for x in xs])
    cols = len(xs)
    for j in range(len(ys) - 1):
        for i in range(cols - 1):
            a = grid + j * cols + i
            parts.add_face((a, a + 1, a + cols + 1, a + cols), "Shore")
    return parts


def _make(name: str, parts: MeshParts, params: dict, origin: Vector | None = None) -> bpy.types.Object:
    return make_object(name, parts, params["preview_rgb"], origin=flip(origin) if origin is not None else None,
                       warp=flip)


def build(params: dict) -> None:
    """Make the fort and its six barrels about the fort's origin."""
    check_guns(params)
    preview_material()
    _make(FORT_NAME, _stonework(params), params)
    for name, parts, pivot, _ in _guns(params):
        _make(name, parts, params, origin=pivot)
    if params["scale_marks"]:
        marks = _make(MARKS_NAME, _marks(params), params)
        marks["probe_only"] = True
        sea = bpy.data.materials["Sea"].node_tree.nodes["Principled BSDF"]
        sea.inputs["Alpha"].default_value = 0.5


def report(params: dict) -> dict:
    """The guns' muzzles in Unity's axes (X to the right of a viewer facing the sea, Y up, Z to sea), metres
    from the fort's origin, FortGun0 first (the lowest X)."""
    return {"guns": [[round(-m.x, 4), round(m.z, 4), round(-m.y, 4)] for _, _, _, m in _guns(params)]}
