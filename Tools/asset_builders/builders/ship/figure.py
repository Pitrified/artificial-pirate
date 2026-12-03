"""A sailor: a pose is a skeleton of joints, and the body is built over it, so any pose takes the same
parts. Smooth tubes of a few sides between the joints (legs, body, arms, neck, head), shoes or bare feet,
every face on a swatch of the palette in one slot. His dress is mixed per sailor: a tricorne, a round hat,
a bandana, a knit cap or his own hair; a shirt, a waistcoat or a coat; a sash and a neckerchief or not;
slops, breeches and stockings, or breeches and boots; a beard on some. About 400 to 600 triangles.

A skeleton is in the sailor's own frame: x to his right, y ahead, z up, origin between his feet.
"""

from __future__ import annotations

import math
from dataclasses import dataclass

from mathutils import Vector

from builders.palette import swatch_uv
from builders.ship.mesh import UV, MeshParts, oriented_box, pole

SLOT = "Palette"
LIMB_SIDES = 6
BODY_SIDES = 8
HAND_SIDES = 4
UP = Vector((0.0, 0.0, 1.0))

# Half widths (across) and half depths (front to back) of the body's sections, m, from a 1.75 m man.
CROTCH = (0.15, 0.10)
HIPS = (0.17, 0.115)
WAIST = (0.155, 0.105)
CHEST = (0.18, 0.125)
SHOULDERS = (0.18, 0.10)
NECK_BASE = (0.07, 0.06)
UPPER_ARM, ELBOW, WRIST = 0.058, 0.048, 0.04  # m, the sleeve's half width
COAT_SLEEVE = 1.12  # a coat's sleeve over a shirt's
HAND = (0.045, 0.022)  # m, half the palm's width and thickness
NECK = 0.05  # m, half across

# The legs' half widths at thigh, knee and ankle (m), by what is on them.
SLOPS = (0.09, 0.068, 0.078)  # loose, wider at the foot
BREECHES = (0.085, 0.058, 0.045)  # breeches to the knee, stockings under
BOOTS = (0.085, 0.075, 0.062)  # breeches into boots with a cuff at the knee
SHOE = Vector((0.24, 0.09, 0.05))  # m, length, width, height
BOOT = Vector((0.26, 0.11, 0.08))
BARE_FOOT = Vector((0.23, 0.085, 0.04))
SHOE_AHEAD = 0.05  # m, of the foot's centre ahead of the ankle

SKIRT = ((0.19, 0.14), (0.23, 0.18))  # a coat's skirt at the crotch and at its hem, half width and depth
SKIRT_HEM = 2.1  # the hem below the waist, in waist-to-crotch lengths
SASH = 1.07  # over the body's width there
SASH_TAIL = 0.28  # m, hanging at his left hip
KERCHIEF = ((0.085, 0.075), (0.065, 0.06), 0.06)  # at the shoulders and up the neck, and how high

# The head from chin to crown: height over the chin, half width, half depth, ahead of the neck (m).
HEAD = ((0.0, 0.05, 0.05, 0.03), (0.05, 0.07, 0.085, 0.015), (0.13, 0.08, 0.095, 0.01),
        (0.20, 0.072, 0.085, 0.0), (0.24, 0.04, 0.05, -0.005))
