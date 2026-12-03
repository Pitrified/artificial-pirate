"""A palette texture: flat colour swatches in a square grid, so faces of many colours share one material.

A face picks its colour by putting all its UVs on a swatch's centre. textures.py paints the texture
from the same table, so the order here is the texture's layout.
"""

from __future__ import annotations

SWATCHES_PER_ROW = 8

COLOURS: dict[str, tuple[float, float, float]] = {
    "skin": (0.80, 0.60, 0.45),
    "skin_dark": (0.48, 0.32, 0.22),
    "shirt_white": (0.85, 0.82, 0.74),
    "shirt_red": (0.62, 0.15, 0.12),
    "shirt_blue": (0.18, 0.25, 0.42),
    "trousers": (0.20, 0.18, 0.16),
    "hat": (0.08, 0.07, 0.06),
    "iron": (0.12, 0.12, 0.13),
    "carriage": (0.45, 0.30, 0.17),
    "brass": (0.72, 0.56, 0.24),
    "lamp": (1.00, 0.85, 0.45),
    # The village and the pier (builders/village.py).
    "plaster": (0.80, 0.74, 0.60),
    "plaster_ochre": (0.72, 0.55, 0.32),
    "timber": (0.50, 0.37, 0.24),
    "timber_dark": (0.28, 0.19, 0.12),
    "thatch": (0.66, 0.55, 0.30),
    "shingle": (0.38, 0.32, 0.28),
    "stone": (0.52, 0.50, 0.46),
    "door": (0.33, 0.16, 0.10),
    "window": (0.14, 0.18, 0.22),
    "pier_wood": (0.45, 0.38, 0.30),
    "pier_pile": (0.25, 0.20, 0.15),
    # The fort (builders/fort.py), after the village's stone.
    "stone_pale": (0.66, 0.63, 0.56),
    "stone_dark": (0.36, 0.34, 0.31),
    # The crew's dress (builders/ship/figure.py), after period prints of sailors and Pyle's pirates.
    "skin_mid": (0.64, 0.45, 0.32),
    "hair_dark": (0.12, 0.09, 0.07),
    "hair_brown": (0.32, 0.20, 0.11),
    "hair_fair": (0.62, 0.48, 0.28),
    "waistcoat_yellow": (0.78, 0.62, 0.28),
    "coat_brown": (0.36, 0.23, 0.14),
    "coat_navy": (0.10, 0.13, 0.24),
    "leather": (0.24, 0.15, 0.08),
    "cap_grey": (0.42, 0.42, 0.44),
    "straw": (0.76, 0.66, 0.42),
}


def swatch_uv(name: str) -> tuple[float, float]:
    """The centre of a colour's swatch, in UV."""
    index = list(COLOURS).index(name)
    col, row = index % SWATCHES_PER_ROW, index // SWATCHES_PER_ROW
    return (col + 0.5) / SWATCHES_PER_ROW, 1 - (row + 0.5) / SWATCHES_PER_ROW
