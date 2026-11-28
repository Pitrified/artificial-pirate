"""A settlement on a shore: four layouts of small period houses with a storehouse and a tavern, and a pier.

The objects are `Village0` to `Village3` (the layouts, of which the game shows one) and `Pier`, all with
the settlement's frame as their origin: the pier's root at the waterline, -Y out to sea (Unity +Z, so the
game turns it by the settlement's bearing), +Y inland, Z up. Placed together they line up.
One material slot, `Palette`: every face sits on a swatch of the palette texture (builders/palette.py).

The strip behind the beach is 1 to 3 m high and not flat, so each building stands on a stone foundation
from its floor down `foundation_depth`, with a step at its door. Walls are plaster (limewash) or planks,
roofs thatch or shingle, as in the research's English and French colonial houses: Ferryland's 4.5 x 13.3 m
house, Port Royal's 11.6 x 8.2 m timber house. The main proportions only; the village is seen from sea.
A layout is a list of buildings (kind, place, yaw, wall, roof); the footprints, the tracks between them and
the pier's line are checked on every build. `scale_marks` adds, for the probe only, 1.8 m figures, a brig's
box alongside the pier, and the sea and shore; they are never exported.
"""

from __future__ import annotations

import math
from dataclasses import dataclass

import bpy
from mathutils import Vector

from builders import palette
from builders.ship.mesh import MeshParts, axis_box, box, make_object, pole

SLOT = "Palette"
LAYOUT_COUNT = 4
PIER_NAME = "Pier"
MARKS_NAME = "ScaleMarks"

BARREL_SIDES = 8
PILE_SIDES = 6
WELL_SIDES = 8
FIGURE_SIDES = 6
SHORE_STEP = 4.0  # m, the probe shore's grid


def _building(kind: str, x: float, y: float, yaw: float, wall: str, roof: str, **extra) -> dict:
    return {"kind": kind, "at": [x, y], "yaw": yaw, "wall": wall, "roof": roof, **extra}


def _barrels(x: float, y: float, count: int = 3) -> dict:
    return {"kind": "barrels", "at": [x, y], "count": count}


def _well(x: float, y: float) -> dict:
    return {"kind": "well", "at": [x, y]}