NOSE = 0.03  # m, out of the face
# Shells over the head, in the same rows: hair to the forehead, a bandana, a knit cap, a beard.
HAIR = ((0.15, 0.086, 0.102, -0.003), (0.21, 0.077, 0.091, -0.006), (0.255, 0.04, 0.05, -0.01))
QUEUE = ((0.12, -0.095), (-0.06, -0.115), 0.022)  # a pigtail from the nape: top, end (height, ahead), radius
BANDANA = ((0.14, 0.085, 0.1, 0.0), (0.21, 0.079, 0.093, -0.006), (0.255, 0.042, 0.052, -0.01))
KNOT = ((0.16, -0.1), (0.08, -0.17))  # the bandana's knot at the back and its tail's end
CAP = ((0.14, 0.086, 0.101, 0.0), (0.22, 0.08, 0.09, -0.012), (0.29, 0.05, 0.055, -0.03), (0.315, 0.015, 0.015, -0.04))
BEARD = ((-0.025, 0.04, 0.04, 0.045), (0.03, 0.075, 0.09, 0.02), (0.085, 0.083, 0.098, 0.012))
HAT_AT = 0.17  # m over the chin, where a hat's brim sits
ROUND_HAT = ((0.3, 0.02), (0.19, 0.17, 0.11))  # brim across and thick; crown across at the brim, the top, high
TRICORNE = ((0.095, 0.0), (0.215, 0.025), (0.12, 0.1), (0.18, 0.16, 0.09))  # inner ring, corners, cocked
# sides (radius, height), crown (across at the brim, the top, high); the front corner points ahead.

SKINS = ("skin", "skin_mid", "skin_dark")
HAIRS = ("hair_dark", "hair_brown", "hair_fair", "hair_dark")
HEADS = ("tricorne", "bandana", "bare", "cap", "round_hat", "bandana", "tricorne")
HEAD_COLOURS = {"tricorne": ("hat",), "round_hat": ("hat", "straw"), "bandana": ("shirt_red", "shirt_blue", "waistcoat_yellow"),
                "cap": ("shirt_red", "cap_grey", "shirt_blue"), "bare": ("hat",)}
BODIES = ("shirt", "waistcoat", "shirt", "coat", "waistcoat")
SHIRTS = ("shirt_white", "shirt_red", "shirt_blue", "shirt_white")
OVERS = {"shirt": ("shirt_white",), "waistcoat": ("waistcoat_yellow", "shirt_red", "coat_brown"),
         "coat": ("coat_navy", "coat_brown", "shirt_red")}
LEGS = ("slops", "slops", "breeches", "boots", "slops")
LEG_COLOURS = {"slops": ("shirt_white", "trousers", "shirt_white"), "breeches": ("trousers", "coat_brown"),
               "boots": ("trousers", "coat_navy")}
SASHES = ("shirt_red", None, "waistcoat_yellow", None, "shirt_blue")
KERCHIEFS = ("shirt_red", None, "shirt_blue", "waistcoat_yellow", None)


@dataclass(frozen=True)
class Dress:
    """What a sailor wears, each colour a swatch of the palette: head is tricorne, round_hat, bandana, cap
    or bare; body is shirt, waistcoat or coat (over the shirt); legs are slops, breeches (and stockings)
    or boots (over breeches); sash and kerchief None for none."""

    skin: str
    hair: str
    head: str
    head_colour: str
    beard: bool
    body: str
    shirt: str
    over: str
    sash: str | None
    kerchief: str | None
    legs: str
    legs_colour: str
    bare_feet: bool


def _pick(options: tuple, i: int, salt: int):
    """One of the options for the i-th sailor, mixed so the parts of a dress do not repeat together."""
    h = (i * 2654435761 + salt * 40503) % 2**32
    return options[(h >> 7) % len(options)]


def dress_for(i: int) -> Dress:
    """The i-th sailor's dress, so a crew varies and a rebuild is the same."""
    head, body, legs = _pick(HEADS, i, 1), _pick(BODIES, i, 2), _pick(LEGS, i, 3)
    return Dress(
        skin=_pick(SKINS, i, 4), hair=_pick(HAIRS, i, 5), head=head, head_colour=_pick(HEAD_COLOURS[head], i, 6),
        beard=_pick((True, False, False), i, 7), body=body, shirt=_pick(SHIRTS, i, 8), over=_pick(OVERS[body], i, 9),
        sash=_pick(SASHES, i, 10), kerchief=_pick(KERCHIEFS, i, 11), legs=legs,
        legs_colour=_pick(LEG_COLOURS[legs], i, 12), bare_feet=legs == "slops" and _pick((True, False), i, 13),
    )


