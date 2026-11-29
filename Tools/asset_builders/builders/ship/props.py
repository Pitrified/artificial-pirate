"""People and things on deck, coloured from the palette texture (one slot, Palette): cannons run
out at the gun ports (the carriages on deck, each barrel its own object turning about its trunnions), crew, a stern lantern whose glass glows in its own slot (LanternGlass); and the
flag, its own object for its waving material.

Type keys (optional): crew, a list of [t (fraction from the stern), x (fraction of the half beam)];
manned_yards, how many of each mast's lowest yards sailors stand along at anchor.
"""

from __future__ import annotations

from mathutils import Vector

from builders.palette import swatch_uv
from builders.ship.fittings import Port, chase_port_centres, gun_port_centres
from builders.ship.hull import bulwark_inner, deck_height, rail_height, transom_y
from builders.ship.mesh import MeshParts, axis_box, oriented_box, pole, ring, rope
from builders.ship.rig import Mast, yard_ends

BARREL_LENGTH = 1.8
BARREL_OUT = 0.35
TRUNNIONS = 0.4  # of the barrel's length from the breech
BARREL_BREECH = 0.34  # m, across
BARREL_MUZZLE = 0.24  # m, across
BARREL_SIDES = 10
BARREL_RINGS = (0.1, 0.55, 0.96)  # of the length from the breech
RING_PROUD = 0.035  # m, how far a ring stands out of the barrel
RING_LENGTH = 0.07
KNOB = 0.14  # m, the knob behind the breech, across and long
TRUNNION_PIN = 0.1  # m, across

CARRIAGE_LENGTH = 1.1  # m, along the barrel
CARRIAGE_WIDTH = 0.66  # m, across the cheeks' outsides
CARRIAGE_AHEAD = 0.3  # m, the carriage's front ahead of the trunnions
CHEEK = 0.09  # m, thick
CHEEK_STEPS = (1.0, 0.75, 0.5)  # each step's height, of the front's, front to rear
TRUCK = 0.15  # m, radius
TRUCK_WIDTH = 0.08
TRUCK_SIDES = 8
AXLE = 0.12  # m, an axletree's side
AXLE_IN = 0.15  # m, the axles in from the carriage's ends

FIGURE_HEIGHT = 1.75
YARD_BEHIND = 0.5  # m: a sailor manning a yard stands this far aft of it
YARD_FOOT_BELOW = 1.25  # m: his footrope under the yard
YARD_CLEAR_OF_MAST = 1.5  # m, from the mast to the first sailor on a yard
YARD_SPACING = 2.5  # m between sailors on a yard
FOOTROPE = 0.05
SHIRTS = ("shirt_white", "shirt_red", "shirt_blue")
SKINS = ("skin", "skin_dark")

LANTERN_POST = 1.0
LANTERN = Vector((0.35, 0.35, 0.5))
LANTERN_FRAME = 0.04
LANTERN_PLATE = 0.05
LANTERN_CAP = 0.25

FLAG_COLUMNS = 10
FLAG_ROWS = 5
FLAG_OF_LENGTH = 0.11
FLAG_MAX_LENGTH = 4.5  # m: past a brig's, a flag stays this size
FLAG_ASPECT = 0.65
FLAGSTAFF_CLEAR = 0.3  # m, between the masthead and the flag's foot
FLAGSTAFF_ABOVE = 0.2  # m, of staff above the flag's head
FLAGSTAFF_DIAMETER = 0.1


def _y(p: dict, t: float) -> float:
    return (t - 0.5) * p["length"]


def muzzle_at(port: Port) -> Vector:
    """The centre of a barrel's mouth, run out through its port."""
    return port.centre + port.out * BARREL_OUT


def trunnions(muzzle: Vector, along: Vector) -> Vector:
    """The point a barrel turns about, from its muzzle and the way it points."""
    return muzzle - along * (BARREL_LENGTH * (1 - TRUNNIONS))


def _trunnions(port: Port) -> Vector:
    """The point a gun's barrel turns about."""
    return trunnions(muzzle_at(port), port.out)


