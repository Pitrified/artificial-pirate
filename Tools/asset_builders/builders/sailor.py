"""A row of the ships' sailors (builders/ship/figure.py) for the probe, facing the viewer: the crew is
judged here before it goes on deck. Probe only: run with --no-fbx, the game takes the crew from the ships.

    uv run --no-sync python build.py sailor --no-fbx --probe out.png --reference references/crew/<file>
"""

from __future__ import annotations

from mathutils import Vector

from builders.ship.figure import POSES, dress_for, figure
from builders.ship.mesh import MeshParts, make_object
from builders.village import preview_material

PARAMS = {
    "count": 3,          # sailors in the row
    "first": 0,          # the first one's number in a crew, so any of them can be shown
    "poses": "stand",    # comma separated, from builders/ship/figure.py POSES, taken in turn along the row
    "spacing": 0.8,      # m between them
}


def _row(params: dict) -> list[MeshParts]:
    made = []
    poses = params["poses"].split(",")
    for i in range(params["count"]):
        parts = MeshParts()
        x = (i - (params["count"] - 1) / 2) * params["spacing"]
        # make_object turns the parts half round, so facing +Y here faces the viewer at -Y.
        pose = POSES[poses[i % len(poses)]]()
        figure(parts, Vector((x, 0.0, 0.0)), Vector((0.0, 1.0, 0.0)), dress_for(params["first"] + i), pose)
        made.append(parts)
    return made


def build(params: dict) -> None:
    """The row, one object per sailor, Sailor<i>."""
    preview_material()
    for i, parts in enumerate(_row(params)):
        make_object(f"Sailor{i}", parts, {})


def report(params: dict) -> dict:
    return {"triangles_per_sailor": [sum(len(f) - 2 for f in parts.faces) for parts in _row(params)]}