def standing() -> dict[str, Vector]:
    """Upright, arms at his sides, the elbows a little bent."""
    joints = {
        "pelvis": Vector((0.0, 0.0, 0.95)),
        "waist": Vector((0.0, 0.0, 1.07)),
        "chest": Vector((0.0, 0.0, 1.27)),
        "shoulders": Vector((0.0, 0.0, 1.42)),
        "neck": Vector((0.0, 0.0, 1.47)),
        "chin": Vector((0.0, 0.0, 1.52)),
        "crotch": Vector((0.0, 0.0, 0.86)),
    }
    for name, s in (("r", 1.0), ("l", -1.0)):
        joints |= {
            f"hip_{name}": Vector((s * 0.095, 0.0, 0.92)),
            f"knee_{name}": Vector((s * 0.10, 0.02, 0.50)),
            f"ankle_{name}": Vector((s * 0.105, 0.0, 0.07)),
            f"shoulder_{name}": Vector((s * 0.145, 0.0, 1.38)),
            f"elbow_{name}": Vector((s * 0.215, -0.02, 1.11)),
            f"wrist_{name}": Vector((s * 0.225, 0.03, 0.87)),
            f"fingers_{name}": Vector((s * 0.23, 0.045, 0.70)),
        }
    return joints


def _arms(joints: dict[str, Vector], elbow: tuple, wrist: tuple, fingers: tuple) -> dict[str, Vector]:
    """Both arms set alike, mirrored: each point given for the right arm (x to his right)."""
    for name, s in (("r", 1.0), ("l", -1.0)):
        for joint, (x, y, z) in (("elbow", elbow), ("wrist", wrist), ("fingers", fingers)):
            joints[f"{joint}_{name}"] = Vector((s * x, y, z))
    return joints


def _lean(joints: dict[str, Vector], names: tuple[str, ...], pivot: Vector, degrees: float) -> dict[str, Vector]:
    """Turns the named joints about the pivot, about his x axis: forward for a positive angle."""
    a = math.radians(degrees)
    for name in names:
        d = joints[name] - pivot
        joints[name] = pivot + Vector((d.x, d.y * math.cos(a) + d.z * math.sin(a), -d.y * math.sin(a) + d.z * math.cos(a)))
    return joints


UPPER = ("waist", "chest", "shoulders", "neck", "chin", "shoulder_r", "shoulder_l", "elbow_r", "elbow_l",
         "wrist_r", "wrist_l", "fingers_r", "fingers_l")


def hands_on_hips() -> dict[str, Vector]:
    """Standing, elbows out, hands on his hips."""
    return _arms(standing(), (0.33, -0.03, 1.13), (0.19, 0.02, 0.99), (0.13, 0.05, 0.95))


def arms_crossed() -> dict[str, Vector]:
    """Standing, the forearms folded across his chest."""
    j = standing()
    for name, s in (("r", 1.0), ("l", -1.0)):
        j[f"elbow_{name}"] = Vector((s * 0.2, 0.09, 1.13))
        j[f"wrist_{name}"] = Vector((-s * 0.06, 0.17, 1.2 + s * 0.02))
        j[f"fingers_{name}"] = Vector((-s * 0.17, 0.15, 1.22 + s * 0.02))
    return j


def hauling() -> dict[str, Vector]:
    """Feet apart, one ahead, leaning back on a line he holds ahead of him at his chest, hand over hand."""
    j = standing()
    j["knee_r"], j["ankle_r"] = Vector((0.11, 0.22, 0.48)), Vector((0.11, 0.3, 0.07))
    j["knee_l"], j["ankle_l"] = Vector((-0.1, -0.08, 0.47)), Vector((-0.1, -0.25, 0.07))
    for name, s, z in (("r", 1.0, 1.24), ("l", -1.0, 1.12)):
        j[f"elbow_{name}"] = Vector((s * 0.2, 0.2, 1.12))
        j[f"wrist_{name}"] = Vector((s * 0.04, 0.42, z))
        j[f"fingers_{name}"] = Vector((0.0, 0.5, z + 0.06))
    return _lean(j, UPPER, j["pelvis"], -18.0)