def carriage(parts: MeshParts, pivot: Vector, along: Vector, across: Vector, floor: float) -> None:
    """A truck carriage for a barrel turning about `pivot`, pointing level along `along`, on a floor at z:
    two cheeks stepped down toward the breech up to the trunnions, a bed between them, two axletrees and
    four trucks. `across` is the unit vector its width runs along, square to `along`."""
    wood = swatch_uv("carriage")
    ax, ay, bx, by = along.x, along.y, across.x, across.y
    front_x, front_y = pivot.x + ax * CARRIAGE_AHEAD, pivot.y + ay * CARRIAGE_AHEAD
    axle_z = floor + TRUCK
    for back in (AXLE_IN, CARRIAGE_LENGTH - AXLE_IN):
        x, y = front_x - ax * back, front_y - ay * back
        oriented_box(parts, Vector((x, y, axle_z)), along, across,
                     Vector((AXLE, CARRIAGE_WIDTH + 2 * TRUCK_WIDTH, AXLE)), "Palette", wood)
        for side in (-1.0, 1.0):
            wx = x + bx * (side * (CARRIAGE_WIDTH + TRUCK_WIDTH) / 2)
            wy = y + by * (side * (CARRIAGE_WIDTH + TRUCK_WIDTH) / 2)
            pole(parts, Vector((wx - bx * (TRUCK_WIDTH / 2), wy - by * (TRUCK_WIDTH / 2), axle_z)),
                 Vector((wx + bx * (TRUCK_WIDTH / 2), wy + by * (TRUCK_WIDTH / 2), axle_z)),
                 2 * TRUCK, 2 * TRUCK, TRUCK_SIDES, "Palette", uv=wood)
    base = axle_z - AXLE / 2
    rise = pivot.z - base
    step = CARRIAGE_LENGTH / len(CHEEK_STEPS)
    for side in (-1.0, 1.0):
        offset = side * (CARRIAGE_WIDTH - CHEEK) / 2
        for k, height in enumerate(CHEEK_STEPS):
            x = front_x - ax * ((k + 0.5) * step) + bx * offset
            y = front_y - ay * ((k + 0.5) * step) + by * offset
            oriented_box(parts, Vector((x, y, base + rise * height / 2)), along, across,
                         Vector((step, CHEEK, rise * height)), "Palette", wood)
    bed = Vector((front_x - ax * (CARRIAGE_LENGTH / 2), front_y - ay * (CARRIAGE_LENGTH / 2), base + AXLE * 1.5))
    oriented_box(parts, bed, along, across, Vector((CARRIAGE_LENGTH, CARRIAGE_WIDTH - 2 * CHEEK, AXLE)),
                 "Palette", wood)


def cannons(parts: MeshParts, p: dict) -> None:
    """A truck carriage under each gun of an open row, in the hull. A covered row's carriages are below,
    out of sight."""
    for gun in gun_port_centres(p):
        if not gun.open or not gun.armed:
            continue
        carriage(parts, _trunnions(gun), gun.out, Vector((0.0, 1.0, 0.0)), deck_height(p, gun.t))


def _named(p: dict) -> list[tuple[str, Port]]:
    """Each gun with its name: GunStarboard<i> and GunPort<i> along the broadsides, then GunBow<i> and
    GunStern<i>."""
    named, count = [], {}
    for port in gun_port_centres(p) + chase_port_centres(p):
        if not port.armed:
            continue
        battery = ("Starboard" if port.side > 0 else "Port") if port.side else ("Bow" if port.out.y > 0 else "Stern")
        named.append((f"Gun{battery}{count.get(battery, 0)}", port))
        count[battery] = count.get(battery, 0) + 1
    return named


def battery_muzzles(p: dict, battery: str) -> list[Vector]:
    """The muzzles of one battery's guns (Starboard, Bow or Stern), in order."""
    return [muzzle_at(port) for name, port in _named(p) if name.rstrip("0123456789") == f"Gun{battery}"]