# Yaw 0 puts a building's door side toward the sea (-Y), 90 toward +X, -90 toward -X.
PARAMS = {
    "floor_z": 2.0,            # m above the waterline; the strip's ground is 1 to 3 m
    "foundation_depth": 3.0,   # m below the floor, to reach the ground wherever it stands
    "foundation_margin": 0.2,  # m, the foundation's ledge past the walls
    "storey_height": 2.5,      # m, floor to floor
    "eave_overhang": 0.4,      # m, the roof past the long walls
    "gable_overhang": 0.35,    # m, the roof past the end walls
    "proud": 0.1,              # m, doors, windows and posts standing off a wall, so they hold at a distance
    "post": 0.2,               # m, a corner post's section
    "post_top": 0.25,          # m under the eave, so a post does not poke through the roof's edge
    "kinds": {
        # Doors and windows by fraction of the length along the front; windows repeat on each storey.
        "house": {"length": 8.0, "width": 5.0, "storeys": 1, "door": [1.0, 2.0], "door_at": -0.2,
                  "front_windows": [0.15, 0.35], "back_windows": [-0.25, 0.25], "end_window": True,
                  "chimney": True},
        "storehouse": {"length": 13.0, "width": 7.0, "storeys": 1, "door": [2.4, 2.4], "door_at": 0.0,
                       "front_windows": [], "back_windows": [], "end_window": False, "chimney": False},
        "tavern": {"length": 13.0, "width": 8.0, "storeys": 2, "door": [1.3, 2.1], "door_at": -0.1,
                   "front_windows": [-0.35, 0.15, 0.3, 0.42], "back_windows": [-0.3, 0.0, 0.3],
                   "end_window": True, "chimney": True},
    },
    "window": [0.8, 0.9],      # m, width and height
    "window_sill": 0.9,        # m above each floor
    "roofs": {
        "thatch": {"pitch_deg": 48.0, "thickness": 0.35},   # steep and thick: straw sheds water by slope
        "shingle": {"pitch_deg": 38.0, "thickness": 0.12},
    },
    "chimney": 0.8,            # m, square
    "chimney_above_ridge": 0.9,
    "step": {"margin": 0.3, "depth": 0.9},  # m, the step's width past the door each side, and its depth
    "sign": {"arm": 1.1, "board": [0.9, 0.8], "height": 3.3, "beside_door": 1.5},  # m, the tavern's
    "barrel": {"diameter": 0.62, "height": 0.9, "spacing": 0.75},
    "well": {"diameter": 1.8, "height": 0.9, "post_height": 1.7},
    "strip": {"inland_min": 12.0, "inland_max": 62.0, "half_width": 45.0},  # m, where buildings stand
    "track_min": 3.0,          # m between buildings (tracks are 3 to 5 m)
    "track_length": 50.0,      # m inland of the pier's root kept clear, as wide as the pier plus a margin
    "track_clearance": 4.5,    # m each side of the pier's line
    "pier": {
        "inland": 5.0,         # m past the root on land
        "length": 50.0,        # m out from the root, a 34 m brig with room at both ends
        "width": 8.0,
        "deck": 1.5,           # m above the waterline
        "deck_thickness": 0.25,
        "pile_spacing": 5.0,
        "pile_row_x": 3.5,     # m from the middle
        "pile_diameter": 0.45,
        "seabed": -20.0,       # m
        "beam": 0.3,           # m, the crossbeams under the deck and the curbs on it
        "curb_height": 0.2,
        "bollard_height": 0.6,
        "bollard_diameter": 0.36,
        "first_bollard": -5.0,  # m, the nearest to the root; none on land
    },
    "layouts": [
        # A street straight up from the pier, a row each side, the tavern across its end.
        [
            _building("house", -8.2, 16, 90, "plaster", "thatch"),
            _building("house", -8.2, 28, 90, "timber", "shingle"),
            _building("house", -8.2, 40, 90, "plaster_ochre", "thatch"),
            _building("house", 8.2, 16, -90, "timber", "thatch"),
            _building("house", 8.2, 28, -90, "plaster", "shingle"),
            _building("storehouse", 9.7, 42, -90, "timber", "shingle"),
            _building("tavern", 0, 58, 0, "plaster", "thatch"),
            _building("house", -20, 22, 0, "plaster", "thatch"),
            _building("house", -31, 22, 0, "timber", "thatch"),
            _building("house", -20, 36, 0, "plaster", "thatch"),
            _building("house", 21, 22, 0, "plaster_ochre", "thatch"),
            _building("house", 32, 22, 0, "plaster", "shingle"),
            _building("house", 21, 36, 0, "timber", "thatch"),
            _barrels(13.5, 30),
        ],
        # Tavern and storehouse by the pier, houses stepping up the slope on the right at loose angles.
        [
            _building("tavern", -12, 18, 0, "timber", "shingle"),
            _building("storehouse", 14, 17, 0, "plaster", "shingle"),
            _building("house", 29, 18, -8, "timber", "shingle"),
            _building("house", 40, 28, 12, "plaster_ochre", "shingle"),
            _building("house", 14, 31, 14, "timber", "thatch"),
            _building("house", 27, 33, -6, "timber", "shingle"),
            _building("house", 39, 40, 10, "plaster", "thatch"),
            _building("house", 11, 46, 4, "plaster", "shingle"),
            _building("house", 23, 49, -10, "timber", "shingle"),
            _building("house", 35, 54, 8, "plaster_ochre", "thatch"),
            _building("house", -14, 33, 90, "timber", "shingle"),
            _building("house", -14, 45, 80, "plaster", "shingle"),
            _building("house", -27, 28, 5, "timber", "shingle"),
            _well(-20, 41),
        ],
        # Two staggered rows along the shore, broken at the pier's line, the tavern at the right end.
        [
            _building("storehouse", -28, 18, 0, "timber", "shingle"),
            _building("house", -14, 18, 0, "plaster_ochre", "thatch"),
            _building("house", 12, 17, 0, "plaster", "shingle"),
            _building("house", 23, 17, 0, "plaster_ochre", "thatch"),
            _building("tavern", 37.5, 18, 0, "plaster", "shingle"),
            _building("house", -36, 30, 0, "plaster", "shingle"),
            _building("house", -25, 31, 0, "plaster_ochre", "thatch"),
            _building("house", -14, 30, 0, "plaster", "shingle"),
            _building("house", 15, 31, 0, "plaster_ochre", "shingle"),
            _building("house", 26, 30, 0, "plaster", "thatch"),
            _building("house", 37, 32, 0, "plaster_ochre", "shingle"),
            _well(-6.5, 40),
            _barrels(-20, 24),
        ],
        # Three clusters round their own yards, turned this way and that, one by the tavern.
        [
            _building("tavern", 22, 24, -30, "plaster_ochre", "thatch"),
            _building("storehouse", -22, 22, 20, "timber", "thatch"),
            _building("house", -35, 36, 30, "timber", "thatch"),
            _building("house", -22, 48, -10, "plaster", "thatch"),
            _building("house", -10, 36, 70, "plaster_ochre", "thatch"),
            _building("house", 12, 40, -60, "timber", "thatch"),
            _building("house", 28, 45, 30, "plaster", "thatch"),
            _building("house", 38, 31, 100, "plaster_ochre", "thatch"),
            _building("house", 6, 56, 0, "plaster", "thatch"),
            _building("house", -6, 56, 0, "timber", "thatch"),
            _building("house", 20, 58, -20, "plaster_ochre", "shingle"),
            _well(-26, 33),
            _well(25, 37),
        ],
    ],
    "scale_marks": False,      # probe only: figures, a brig's box, the sea and the shore
    "marks_layout": 0,         # the layout whose doors get a figure
    "brig": {"length": 34.0, "beam": 9.0, "freeboard": 3.0, "draft": 3.4, "gap": 0.5, "at": -25.0},
    "figure_height": 1.8,
    "preview_rgb": {"Figure": [0.95, 0.10, 0.85], "Brig": [0.30, 0.38, 0.55], "Sea": [0.10, 0.30, 0.45],
                    "Shore": [0.30, 0.42, 0.22]},
}