def kneeling() -> dict[str, Vector]:
    """Down on his left knee, the right foot planted ahead, leaning in with both hands forward and low:
    a gun's crew at the breech."""
    drop = 0.36
    j = standing()
    for name in ("crotch", "pelvis", "hip_r", "hip_l", *UPPER):
        j[name] = j[name] - Vector((0.0, 0.0, drop))
    j["knee_r"], j["ankle_r"] = Vector((0.11, 0.33, 0.5)), Vector((0.11, 0.3, 0.07))
    j["knee_l"], j["ankle_l"] = Vector((-0.1, 0.02, 0.08)), Vector((-0.1, -0.4, 0.1))
    j = _arms(j, (0.2, 0.15, 0.78), (0.14, 0.42, 0.66), (0.12, 0.55, 0.62))
    return _lean(j, UPPER, j["pelvis"], 22.0)


def on_yard() -> dict[str, Vector]:
    """Standing on a footrope, his chest at the yard ahead of him and his forearms over it."""
    return _arms(standing(), (0.25, 0.18, 1.22), (0.18, 0.42, 1.32), (0.15, 0.55, 1.33))


POSES = {"stand": standing, "hips": hands_on_hips, "arms_crossed": arms_crossed, "haul": hauling,
         "kneel": kneeling, "yard": on_yard}


def figure(parts: MeshParts, foot: Vector, facing: Vector, dress: Dress,
           joints: dict[str, Vector] | None = None) -> dict[str, Vector]:
    """A sailor standing at foot and facing the horizontal direction given, in the pose's joints
    (standing if none); returns the joints where they now are."""
    ahead = Vector((facing.x, facing.y, 0.0)).normalized()
    right = ahead.cross(UP)

    def at(local: Vector) -> Vector:
        return foot + right * local.x + ahead * local.y + UP * local.z

    j = {name: at(p) for name, p in (joints or standing()).items()}
    skin, shirt, over = swatch_uv(dress.skin), swatch_uv(dress.shirt), swatch_uv(dress.over)
    below = swatch_uv(dress.legs_colour)
    torso = shirt if dress.body == "shirt" else over

    _loft(parts, [(j["crotch"], *CROTCH), (j["pelvis"], *HIPS), (j["waist"], *WAIST), (j["chest"], *CHEST),
                  (j["shoulders"], *SHOULDERS), (j["neck"], *NECK_BASE)],
          [below, below, torso, torso, torso], right, BODY_SIDES)
    if dress.body == "coat":
        hem = j["waist"] + (j["crotch"] - j["waist"]) * SKIRT_HEM
        _loft(parts, [(j["waist"], *WAIST), (j["crotch"], *SKIRT[0]), (hem, *SKIRT[1])], [over, over], right,
              BODY_SIDES, caps=False)
    if dress.sash:
        sash = swatch_uv(dress.sash)
        _loft(parts, [(j["pelvis"].lerp(j["waist"], 0.3), HIPS[0] * SASH, HIPS[1] * SASH),
                      (j["waist"], WAIST[0] * SASH, WAIST[1] * SASH)], [sash], right, BODY_SIDES)
        knot = j["pelvis"].lerp(j["waist"], 0.5) - right * HIPS[0] * SASH
        _limb(parts, [knot, knot - UP * SASH_TAIL], [0.03, 0.02], [sash], right)
    if dress.kerchief:
        neck = j["shoulders"].lerp(j["neck"], 0.4)
        _loft(parts, [(neck, *KERCHIEF[0]), (neck + UP * KERCHIEF[2], *KERCHIEF[1])], [swatch_uv(dress.kerchief)],
              right, BODY_SIDES)

    radii = {"slops": SLOPS, "breeches": BREECHES, "boots": BOOTS}[dress.legs]
    shin = {"slops": below, "breeches": swatch_uv("shirt_white"), "boots": swatch_uv("leather")}[dress.legs]
    foot_size, foot_uv = SHOE, swatch_uv("hat")
    if dress.legs == "boots":
        foot_size, foot_uv = BOOT, shin
    elif dress.bare_feet:
        foot_size, foot_uv = BARE_FOOT, skin
    sleeve = over if dress.body == "coat" else shirt
    arm = (UPPER_ARM, ELBOW, WRIST)
    if dress.body == "coat":
        arm = tuple(r * COAT_SLEEVE for r in arm)
    for side in ("r", "l"):
        _limb(parts, [j[f"hip_{side}"], j[f"knee_{side}"], j[f"ankle_{side}"]], list(radii), [below, shin], right)
        centre = j[f"ankle_{side}"] + ahead * SHOE_AHEAD
        centre.z = foot.z + foot_size.z / 2
        oriented_box(parts, centre, ahead, right, foot_size, SLOT, foot_uv)
        _limb(parts, [j[f"shoulder_{side}"], j[f"elbow_{side}"], j[f"wrist_{side}"]], list(arm), [sleeve, sleeve],
              right)
        _loft(parts, [(j[f"wrist_{side}"], *HAND), (j[f"fingers_{side}"], HAND[0] * 0.8, HAND[1])],
              [skin], ahead, HAND_SIDES)
    _limb(parts, [j["shoulders"], j["chin"] + UP * HEAD[1][0]], [NECK, NECK], [skin], right, caps=False)
    _head(parts, j["chin"], ahead, right, dress)
    return j


