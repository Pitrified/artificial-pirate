"""Generate the project's procedural textures as PNG, deterministically.

Run from this folder:

    uv run --no-sync python textures.py water_normals   (or palette, sail_canvas, hull_planks, deck_planks, flag, hull_marks,
                                                         spar_wood, ship_wood, rope, particles, clouds, map_icons, app_icon)

Each texture is a function below. Tiling comes from building the height field out of
waves with integer frequencies over the tile, so the edges meet. The same seed gives
the same bytes, so git sees only real changes.
"""

from __future__ import annotations

import argparse
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

from builders import palette as palette_table

REPO_ROOT = Path(__file__).resolve().parents[2]
TEXTURES_DIR = REPO_ROOT / "ArtificialPirate" / "Assets" / "Art" / "Textures"


def tiling_height(size: int, waves: int, min_freq: int, max_freq: int, falloff: float, seed: int,
                  max_freq_x: int | None = None) -> np.ndarray:
    """A tiling height field in [-1, 1]: a sum of plane waves with integer frequencies. A low max_freq_x
    stretches it along x, as wood grain."""
    rng = np.random.default_rng(seed)
    y, x = np.mgrid[0:size, 0:size] / size
    h = np.zeros((size, size))
    along = max_freq if max_freq_x is None else max_freq_x
    for _ in range(waves):
        fx, fy = rng.integers(-along, along + 1), rng.integers(-max_freq, max_freq + 1)
        f = float(np.hypot(fx, fy))
        if f < min_freq:
            continue
        phase = rng.uniform(0, 2 * np.pi)
        h += np.sin(2 * np.pi * (fx * x + fy * y) + phase) / f ** falloff
    return h / np.abs(h).max()