class LayoutError(Exception):
    """A layout puts a building where it cannot stand: off the strip, on the pier's line, or too close to another."""


@dataclass(frozen=True)
class Frame:
    """A building's own axes: u along the ridge, v across it, rotated by yaw about its centre."""

    origin: Vector
    yaw: float

    def at(self, u: float, v: float, z: float) -> Vector:
        c, s = math.cos(self.yaw), math.sin(self.yaw)
        return Vector((self.origin.x + u * c - v * s, self.origin.y + u * s + v * c, z))


def _local_box(parts: MeshParts, f: Frame, u: tuple[float, float], v: tuple[float, float],
               z: tuple[float, float], swatch: str) -> None:
    corners = [f.at(uu, vv, zz) for zz in z for vv in v for uu in u]
    box(parts, corners, SLOT, uv=palette.swatch_uv(swatch))


def _prism(parts: MeshParts, f: Frame, profile: list[tuple[float, float]], u0: float, u1: float,
           swatch: str, skip: tuple[int, ...] = ()) -> None:
    """A solid along u of a (v, z) profile given counter-clockwise seen from +u; `skip` leaves out sides."""
    uv = palette.swatch_uv(swatch)
    n = len(profile)
    start = parts.add_verts([f.at(u0, v, z) for v, z in profile], [uv] * n)
    end = parts.add_verts([f.at(u1, v, z) for v, z in profile], [uv] * n)
    for i in range(n):
        if i not in skip:
            j = (i + 1) % n
            parts.add_face((start + i, start + j, end + j, end + i), SLOT)
    parts.add_face(tuple(end + i for i in range(n)), SLOT)
    parts.add_face(tuple(start + i for i in reversed(range(n))), SLOT)


def _post(parts: MeshParts, a: Vector, b: Vector, diameter: float, sides: int, swatch: str,
          caps: bool = True) -> None:
    pole(parts, a, b, diameter, diameter, sides, SLOT, caps=caps, uv=palette.swatch_uv(swatch))


def _kind(params: dict, entry: dict) -> dict:
    """The kind's numbers with the entry's own length and width, if it gives them."""
    kind = dict(params["kinds"][entry["kind"]])
    kind.update({k: entry[k] for k in ("length", "width") if k in entry})
    return kind


def _frame(entry: dict) -> Frame:
    return Frame(Vector((entry["at"][0], entry["at"][1], 0.0)), math.radians(entry["yaw"]))