def _head(parts: MeshParts, chin: Vector, ahead: Vector, right: Vector, dress: Dress) -> None:
    skin, hair, worn = swatch_uv(dress.skin), swatch_uv(dress.hair), swatch_uv(dress.head_colour)

    def at(z: float, y: float) -> Vector:
        return chin + UP * z + ahead * y

    def shell(rows: tuple, uv: UV) -> None:
        _loft(parts, [(at(z, y), hw, hd) for z, hw, hd, y in rows], [uv] * (len(rows) - 1), right, BODY_SIDES)

    shell(HEAD, skin)
    _, _, face, y = HEAD[2]
    eyes_down = at(HEAD[2][0] - 0.02, y + face)
    tip = eyes_down + ahead * NOSE - UP * 0.035
    _cone(parts, [eyes_down - right * 0.015, eyes_down + right * 0.015, eyes_down - UP * 0.05], tip, skin)
    if dress.beard:
        shell(BEARD, hair)
    if dress.head in ("bare", "tricorne", "round_hat"):
        shell(HAIR, hair)
        (top_z, top_y), (end_z, end_y), radius = QUEUE
        _limb(parts, [at(top_z, top_y), at(end_z, end_y)], [radius, radius * 0.7], [hair], right)
    if dress.head == "bandana":
        shell(BANDANA, worn)
        (knot_z, knot_y), (end_z, end_y) = KNOT
        _cone(parts, [at(knot_z + 0.03, knot_y) - right * 0.03, at(knot_z + 0.03, knot_y) + right * 0.03,
                      at(knot_z - 0.02, knot_y)], at(end_z, end_y), worn)
    elif dress.head == "cap":
        shell(CAP, worn)
    elif dress.head == "round_hat":
        (brim, thick), (bottom, top, high) = ROUND_HAT
        base = at(HAT_AT, 0.0)
        pole(parts, base, base + UP * thick, brim, brim, BODY_SIDES, SLOT, uv=worn)
        pole(parts, base, base + UP * high, bottom, top, BODY_SIDES, SLOT, uv=worn)
    elif dress.head == "tricorne":
        _tricorne(parts, at(HAT_AT, 0.0), ahead, right, worn)