def normal_map(height: np.ndarray, strength: float) -> Image.Image:
    """Tangent-space normal map from a tiling height field (wrapped gradients), RGB 0-255."""
    dx = (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)) * 0.5
    dy = (np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)) * 0.5
    n = np.stack([-dx * strength, -dy * strength, np.ones_like(height)], axis=-1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    rgb = np.round((n * 0.5 + 0.5) * 255).astype(np.uint8)
    return Image.fromarray(rgb, "RGB")


def water_normals() -> Path:
    """Small choppy detail for the water surface, tiled a few times per wavelength."""
    height = tiling_height(size=256, waves=48, min_freq=3, max_freq=14, falloff=1.2, seed=11)
    out = TEXTURES_DIR / "T_WaterNormal.png"
    out.parent.mkdir(parents=True, exist_ok=True)
    normal_map(height, strength=24.0).save(out, optimize=False)
    return out


def _save(image: Image.Image, name: str) -> Path:
    out = TEXTURES_DIR / f"{name}.png"
    out.parent.mkdir(parents=True, exist_ok=True)
    image.save(out, optimize=False)
    return out


def _grey(values: np.ndarray) -> Image.Image:
    return Image.fromarray(np.round(np.clip(values, 0, 1) * 255).astype(np.uint8), "L").convert("RGB")


def palette() -> Path:
    """The flat-colour swatches of builders/palette.py, 8 px each, for point filtering."""
    swatch = 8
    size = palette_table.SWATCHES_PER_ROW * swatch
    rgb = np.zeros((size, size, 3))
    for i, colour in enumerate(palette_table.COLOURS.values()):
        row, col = divmod(i, palette_table.SWATCHES_PER_ROW)
        rgb[row * swatch:(row + 1) * swatch, col * swatch:(col + 1) * swatch] = colour
    return _save(Image.fromarray(np.round(rgb * 255).astype(np.uint8), "RGB"), "T_Palette")


REEF_BANDS_M = (1.0, 3.0)  # below a sail's head, repeating every 4 m
REEF_BAND_PX = 6
REEF_POINT_PX = 10


def sail_canvas() -> Path:
    """Worn canvas over 4 x 4 m, tiling: seams between 0.5 m cloths, dirt and wear in broad patches, reef
    bands with their points hanging under them at REEF_BANDS_M below the head; and its normal map, the
    seams and bands standing proud, `T_SailCanvas_N`."""
    size = 256
    dirt = tiling_height(size, waves=24, min_freq=1, max_freq=5, falloff=1.0, seed=21)
    grain = tiling_height(size, waves=48, min_freq=12, max_freq=40, falloff=0.8, seed=22)
    tone = np.array([0.9, 0.86, 0.77]) * (1 - 0.06 * (dirt[..., None] * 0.5 + 0.5) - 0.02 * grain[..., None])
    x = np.arange(size)
    seams = (x % (size // 8)) < 2
    tone[:, seams] *= 0.86
    height = 0.15 * grain + 0.3 * dirt
    height[:, seams] += 1.0
    px = size // 4  # a metre
    for below in REEF_BANDS_M:
        top = size - 1 - round(below * px)  # v runs up the image from the sail's head at its foot
        tone[top - REEF_BAND_PX:top] *= 0.9
        height[top - REEF_BAND_PX:top] += 0.6
        for x0 in range(px // 8, size, px // 4):
            tone[top:top + REEF_POINT_PX, x0:x0 + 2] *= 0.75
            height[top:top + REEF_POINT_PX, x0:x0 + 2] += 0.4
    normal_map(height, strength=3.0).save(TEXTURES_DIR / "T_SailCanvas_N.png", optimize=False)
    return _save(Image.fromarray(np.round(np.clip(tone, 0, 1) * 255).astype(np.uint8), "RGB"), "T_SailCanvas")


def _planks(width_px: int, height_px: int, plank_px: int, butt_every_px: int, seed: int) -> np.ndarray:
    """Planks running along x: dark seams between them, staggered butt joints, grain. Grey, about 1."""
    rng = np.random.default_rng(seed)
    grain = tiling_height(max(width_px, height_px), waves=40, min_freq=8, max_freq=32, falloff=0.9, seed=seed)
    tone = 0.92 + 0.05 * grain[:height_px, :width_px]
    for row in range(0, height_px, plank_px):
        tone[row:row + 1, :] *= 0.55
        tone[row:row + plank_px, :] *= 0.95 + 0.08 * rng.random()
        offset = rng.integers(0, butt_every_px)
        for x in range(offset, width_px, butt_every_px):
            tone[row:row + plank_px, x:x + 1] *= 0.6
    return tone


def hull_planks() -> Path:
    """The hull's sides: 4 m along, 0 to 8 m up (the bottom row is the waterline), strakes 0.25 m,
    and a wet band darkening the lowest 0.9 m. Grey, multiplied by each hull's paint; and its normal map,
    `T_HullPlanks_N`."""
    width, height = 256, 512  # 64 px a metre
    tone = _planks(width, height, plank_px=16, butt_every_px=192, seed=31)
    metres = (height - 1 - np.arange(height)) / 64.0
    wet = 0.6 + 0.4 * np.clip(metres / 0.9, 0, 1) ** 0.7
    normal_map(tone, strength=4.0).save(TEXTURES_DIR / "T_HullPlanks_N.png", optimize=False)
    return _save(_grey(tone * wet[:, None]), "T_HullPlanks")


def deck_planks() -> Path:
    """The deck: planks 0.25 m wide running along 4 m, tiling. Grey, multiplied by the deck's colour; and its
    normal map."""
    return _wood("T_DeckPlanks", _planks(256, 256, plank_px=16, butt_every_px=128, seed=41),
                 _planks(256, 256, plank_px=16, butt_every_px=128, seed=41), strength=4.0)


def _wood(name: str, tone: np.ndarray, height: np.ndarray, strength: float) -> Path:
    """A grey wood texture, multiplied by its material's colour, and its normal map, `<name>_N`."""
    normal_map(height, strength).save(_save(_grey(tone), name).with_name(f"{name}_N.png"), optimize=False)
    return TEXTURES_DIR / f"{name}.png"


def spar_wood() -> Path:
    """Masts and spars: long grain running along u, 2 x 2 m a tile, and its normal map."""
    size = 256
    grain = tiling_height(size, waves=60, min_freq=6, max_freq=60, falloff=0.8, seed=51, max_freq_x=2)
    streaks = tiling_height(size, waves=16, min_freq=2, max_freq=8, falloff=1.0, seed=52, max_freq_x=1)
    return _wood("T_Spar", 0.88 + 0.07 * grain + 0.05 * streaks, grain, strength=2.0)


def ship_wood() -> Path:
    """Bulwarks, rails and deck furniture: boards 0.25 m wide along u with seams and butt joints, 2 x 2 m
    a tile, and its normal map."""
    tone = _planks(256, 256, plank_px=32, butt_every_px=256, seed=61)
    return _wood("T_ShipWood", tone, tone, strength=3.0)


ROPE_STRANDS = 3
ROPE_FIBRES = 18  # round the rope, the yarns showing along it


def rope() -> Path:
    """Laid rope: one lay along u, once round along v, the strands as rounded ridges winding round it with
    darker grooves between them and yarns along the rope. Grey, multiplied by the rope's colour (tar,
    hemp); and its normal map, `T_Rope_N`."""
    size = 128
    v, u = np.mgrid[0:size, 0:size] / size
    v = 1 - v  # v runs up the image
    across = (ROPE_STRANDS * (v - u)) % 1.0  # across one strand: 0 and 1 at its grooves
    strand = np.clip(1 - (2 * across - 1) ** 2, 0, 1)
    fibres = np.sin(2 * np.pi * ROPE_FIBRES * v) * 0.5 + 0.5
    height = strand + 0.1 * fibres * strand
    tone = 0.45 + 0.55 * strand - 0.08 * fibres
    return _wood("T_Rope", tone, height, strength=6.0)


def flag() -> Path:
    """A black flag with a white skull over crossed bones, 2:1.3."""
    w, h = 256, 166
    image = Image.new("RGB", (w, h), (18, 18, 20))
    draw = ImageDraw.Draw(image)
    white = (232, 228, 214)
    cx, cy = w // 2, h // 2 - 8
    for angle in (-1, 1):
        draw.line([(cx - 52, cy + 30 * angle + 22), (cx + 52, cy - 30 * angle + 22)], fill=white, width=14)
    draw.ellipse([cx - 30, cy - 38, cx + 30, cy + 18], fill=white)
    draw.rectangle([cx - 18, cy + 8, cx + 18, cy + 28], fill=white)
    for ex in (-12, 12):
        draw.ellipse([cx + ex - 8, cy - 16, cx + ex + 8, cy], fill=(18, 18, 20))
    return _save(image, "T_Flag")


def _ragged_blob(size: int, radius: float, roughness: float, rng: np.random.Generator) -> np.ndarray:
    """A mask in [0, 1] of a blob with a ragged edge, wider along x (the planks), centred in the cell."""
    y, x = (np.mgrid[0:size, 0:size] + 0.5) / size - 0.5
    angle = np.arctan2(y, x)
    edge = np.ones_like(angle)
    for k in range(3, 14):
        edge += roughness / k ** 0.6 * np.sin(k * angle + rng.uniform(0, 2 * np.pi))
    r = np.hypot(x / 1.15, y / 0.8)
    inside = np.maximum(np.abs(x), np.abs(y)) < 0.47  # clear of the cell's border, so mips do not bleed
    return ((r < radius * edge) & inside).astype(float)


def hull_marks() -> Path:
    """Damage on a hull's side, a 2 x 2 atlas: two splintered patches (bottom) and two holes (top).
    Bare wood with grain along x, dark cracks and splinters; a hole is a black-brown gap in a ring of
    broken planks. Alpha is cut: 0 outside the mark."""
    cell = 128
    rng = np.random.default_rng(51)
    rgba = np.zeros((2 * cell, 2 * cell, 4))
    grain = tiling_height(cell, waves=40, min_freq=6, max_freq=30, falloff=0.8, seed=52)
    bare = np.array([0.62, 0.48, 0.32])
    gap = np.array([0.08, 0.05, 0.03])
    for row in range(2):
        for col in range(2):
            hole = row == 1
            outer = _ragged_blob(cell, 0.31, 0.16, rng)
            colour = bare * (0.85 + 0.15 * grain[..., None])
            for _ in range(10):
                y0 = rng.integers(cell // 5, 4 * cell // 5)
                x0, x1 = sorted(rng.integers(cell // 8, 7 * cell // 8, size=2))
                colour[y0:y0 + 2, x0:x1] *= 0.45
            if hole:
                inner = _ragged_blob(cell, 0.2, 0.28, rng)
                colour = colour * (1 - inner[..., None]) + gap * inner[..., None]
            ys = slice((1 - row) * cell, (2 - row) * cell)
            xs = slice(col * cell, (col + 1) * cell)
            rgba[ys, xs, :3] = colour
            rgba[ys, xs, 3] = outer
    return _save(Image.fromarray(np.round(np.clip(rgba, 0, 1) * 255).astype(np.uint8), "RGBA"), "T_HullMarks")


def particles() -> Path:
    """Combat's particles, a 2 x 2 atlas in the order a texture sheet counts its frames, top left first:
    a soft puff of smoke, a flash (a bright core with spikes), a splinter (a thin shard) and a drop.
    White with alpha: each particle's colour tints it."""
    cell = 128
    rng = np.random.default_rng(61)
    y, x = (np.mgrid[0:cell, 0:cell] + 0.5) / cell - 0.5
    r = np.hypot(x, y)
    angle = np.arctan2(y, x)
    lumps = tiling_height(cell, waves=30, min_freq=2, max_freq=8, falloff=1.0, seed=62)
    puff_alpha = np.clip(1 - (r / 0.46) ** 2, 0, 1) ** 0.8 * (0.75 + 0.25 * lumps)
    puff_shade = 0.8 + 0.2 * np.clip(0.5 - y, 0, 1)  # lit from above
    spikes = 1 + 0.6 * np.sum([np.cos(k * angle + rng.uniform(0, 2 * np.pi)) ** 8 for k in (3, 5, 7)], axis=0)
    inside = np.maximum(np.abs(x), np.abs(y)) < 0.47  # clear of the cell's border, so mips do not bleed
    flash_alpha = np.clip(1 - r / (0.22 * spikes), 0, 1) ** 1.2 * inside
    shard = (np.abs(y + 0.15 * x) < 0.05 * (1 - np.abs(x) / 0.45)) & (np.abs(x) < 0.45)
    drop_alpha = np.clip(1 - r / 0.3, 0, 1) ** 0.7
    cells = [
        (np.ones_like(r) * puff_shade, puff_alpha),
        (np.ones_like(r), flash_alpha),
        (0.8 + 0.2 * lumps, shard.astype(float)),
        (np.ones_like(r), drop_alpha),
    ]
    rgba = np.zeros((2 * cell, 2 * cell, 4))
    for i, (shade, alpha) in enumerate(cells):
        ys = slice((i // 2) * cell, (i // 2 + 1) * cell)
        xs = slice((i % 2) * cell, (i % 2 + 1) * cell)
        rgba[ys, xs, :3] = shade[..., None]
        rgba[ys, xs, 3] = alpha
    return _save(Image.fromarray(np.round(np.clip(rgba, 0, 1) * 255).astype(np.uint8), "RGBA"), "T_Particles")


MAP_ICON_SIZE = 64
MAP_ICON_SUPERSAMPLE = 4
MAP_ICON_STATIONS = 40
VILLAGE_ICON_MARGIN = 0.12  # the roof's inset from the square's edge, as a share of its side
VILLAGE_ICON_RIDGE = 0.1  # the ridge's width, as a share of the roof's side
VILLAGE_ICON_SHADE = (205, 205, 205)  # the roof's far slope and its ridge are shaded, as the tint multiplies them
VILLAGE_ICON_RIDGE_SHADE = (150, 150, 150)
FORT_ICON_MARGIN = 0.1  # the walls' inset from the square's edge, as a share of its side
FORT_ICON_WALL = 0.16  # the walls' thickness, as a share of the plan's width
FORT_ICON_GUNS = 3  # the embrasures cut through the round front
FORT_ICON_EMBRASURE = 0.08  # an embrasure's width, as a share of the plan's width
FORT_ICON_SHADE = (150, 150, 150)  # the gun platform inside the walls, as the tint multiplies it


def _tiling_puffs(size: int, cells: int, rng: np.random.Generator) -> np.ndarray:
    """Round bumps, 1 at their middles, one at a random place in each of cells x cells squares; tiling."""
    points = rng.uniform(0, 1, (cells, cells, 2))
    y, x = np.mgrid[0:size, 0:size] / size * cells
    column, row = x.astype(int), y.astype(int)
    nearest = np.full((size, size), 9.0)
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            point = points[(row + dy) % cells, (column + dx) % cells]
            nearest = np.minimum(nearest, np.hypot(column + dx + point[..., 0] - x, row + dy + point[..., 1] - y))
    return np.clip(1 - nearest, 0, 1)


def clouds() -> Path:
    """The sky's: puffy clouds' thickness in red, thin streaks in green, stars in blue; tiling."""
    size = 1024
    rng = np.random.default_rng(5)
    banks = tiling_height(size, waves=60, min_freq=2, max_freq=6, falloff=1.1, seed=23) * 1.3
    puffs = sum(weight * _tiling_puffs(size, cells, rng) for cells, weight in ((9, 0.55), (20, 0.28), (44, 0.14), (90, 0.06)))
    thickness = np.clip(banks + puffs - 0.62, 0, None)
    thickness = 1 - np.exp(-thickness * 1.7)  # toward 1 without reaching it: a flat top would show
    streaks = tiling_height(size, waves=140, min_freq=2, max_freq=26, falloff=0.9, seed=31, max_freq_x=11)
    streaks = np.clip(streaks * 1.6 - 0.15, 0, 1) * np.clip(banks * 0.8 + 0.6, 0, 1)
    stars = np.zeros((size, size))
    y, x = np.mgrid[0:size, 0:size]
    for _ in range(420):
        cx, cy = rng.uniform(4, size - 4, 2)
        brightness, radius = rng.uniform(0.25, 1.0) ** 2, rng.uniform(0.8, 1.5)
        x0, y0 = int(cx) - 4, int(cy) - 4
        patch = np.s_[y0:y0 + 9, x0:x0 + 9]
        distance = np.hypot(x[patch] - cx, y[patch] - cy)
        stars[patch] = np.maximum(stars[patch], brightness * np.exp(-(distance / radius) ** 2))
    rgb = np.round(np.stack([thickness, streaks, stars], axis=-1) * 255).astype(np.uint8)
    return _save(Image.fromarray(rgb, "RGB"), "T_Clouds")


def map_icons() -> list[Path]:
    """Each ship type's map icon: its hull from above, the widest of its waterline and its rail (past a
    tumblehome amidships, round a counter aft) from the stern's transom to
    the stem, bow up, white on clear, the length filling the square; the maps size it by the length.
    Also the village's: a house from above, a square roof with a ridge across its middle, one slope white
    and the other shaded. And the fort's: its horseshoe plan from above, the round front up,
    shaded inside the walls, the embrasures cut through the front."""
    import importlib  # noqa: PLC0415 - the ship builders load Blender's modules, only needed here

    import bpy  # noqa: F401, PLC0415 - loading Blender makes mathutils importable for the ship builders

    from builders.ship.hull import half_beam, rail_height, side  # noqa: PLC0415

    made = []
    for name in ("sloop", "brig", "frigate", "giant"):
        p = importlib.import_module(f"builders.{name}").PARAMS
        big = MAP_ICON_SIZE * MAP_ICON_SUPERSAMPLE
        margin = big * 0.03
        scale = (big - 2 * margin) / p["length"]
        centre = big / 2
        edge = []
        for i in range(MAP_ICON_STATIONS + 1):
            s = i / MAP_ICON_STATIONS
            widest = max(half_beam(p, s), side(p, s, rail_height(p, s)))
            edge.append((centre + widest * scale, big - margin - s * p["length"] * scale))
        outline = edge + [(centre, margin)] + [(2 * centre - x, y) for x, y in reversed(edge)]
        image = Image.new("RGBA", (big, big), (255, 255, 255, 0))
        ImageDraw.Draw(image).polygon(outline, fill=(255, 255, 255, 255))
        made.append(_save(image.resize((MAP_ICON_SIZE, MAP_ICON_SIZE), Image.LANCZOS), f"T_MapIcon_{name.title()}"))
    made.append(_village_icon())
    made.append(_fort_icon())
    return made


def _village_icon() -> Path:
    big = MAP_ICON_SIZE * MAP_ICON_SUPERSAMPLE
    low = big * VILLAGE_ICON_MARGIN
    high = big - low
    ridge = (high - low) * VILLAGE_ICON_RIDGE / 2
    middle = big / 2
    image = Image.new("RGBA", (big, big), (255, 255, 255, 0))
    draw = ImageDraw.Draw(image)
    draw.rectangle([low, low, middle, high], fill=(255, 255, 255, 255))
    draw.rectangle([middle, low, high, high], fill=(*VILLAGE_ICON_SHADE, 255))
    draw.rectangle([middle - ridge, low, middle + ridge, high], fill=(*VILLAGE_ICON_RIDGE_SHADE, 255))
    return _save(image.resize((MAP_ICON_SIZE, MAP_ICON_SIZE), Image.LANCZOS), "T_MapIcon_Village")


def _fort_icon() -> Path:
    big = MAP_ICON_SIZE * MAP_ICON_SUPERSAMPLE
    low = big * FORT_ICON_MARGIN
    high = big - low
    width = high - low
    radius = width / 2
    middle = big / 2
    front = low + radius  # where the round front meets the straight flanks
    wall = width * FORT_ICON_WALL
    image = Image.new("RGBA", (big, big), (255, 255, 255, 0))
    draw = ImageDraw.Draw(image)
    _horseshoe(draw, middle, front, radius, high, (255, 255, 255, 255))
    _horseshoe(draw, middle, front, radius - wall, high - wall, (*FORT_ICON_SHADE, 255))
    half_gap = width * FORT_ICON_EMBRASURE / 2
    for i in range(FORT_ICON_GUNS):
        angle = np.pi * (i + 0.5) / FORT_ICON_GUNS  # spread over the half-round, none on the flanks
        out = np.array([-np.cos(angle), -np.sin(angle)])
        side = np.array([-out[1], out[0]])
        centre = np.array([middle, front])
        inner, outer = centre + out * (radius - wall * 1.2), centre + out * (radius + wall)
        corners = [inner + side * half_gap, outer + side * half_gap, outer - side * half_gap, inner - side * half_gap]
        draw.polygon([tuple(c) for c in corners], fill=(255, 255, 255, 0))
    return _save(image.resize((MAP_ICON_SIZE, MAP_ICON_SIZE), Image.LANCZOS), "T_MapIcon_Fort")


def _horseshoe(draw: ImageDraw.ImageDraw, middle: float, front: float, radius: float, back: float, fill: tuple) -> None:
    """A half-round of `radius` about (`middle`, `front`), facing up, and the flanks straight down to `back`, filled."""
    draw.pieslice([middle - radius, front - radius, middle + radius, front + radius], 180, 360, fill=fill)
    draw.rectangle([middle - radius, front, middle + radius, back], fill=fill)


APP_ICON_SIZE = 1024
APP_ICON_SUPERSAMPLE = 4


def app_icon() -> list[Path]:
    """The app's icon, flat: a brig under sail on a flat sea under a banded sky, its bow to the right,
    in the game's colours (a black hull with an ochre band, cream sails, a black flag); the ship inside
    the middle two thirds, the adaptive icon's safe circle. Drawn at 4x and reduced. Also a clear
    square, the adaptive icon's foreground over this as its background."""
    k = APP_ICON_SUPERSAMPLE
    image = Image.new("RGB", (APP_ICON_SIZE * k, APP_ICON_SIZE * k))
    draw = ImageDraw.Draw(image)

    def at(x: float, y: float) -> tuple[float, float]:
        return (x * k, y * k)

    def shape(points: list[tuple[float, float]], colour: tuple[int, int, int]) -> None:
        draw.polygon([at(x, y) for x, y in points], fill=colour)

    for top, colour in ((0, (118, 176, 222)), (330, (146, 194, 232)), (520, (176, 212, 238))):
        draw.rectangle([0, top * k, image.width, image.height], fill=colour)
    draw.rectangle([0, 660 * k, image.width, image.height], fill=(34, 112, 150))
    draw.rectangle([0, 800 * k, image.width, image.height], fill=(24, 86, 122))
    for x, y, w in ((120, 720, 120), (720, 735, 150), (300, 850, 170), (650, 900, 110), (90, 930, 90)):
        draw.rounded_rectangle([x * k, y * k, (x + w) * k, (y + 10) * k], radius=5 * k, fill=(214, 236, 242))
    wood = (92, 62, 36)
    cream = (240, 232, 210)
    shade = (214, 204, 180)
    shape([(250, 610), (800, 590), (760, 690), (300, 700)], (22, 22, 24))
    shape([(252, 618), (796, 600), (790, 622), (256, 640)], (214, 170, 72))
    draw.line([at(790, 595), at(905, 545)], fill=wood, width=10 * k)
    for x in (420, 610):
        draw.rectangle([(x - 6) * k, 220 * k, (x + 6) * k, 600 * k], fill=wood)
    for x, scale in ((420, 1.0), (610, 1.05)):
        for top, bottom, half_top, half_bottom in ((250, 330, 62, 74), (340, 440, 78, 92), (450, 570, 96, 112)):
            ht, hb = half_top * scale, half_bottom * scale
            shape([(x - ht, top), (x + ht, top), (x + hb + 8, bottom), (x - hb + 8, bottom)], cream)
            shape([(x + ht * 0.4, top), (x + ht, top), (x + hb + 8, bottom), (x + hb * 0.4 + 8, bottom)], shade)
    shape([(622, 270), (880, 556), (650, 560)], cream)
    shape([(412, 300), (412, 575), (282, 575), (300, 340)], shade)
    shape([(606, 190), (606, 222), (668, 214), (668, 186)], (20, 20, 22))
    draw.rectangle([603 * k, 186 * k, 609 * k, 225 * k], fill=wood)
    icon = _save(image.resize((APP_ICON_SIZE, APP_ICON_SIZE), Image.LANCZOS), "T_AppIcon")
    clear = _save(Image.new("RGBA", (APP_ICON_SIZE, APP_ICON_SIZE), (0, 0, 0, 0)), "T_AppIconClear")
    return [icon, clear]


TEXTURES = {
    "water_normals": water_normals,
    "palette": palette,
    "sail_canvas": sail_canvas,
    "hull_planks": hull_planks,
    "deck_planks": deck_planks,
    "flag": flag,
    "hull_marks": hull_marks,
    "spar_wood": spar_wood,
    "ship_wood": ship_wood,
    "rope": rope,
    "particles": particles,
    "clouds": clouds,
    "map_icons": map_icons,
    "app_icon": app_icon,
}


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("name", choices=sorted(TEXTURES))
    args = parser.parse_args()
    print(f"texture: {TEXTURES[args.name]()}")


if __name__ == "__main__":
    main()