def _footprint(params: dict, entry: dict) -> list[Vector]:
    """The walls' four corners on the ground plane."""
    kind = _kind(params, entry)
    f = _frame(entry)
    hl, hw = kind["length"] / 2, kind["width"] / 2
    return [f.at(u, v, 0.0) for u, v in ((-hl, -hw), (hl, -hw), (hl, hw), (-hl, hw))]


def _bounds(points: list[Vector]) -> tuple[float, float, float, float]:
    xs, ys = [p.x for p in points], [p.y for p in points]
    return min(xs), max(xs), min(ys), max(ys)


def _prop_footprint(params: dict, entry: dict) -> list[Vector]:
    radius = params["well"]["diameter"] / 2 if entry["kind"] == "well" else params["barrel"]["spacing"] * 2
    x, y = entry["at"]
    return [Vector((x + dx, y + dy, 0.0)) for dx in (-radius, radius) for dy in (-radius, radius)]


def check_layout(params: dict, index: int) -> None:
    """Raise LayoutError, naming every problem, when a layout leaves the strip, crosses the pier's line
    or crowds a track."""
    strip = params["strip"]
    clear = params["track_clearance"]
    problems: list[str] = []
    boxes: list[tuple[str, tuple[float, float, float, float]]] = []
    for n, entry in enumerate(params["layouts"][index]):
        is_prop = entry["kind"] in ("barrels", "well")
        corners = _prop_footprint(params, entry) if is_prop else _footprint(params, entry)
        x0, x1, y0, y1 = _bounds(corners)
        label = f"layout {index} #{n} {entry['kind']} at {entry['at']}"
        if y0 < strip["inland_min"] or y1 > strip["inland_max"] or max(-x0, x1) > strip["half_width"]:
            problems.append(f"{label} leaves the strip (x {x0:.1f} to {x1:.1f}, y {y0:.1f} to {y1:.1f})")
        if x0 < clear and x1 > -clear and y0 < params["track_length"]:
            problems.append(f"{label} stands on the pier's line (|x| < {clear} up to {params['track_length']} m)")
        if not is_prop:
            boxes.append((label, (x0, x1, y0, y1)))
    for i, (name_a, a) in enumerate(boxes):
        for name_b, b in boxes[i + 1:]:
            apart = max(max(a[0] - b[1], b[0] - a[1]), max(a[2] - b[3], b[2] - a[3]))
            if apart < params["track_min"] - 1e-6:
                problems.append(f"{name_a} and {name_b} are {apart:.1f} m apart, under the {params['track_min']} m track")
    if problems:
        raise LayoutError("; ".join(problems))


def _wall_profile(floor: float, eave: float, half_width: float, rise: float) -> list[tuple[float, float]]:
    return [(-half_width, floor), (half_width, floor), (half_width, eave), (0.0, eave + rise), (-half_width, eave)]


def _feature(parts: MeshParts, f: Frame, params: dict, side: str, along: float, z0: float, size: tuple[float, float],
             swatch: str, half: tuple[float, float]) -> None:
    """A door, window or hatch: a box standing `proud` off the wall on a side (front, back, or an end)."""
    hl, hw = half
    p, w, h = params["proud"], size[0] / 2, size[1]
    z = (z0, z0 + h)
    if side == "front":
        _local_box(parts, f, (along - w, along + w), (-hw - p, -hw + 0.02), z, swatch)
    elif side == "back":
        _local_box(parts, f, (along - w, along + w), (hw - 0.02, hw + p), z, swatch)
    elif side == "left":
        _local_box(parts, f, (-hl - p, -hl + 0.02), (along - w, along + w), z, swatch)
    else:
        _local_box(parts, f, (hl - 0.02, hl + p), (along - w, along + w), z, swatch)


def _windows(parts: MeshParts, f: Frame, params: dict, kind: dict, floor: float) -> None:
    half = (kind["length"] / 2, kind["width"] / 2)
    for storey in range(kind["storeys"]):
        z0 = floor + storey * params["storey_height"] + params["window_sill"]
        fronts = list(kind["front_windows"])
        if storey:
            fronts.append(kind["door_at"])  # the door's own place has a window above it
        for side, fractions in (("front", fronts), ("back", kind["back_windows"])):
            for fraction in fractions:
                _feature(parts, f, params, side, fraction * kind["length"], z0, params["window"], "window", half)
        if kind["end_window"]:
            for side in ("left", "right"):
                _feature(parts, f, params, side, 0.0, z0, params["window"], "window", half)