def _tricorne(parts: MeshParts, base: Vector, ahead: Vector, right: Vector, uv: UV) -> None:
    """A crown, and a brim cocked up on three sides into three corners, the front one ahead: a band from a
    ring round the crown out to the corners and the cocked sides, faced both ways."""
    (inner, _), (corner, corner_z), (side, side_z), (bottom, top, high) = TRICORNE
    pole(parts, base, base + UP * high, bottom, top, BODY_SIDES, SLOT, uv=uv)
    points = 6
    ring, edge = [], []
    for k in range(points):
        a = 2 * math.pi * k / points
        out = ahead * math.cos(a) + right * math.sin(a)
        ring.append(base + out * inner)
        r, z = (corner, corner_z) if k % 2 == 0 else (side, side_z)
        edge.append(base + out * r + UP * z)
    s = parts.add_verts(ring + edge)
    for k in range(points):
        n = (k + 1) % points
        quad = (s + k, s + n, s + points + n, s + points + k)
        parts.add_face(quad, SLOT, uvs=(uv,) * 4)
        parts.add_face(tuple(reversed(quad)), SLOT, uvs=(uv,) * 4)


def _limb(parts: MeshParts, points: list[Vector], radii: list[float], uvs: list[UV], right: Vector,
          caps: bool = True) -> None:
    """A round tube through the joints, band k between joints k and k+1 on uvs[k]."""
    _loft(parts, [(p, r, r) for p, r in zip(points, radii, strict=True)], uvs, right, LIMB_SIDES, caps)


def _loft(parts: MeshParts, sections: list[tuple[Vector, float, float]], uvs: list[UV], side: Vector,
          sides: int, caps: bool = True) -> None:
    """A smooth tube through sections (centre, half width, half depth), the width along `side` as far as
    the tube's direction allows; band k between sections k and k+1 on uvs[k]. Capped flat at both ends,
    each cap on its band's colour."""
    rings = []
    for k, (centre, hw, hd) in enumerate(sections):
        tangent = (sections[min(k + 1, len(sections) - 1)][0] - sections[max(k - 1, 0)][0]).normalized()
        across = side - tangent * side.dot(tangent)
        if across.length < 1e-3:
            across = tangent.cross(UP)
        across.normalize()
        depth = across.cross(tangent)  # as mesh.frame turns, so the faces look out
        rings.append(parts.add_verts([centre + across * (math.cos(a) * hw) + depth * (math.sin(a) * hd)
                                      for a in (2 * math.pi * i / sides for i in range(sides))]))
    for k in range(len(rings) - 1):
        a, b = rings[k], rings[k + 1]
        for i in range(sides):
            j = (i + 1) % sides
            parts.add_face((a + i, b + i, b + j, a + j), SLOT, True, (uvs[k],) * 4)
    if caps:
        ends = ((tuple(rings[0] + i for i in range(sides)), uvs[0]),
                (tuple(rings[-1] + i for i in reversed(range(sides))), uvs[-1]))
        for cap, uv in ends:
            parts.add_face(cap, SLOT, uvs=(uv,) * sides)
            for i in range(sides):
                parts.mark_sharp(cap[i], cap[(i + 1) % sides])


def _cone(parts: MeshParts, base: list[Vector], tip: Vector, uv: UV) -> None:
    """Faces from each edge of the base to the tip, turned to look away from the base's middle."""
    s = parts.add_verts([*base, tip])
    middle = sum(base, Vector()) / len(base)
    for i in range(len(base)):
        j = (i + 1) % len(base)
        normal = (base[j] - base[i]).cross(tip - base[i])
        face = (s + i, s + j, s + len(base)) if normal.dot(base[i] - middle + tip - middle) > 0 else (s + j, s + i, s + len(base))
        parts.add_face(face, SLOT, uvs=(uv,) * 3)