def barrel(muzzle: Vector, along: Vector, open_row: bool = True) -> tuple[MeshParts, Vector]:
    """A gun's barrel and its trunnions, the point it turns about. It tapers to the muzzle, with rings, a
    knob behind the breech and the trunnion pins that rest on the carriage's cheeks. Behind a covered
    row's port (`open_row` false) only the muzzle shows: its barrel keeps the muzzle's ring alone."""
    iron = swatch_uv("iron")
    breech = muzzle - along * BARREL_LENGTH
    parts = MeshParts()
    pole(parts, breech, muzzle, BARREL_BREECH, BARREL_MUZZLE, BARREL_SIDES, "Palette", uv=iron)
    for at in BARREL_RINGS if open_row else BARREL_RINGS[-1:]:
        d = BARREL_BREECH + (BARREL_MUZZLE - BARREL_BREECH) * at + 2 * RING_PROUD
        centre = breech + along * BARREL_LENGTH * at
        pole(parts, centre - along * (RING_LENGTH / 2), centre + along * (RING_LENGTH / 2), d, d, BARREL_SIDES,
             "Palette", uv=iron)
    pivot = trunnions(muzzle, along)
    if open_row:
        pole(parts, breech - along * KNOB, breech, KNOB * 0.6, KNOB, BARREL_SIDES, "Palette", uv=iron)
        pins = Vector((-along.y, along.x, 0.0)) * (CARRIAGE_WIDTH / 2 - CHEEK / 2)
        pole(parts, pivot - pins, pivot + pins, TRUNNION_PIN, TRUNNION_PIN, TRUCK_SIDES, "Palette", uv=iron)
    return parts, pivot


def barrels(p: dict) -> list[tuple[str, MeshParts, Vector]]:
    """Each gun's barrel: its name, its mesh and its trunnions."""
    made = []
    for name, port in _named(p):
        parts, pivot = barrel(muzzle_at(port), port.out, port.open)
        made.append((name, parts, pivot))
    return made


def _figure(parts: MeshParts, foot: Vector, facing: float, shirt: str, skin: str) -> None:
    """A standing sailor, about 1.75 m: legs, a body, arms hanging, a head and a hat."""
    h = FIGURE_HEIGHT
    trousers, hat = swatch_uv("trousers"), swatch_uv("hat")
    for x in (-0.12, 0.12):
        axis_box(parts, foot + Vector((x, 0.0, h * 0.25)), Vector((0.16, 0.18, h * 0.5)), "Palette", trousers)
    hips, shoulders = foot + Vector((0.0, 0.0, h * 0.5)), foot + Vector((0.0, 0.0, h * 0.8))
    pole(parts, hips, shoulders, 0.42, 0.5, 6, "Palette", uv=swatch_uv(shirt))
    for x in (-0.3, 0.3):
        hand = foot + Vector((x * 1.1, 0.06 * facing, h * 0.5))
        pole(parts, shoulders + Vector((x, 0.0, -0.05)), hand, 0.13, 0.11, 4, "Palette", uv=swatch_uv(skin))
    neck = shoulders + Vector((0.0, 0.0, 0.05))
    pole(parts, neck, neck + Vector((0.0, 0.0, 0.25)), 0.24, 0.22, 6, "Palette", uv=swatch_uv(skin))
    brim = neck + Vector((0.0, 0.0, 0.25))
    pole(parts, brim, brim + Vector((0.0, 0.0, 0.05)), 0.42, 0.42, 6, "Palette", uv=hat)
    pole(parts, brim, brim + Vector((0.0, 0.0, 0.16)), 0.26, 0.22, 6, "Palette", uv=hat)


def man_yards(per_mast: list[MeshParts], p: dict, masts: list[Mast]) -> None:
    """At anchor, sailors along the lowest manned_yards yards of each mast, standing on footropes behind
    the yard with their chests at it, clear of the sail furled on and before it."""
    count = p.get("manned_yards", 0)
    i = 0
    for parts, mast in zip(per_mast, masts, strict=True):
        for yard in mast.spec["yards"][:count]:
            port_end, starboard_end = yard_ends(mast, yard, 0.0)
            half = yard["length"] / 2
            back = Vector((0.0, -YARD_BEHIND, -YARD_FOOT_BELOW))
            for end in (port_end, starboard_end):
                centre = (port_end + starboard_end) / 2
                rope(parts, [end + back, centre + back], FOOTROPE, "Tar")
                steps = int((half - YARD_CLEAR_OF_MAST) / YARD_SPACING)
                for k in range(steps):
                    foot = centre.lerp(end, (YARD_CLEAR_OF_MAST + k * YARD_SPACING) / half) + back
                    _figure(parts, foot, 1.0, SHIRTS[i % len(SHIRTS)], SKINS[i % len(SKINS)])
                    i += 1


