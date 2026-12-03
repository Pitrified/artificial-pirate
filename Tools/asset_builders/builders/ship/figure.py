"""A sailor: a pose is a skeleton of joints, and the body is built over it, so any pose takes the same
parts. Smooth tubes of a few sides between the joints (legs, body, arms, neck, head), flat shoes and a hat,
every face on a swatch of the palette in one slot. About 400 triangles.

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

# Half widths (across) and half depths (front to back) of the body's sections, m, from a 1.75 m man.
CROTCH = (0.15, 0.10)
HIPS = (0.17, 0.115)
WAIST = (0.155, 0.105)
CHEST = (0.18, 0.125)
SHOULDERS = (0.18, 0.10)
NECK_BASE = (0.07, 0.06)
THIGH, KNEE, ANKLE = 0.09, 0.068, 0.078  # m, the trousers' half width there: slops, wider at the foot
UPPER_ARM, ELBOW, WRIST = 0.058, 0.048, 0.04  # m, the sleeve's
HAND = (0.045, 0.022)  # m, half the palm's width and thickness
NECK = 0.05  # m, half across
SHOE = Vector((0.24, 0.09, 0.05))  # m, length, width, height
SHOE_AHEAD = 0.05  # m, of the shoe's centre ahead of the ankle
# The head from chin to crown: height over the chin, half width, half depth, ahead of the neck (m).
HEAD = ((0.0, 0.05, 0.05, 0.03), (0.05, 0.07, 0.085, 0.015), (0.13, 0.08, 0.095, 0.01),
        (0.20, 0.072, 0.085, 0.0), (0.24, 0.04, 0.05, -0.005))
NOSE = 0.03  # m, out of the face
BRIM = (0.34, 0.02)  # m, across and thick
CROWN = (0.19, 0.17, 0.11)  # m, across at the brim and at the top, and high
HAT_AT = 0.17  # m over the chin, where the brim sits
SHIRTS = ("shirt_white", "shirt_red", "shirt_blue")
SKINS = ("skin", "skin_dark")


@dataclass(frozen=True)
class Dress:
    """The palette swatch of each part of his clothes and his skin."""

    shirt: str
    skin: str
    trousers: str = "trousers"
    hat: str = "hat"
    shoes: str = "hat"


def dress_for(i: int) -> Dress:
    """The i-th sailor's dress, so a row of them varies and a rebuild is the same."""
    return Dress(SHIRTS[i % len(SHIRTS)], SKINS[i % len(SKINS)])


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


def figure(parts: MeshParts, foot: Vector, facing: Vector, dress: Dress,
           joints: dict[str, Vector] | None = None) -> None:
    """A sailor standing at foot and facing the horizontal direction given, in the pose's joints
    (standing if none)."""
    ahead = Vector((facing.x, facing.y, 0.0)).normalized()
    right = ahead.cross(Vector((0.0, 0.0, 1.0)))
    up = Vector((0.0, 0.0, 1.0))

    def at(local: Vector) -> Vector:
        return foot + right * local.x + ahead * local.y + up * local.z

    j = {name: at(p) for name, p in (joints or standing()).items()}
    colour = {part: swatch_uv(getattr(dress, part)) for part in ("shirt", "skin", "trousers", "hat", "shoes")}

    _loft(parts, [(j["crotch"], *CROTCH), (j["pelvis"], *HIPS), (j["waist"], *WAIST), (j["chest"], *CHEST),
                  (j["shoulders"], *SHOULDERS), (j["neck"], *NECK_BASE)],
          [colour["trousers"], colour["trousers"], colour["shirt"], colour["shirt"], colour["shirt"]],
          right, BODY_SIDES)
    for side in ("r", "l"):
        _limb(parts, [j[f"hip_{side}"], j[f"knee_{side}"], j[f"ankle_{side}"]], [THIGH, KNEE, ANKLE],
              colour["trousers"], right)
        shoe = j[f"ankle_{side}"] + ahead * SHOE_AHEAD
        shoe.z = foot.z + SHOE.z / 2
        oriented_box(parts, shoe, ahead, right, SHOE, SLOT, colour["shoes"])
        _limb(parts, [j[f"shoulder_{side}"], j[f"elbow_{side}"], j[f"wrist_{side}"]], [UPPER_ARM, ELBOW, WRIST],
              colour["shirt"], right)
        _loft(parts, [(j[f"wrist_{side}"], *HAND), (j[f"fingers_{side}"], HAND[0] * 0.8, HAND[1])],
              [colour["skin"]], ahead, HAND_SIDES)
    _limb(parts, [j["shoulders"], j["chin"] + up * HEAD[1][0]], [NECK, NECK], colour["skin"], right, caps=False)
    _head(parts, j["chin"], ahead, right, colour)


def _head(parts: MeshParts, chin: Vector, ahead: Vector, right: Vector, colour: dict[str, UV]) -> None:
    up = Vector((0.0, 0.0, 1.0))
    _loft(parts, [(chin + up * z + ahead * y, hw, hd) for z, hw, hd, y in HEAD],
          [colour["skin"]] * (len(HEAD) - 1), right, BODY_SIDES)
    _, _, face, y = HEAD[2]
    eyes_down = chin + up * (HEAD[2][0] - 0.02) + ahead * (y + face)
    tip = eyes_down + ahead * NOSE - up * 0.035
    base = [eyes_down - right * 0.015, eyes_down + right * 0.015, eyes_down - up * 0.05]
    _cone(parts, base, tip, colour["skin"])
    brim = chin + up * HAT_AT
    pole(parts, brim, brim + up * BRIM[1], BRIM[0], BRIM[0], BODY_SIDES, SLOT, uv=colour["hat"])
    pole(parts, brim, brim + up * CROWN[2], CROWN[0], CROWN[1], BODY_SIDES, SLOT, uv=colour["hat"])


def _limb(parts: MeshParts, points: list[Vector], radii: list[float], uv: UV, right: Vector,
          caps: bool = True) -> None:
    """A round tube through the joints."""
    _loft(parts, [(p, r, r) for p, r in zip(points, radii, strict=True)], [uv] * (len(points) - 1), right,
          LIMB_SIDES, caps)


def _loft(parts: MeshParts, sections: list[tuple[Vector, float, float]], uvs: list[UV], side: Vector,
          sides: int, caps: bool = True) -> None:
    """A smooth tube through sections (centre, half width, half depth), the width along `side` as far as
    the tube's direction allows; band k between sections k and k+1 on uvs[k]. Capped flat at both ends."""
    rings = []
    for k, (centre, hw, hd) in enumerate(sections):
        tangent = (sections[min(k + 1, len(sections) - 1)][0] - sections[max(k - 1, 0)][0]).normalized()
        across = side - tangent * side.dot(tangent)
        if across.length < 1e-3:
            across = tangent.cross(Vector((0.0, 0.0, 1.0)))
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
        for cap in (tuple(rings[0] + i for i in range(sides)), tuple(rings[-1] + i for i in reversed(range(sides)))):
            parts.add_face(cap, SLOT, uvs=(uvs[0],) * sides)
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