def _framing(parts: MeshParts, f: Frame, params: dict, kind: dict, floor: float, eave: float) -> None:
    """Corner posts and a beam between storeys, in dark timber standing off the wall."""
    hl, hw = kind["length"] / 2, kind["width"] / 2
    p, post = params["proud"] * 0.8, params["post"]
    z = (floor, eave - params["post_top"])
    for su in (-1, 1):
        for sv in (-1, 1):
            u = sorted((su * (hl - post), su * (hl + p)))
            v = sorted((sv * (hw - post), sv * (hw + p)))
            _local_box(parts, f, tuple(u), tuple(v), z, "timber_dark")
    for storey in range(1, kind["storeys"]):
        belt = floor + storey * params["storey_height"]
        for sv in (-1, 1):
            v = sorted((sv * hw, sv * (hw + p)))
            _local_box(parts, f, (-hl, hl), tuple(v), (belt - 0.15, belt + 0.15), "timber_dark")


def _door_and_step(parts: MeshParts, f: Frame, params: dict, kind: dict, floor: float) -> None:
    half = (kind["length"] / 2, kind["width"] / 2)
    along = kind["door_at"] * kind["length"]
    door_w, door_h = kind["door"]
    _feature(parts, f, params, "front", along, floor, (door_w, door_h), "door", half)
    reach = door_w / 2 + params["step"]["margin"]
    _local_box(parts, f, (along - reach, along + reach), (-half[1] - params["step"]["depth"], -half[1]),
               (floor - params["foundation_depth"], floor), "stone")


def _chimney(parts: MeshParts, f: Frame, params: dict, kind: dict, ridge: float) -> None:
    c = params["chimney"] / 2
    u = kind["length"] / 2 - 1.0 - c
    _local_box(parts, f, (u - c, u + c), (-c, c), (ridge - 1.5, ridge + params["chimney_above_ridge"]), "stone")


def _sign(parts: MeshParts, f: Frame, params: dict, kind: dict, floor: float) -> None:
    sign = params["sign"]
    hw = kind["width"] / 2
    u = kind["door_at"] * kind["length"] + kind["door"][0] / 2 + sign["beside_door"]
    top = floor + sign["height"]
    _local_box(parts, f, (u - 0.06, u + 0.06), (-hw - sign["arm"], -hw), (top, top + 0.1), "timber_dark")
    board_w, board_h = sign["board"]
    _local_box(parts, f, (u - 0.05, u + 0.05), (-hw - sign["arm"] + 0.1, -hw - sign["arm"] + 0.1 + board_w),
               (top - board_h, top), "brass")


def _roof(parts: MeshParts, f: Frame, params: dict, kind: dict, roof: dict, eave: float, rise: float) -> None:
    hw = kind["width"] / 2
    reach = hw + params["eave_overhang"]
    pitch = math.tan(math.radians(roof["pitch_deg"]))
    edge = eave - params["eave_overhang"] * pitch
    top = eave + rise
    t = roof["thickness"]
    profile = [(reach, edge - t), (reach, edge), (0.0, top), (-reach, edge), (-reach, edge - t), (0.0, top - t)]
    half = kind["length"] / 2 + params["gable_overhang"]
    _prism(parts, f, profile, -half, half, roof["name"])


def _build_house(parts: MeshParts, params: dict, entry: dict) -> None:
    kind = _kind(params, entry)
    f = _frame(entry)
    floor = params["floor_z"]
    hl, hw = kind["length"] / 2, kind["width"] / 2
    eave = floor + kind["storeys"] * params["storey_height"]
    roof = {**params["roofs"][entry["roof"]], "name": entry["roof"]}
    rise = hw * math.tan(math.radians(roof["pitch_deg"]))

    margin = params["foundation_margin"]
    _local_box(parts, f, (-hl - margin, hl + margin), (-hw - margin, hw + margin),
               (floor - params["foundation_depth"], floor), "stone")
    _prism(parts, f, _wall_profile(floor, eave, hw, rise), -hl, hl, entry["wall"], skip=(0,))
    _roof(parts, f, params, kind, roof, eave, rise)
    _framing(parts, f, params, kind, floor, eave)
    _door_and_step(parts, f, params, kind, floor)
    _windows(parts, f, params, kind, floor)
    if kind["chimney"]:
        _chimney(parts, f, params, kind, eave + rise)
    if entry["kind"] == "storehouse":
        _feature(parts, f, params, "left", 0.0, eave + 0.3, (0.9, 1.0), "door", (hl, hw))
        _feature(parts, f, params, "right", 0.0, eave + 0.3, (0.9, 1.0), "door", (hl, hw))
    if entry["kind"] == "tavern":
        _sign(parts, f, params, kind, floor)