def crew(parts: MeshParts, p: dict) -> None:
    for i, (t, x) in enumerate(p.get("crew", [])):
        foot = Vector((x * bulwark_inner(p, t), _y(p, t), deck_height(p, t)))
        _figure(parts, foot, 1.0 if i % 2 else -1.0, SHIRTS[i % len(SHIRTS)], SKINS[i % len(SKINS)])


def lantern(parts: MeshParts, p: dict) -> None:
    """On a post at the taffrail: glass panes in an iron frame of corner posts, plates and a bar across
    each side, under a brass cap with a ring."""
    iron, brass = swatch_uv("iron"), swatch_uv("brass")
    top = rail_height(p, 0.0) + 0.45
    base = Vector((0.0, transom_y(p, top) + 0.1, top))
    lamp = base + Vector((0.0, 0.0, LANTERN.z / 2 + LANTERN_POST))
    pole(parts, base, lamp - Vector((0.0, 0.0, LANTERN.z / 2)), 0.1, 0.1, 8, "Palette", uv=iron)
    axis_box(parts, lamp, LANTERN - Vector((LANTERN_FRAME, LANTERN_FRAME, 0.0)), "LanternGlass")
    half = LANTERN / 2
    for x in (-half.x, half.x):
        for y in (-half.y, half.y):
            axis_box(parts, lamp + Vector((x, y, 0.0)), Vector((LANTERN_FRAME, LANTERN_FRAME, LANTERN.z)), "Palette", iron)
    for z in (-half.z, half.z):
        plate = Vector((LANTERN.x + LANTERN_FRAME * 2, LANTERN.y + LANTERN_FRAME * 2, LANTERN_PLATE))
        axis_box(parts, lamp + Vector((0.0, 0.0, z)), plate, "Palette", iron)
    bar = LANTERN_FRAME / 2
    axis_box(parts, lamp, Vector((LANTERN.x, LANTERN.y + bar, bar)), "Palette", iron)
    axis_box(parts, lamp, Vector((LANTERN.x + bar, LANTERN.y, bar)), "Palette", iron)
    cap = lamp + Vector((0.0, 0.0, half.z + LANTERN_PLATE / 2))
    pole(parts, cap, cap + Vector((0.0, 0.0, LANTERN_CAP)), LANTERN.x * 1.2, 0.06, 8, "Palette", uv=brass)
    ring(parts, cap + Vector((0.0, 0.0, LANTERN_CAP + 0.06)), Vector((1.0, 0.0, 0.0)), 0.06, 0.02, 8, "Palette", sides=4, uv=brass)


def place(parts: MeshParts, p: dict) -> None:
    cannons(parts, p)
    crew(parts, p)
    lantern(parts, p)


def _flag_size(p: dict) -> tuple[float, float]:
    length = min(p["length"] * FLAG_OF_LENGTH, FLAG_MAX_LENGTH)
    return length, length * FLAG_ASPECT


def flagstaff(parts: MeshParts, p: dict, head: Vector) -> None:
    """A staff standing on the masthead, the flag hoisted on it clear of the yards and sails below."""
    _, height = _flag_size(p)
    top = head + Vector((0.0, 0.0, FLAGSTAFF_CLEAR + height + FLAGSTAFF_ABOVE))
    pole(parts, head, top, FLAGSTAFF_DIAMETER, FLAGSTAFF_DIAMETER * 0.7, 6, "Spar")


def flag(parts: MeshParts, p: dict, head: Vector, downwind: Vector) -> None:
    """A flat flag on the masthead's staff, its fly streaming downwind; UV u runs hoist to fly, v foot to head."""
    length, height = _flag_size(p)
    fly = Vector((downwind.x, downwind.y, 0.0)).normalized() * length
    top = head + Vector((0.0, 0.0, FLAGSTAFF_CLEAR + height))
    grid, uvs = [], []
    for row in range(FLAG_ROWS + 1):
        v = row / FLAG_ROWS
        for col in range(FLAG_COLUMNS + 1):
            u = col / FLAG_COLUMNS
            grid.append(top - Vector((0.0, 0.0, height * (1 - v))) + fly * u)
            uvs.append((u, v))
    s = parts.add_verts(grid, uvs)
    width = FLAG_COLUMNS + 1
    for row in range(FLAG_ROWS):
        for col in range(FLAG_COLUMNS):
            parts.add_face((s + row * width + col, s + row * width + col + 1,
                            s + (row + 1) * width + col + 1, s + (row + 1) * width + col), "Flag", smooth=True)