def _build_barrels(parts: MeshParts, params: dict, entry: dict) -> None:
    barrel = params["barrel"]
    floor = params["floor_z"]
    x, y = entry["at"]
    count = entry["count"]
    spacing = barrel["spacing"]
    length = count * spacing
    axis_box(parts, Vector((x, y, floor - params["foundation_depth"] / 2)),
             Vector((length + 0.4, spacing + 0.4, params["foundation_depth"])), SLOT, palette.swatch_uv("stone"))
    for i in range(count):
        base = Vector((x + (i - (count - 1) / 2) * spacing, y, floor))
        _post(parts, base, base + Vector((0.0, 0.0, barrel["height"])), barrel["diameter"], BARREL_SIDES, "timber_dark")


def _build_well(parts: MeshParts, params: dict, entry: dict) -> None:
    well = params["well"]
    floor = params["floor_z"]
    x, y = entry["at"]
    rim = floor + well["height"]
    _post(parts, Vector((x, y, floor - params["foundation_depth"])), Vector((x, y, rim)), well["diameter"],
          WELL_SIDES, "stone")
    top = rim + well["post_height"]
    for side in (-1, 1):
        _post(parts, Vector((x, y + side * well["diameter"] * 0.4, rim)),
              Vector((x, y + side * well["diameter"] * 0.4, top)), 0.15, 4, "timber_dark")
    axis_box(parts, Vector((x, y, top)), Vector((0.15, well["diameter"] * 0.8 + 0.3, 0.15)), SLOT,
             palette.swatch_uv("timber_dark"))


def _build_pier(params: dict) -> MeshParts:
    pier = params["pier"]
    parts = MeshParts()
    half = pier["width"] / 2
    y_in, y_out = pier["inland"], -pier["length"]
    top = pier["deck"]
    under = top - pier["deck_thickness"]
    dark = palette.swatch_uv("pier_pile")
    f = Frame(Vector((0.0, 0.0, 0.0)), 0.0)

    _local_box(parts, f, (-half, half), (y_out, y_in), (under, top), "pier_wood")
    beam = pier["beam"]
    for sign in (-1, 1):
        edge = sorted((sign * half, sign * (half - beam)))
        _local_box(parts, f, tuple(edge), (y_out, y_in), (top, top + pier["curb_height"]), "pier_pile")

    rows = round((y_in - y_out) / pier["pile_spacing"])
    for k in range(rows + 1):
        y = y_in - k * pier["pile_spacing"]
        _local_box(parts, f, (-half, half), (y - beam / 2, y + beam / 2), (under - beam, under), "pier_pile")
        for sign in (-1, 1):
            x = sign * pier["pile_row_x"]
            _post(parts, Vector((x, y, pier["seabed"])), Vector((x, y, under)), pier["pile_diameter"],
                  PILE_SIDES, "pier_pile", caps=False)
            if y <= pier["first_bollard"]:
                base = Vector((sign * (half - beam / 2), y, top))
                pole(parts, base, base + Vector((0.0, 0.0, pier["bollard_height"])), pier["bollard_diameter"],
                     pier["bollard_diameter"] * 0.85, PILE_SIDES, SLOT, uv=dark)
    return parts


def _object_name(index: int) -> str:
    return f"Village{index}"


def _preview_material() -> None:
    """The probe's Palette material shows the palette texture, point filtered like Unity's."""
    from textures import TEXTURES_DIR  # noqa: PLC0415 - build.py puts this folder on the path

    mat = bpy.data.materials.new(SLOT)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    image = nodes.new("ShaderNodeTexImage")
    image.image = bpy.data.images.load(str(TEXTURES_DIR / "T_Palette.png"))
    image.interpolation = "Closest"
    mat.node_tree.links.new(image.outputs["Color"], nodes["Principled BSDF"].inputs["Base Color"])


def _ground_height(x: float, y: float) -> float:
    """The probe shore: a beach rising from the waterline to a strip 1 to 3 m high, not flat."""
    inland = 1.9 + 0.9 * math.sin(x / 17.0) * math.cos(y / 21.0)
    blend = min(1.0, max(0.0, (y - 3.0) / 8.0))
    return blend * blend * (3 - 2 * blend) * inland


def _marks(params: dict) -> MeshParts:
    parts = MeshParts()
    brig = params["brig"]
    pier = params["pier"]
    x0 = pier["width"] / 2 + brig["gap"]
    y_mid = brig["at"]
    axis_box(parts, Vector((x0 + brig["beam"] / 2, y_mid, (brig["freeboard"] - brig["draft"]) / 2)),
             Vector((brig["beam"], brig["length"], brig["freeboard"] + brig["draft"])), "Brig")

    stands = [Vector((1.0, -12.0, pier["deck"]))]
    for entry in params["layouts"][params["marks_layout"]]:
        if entry["kind"] in ("house", "storehouse", "tavern"):
            kind = _kind(params, entry)
            f = _frame(entry)
            stands.append(f.at(kind["door_at"] * kind["length"], -kind["width"] / 2 - 0.5, params["floor_z"]))
    height = params["figure_height"]
    for p in stands:
        pole(parts, p, p + Vector((0.0, 0.0, height * 0.8)), 0.45, 0.4, FIGURE_SIDES, "Figure")
        pole(parts, p + Vector((0.0, 0.0, height * 0.8)), p + Vector((0.0, 0.0, height)), 0.26, 0.26,
             FIGURE_SIDES, "Figure")

    sea = parts.add_verts([Vector(c) for c in ((-70, -60, 0.03), (70, -60, 0.03), (70, 3, 0.03), (-70, 3, 0.03))])
    parts.add_face((sea, sea + 1, sea + 2, sea + 3), "Sea")
    xs = [-60 + SHORE_STEP * i for i in range(int(120 / SHORE_STEP) + 1)]
    ys = [3 + SHORE_STEP * j for j in range(int(72 / SHORE_STEP) + 1)]
    grid = parts.add_verts([Vector((x, y, _ground_height(x, y))) for y in ys for x in xs])
    cols = len(xs)
    for j in range(len(ys) - 1):
        for i in range(cols - 1):
            a = grid + j * cols + i
            parts.add_face((a, a + 1, a + cols + 1, a + cols), "Shore")
    return parts


def check_all(params: dict) -> None:
    for index in range(LAYOUT_COUNT):
        check_layout(params, index)


def _flip(v: Vector) -> Vector:
    """make_object turns its parts half round for the ships (bow to -Y); turning them first undoes it here."""
    return Vector((-v.x, -v.y, v.z))


def _make(name: str, parts: MeshParts, params: dict) -> bpy.types.Object:
    return make_object(name, parts, params["preview_rgb"], warp=_flip)


def build(params: dict) -> None:
    """Make Village0 to Village3 and the Pier, all about the settlement's origin."""
    if len(params["layouts"]) != LAYOUT_COUNT:
        msg = f"{LAYOUT_COUNT} layouts are needed, got {len(params['layouts'])}"
        raise LayoutError(msg)
    check_all(params)
    _preview_material()
    builders = {"house": _build_house, "storehouse": _build_house, "tavern": _build_house,
                "barrels": _build_barrels, "well": _build_well}
    for index, layout in enumerate(params["layouts"]):
        parts = MeshParts()
        for entry in layout:
            builders[entry["kind"]](parts, params, entry)
        _make(_object_name(index), parts, params)
    _make(PIER_NAME, _build_pier(params), params)
    if params["scale_marks"]:
        marks = _make(MARKS_NAME, _marks(params), params)
        marks["probe_only"] = True
        sea = bpy.data.materials["Sea"].node_tree.nodes["Principled BSDF"]
        sea.inputs["Alpha"].default_value = 0.5


def report(params: dict) -> dict:
    """Buildings per layout, and how far the village reaches."""
    out = []
    for layout in params["layouts"]:
        corners = [c for e in layout if e["kind"] in params["kinds"] for c in _footprint(params, e)]
        x0, x1, y0, y1 = _bounds(corners) if corners else (0, 0, 0, 0)
        out.append({"buildings": sum(e["kind"] in params["kinds"] for e in layout),
                    "x_m": [round(x0, 1), round(x1, 1)], "y_m": [round(y0, 1), round(y1, 1)]})
    return {"layouts": out}
