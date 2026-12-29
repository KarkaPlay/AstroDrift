"""Renders the game icon (RuStore page icon, variant B) for Unity.

Writes Assets/Icon.png (full icon) and the two Android adaptive layers,
Assets/IconBG.png and Assets/IconFG.png. Coordinates are the 512x512 canvas
of the store icon. An adaptive layer is 108dp and the launcher shows about
72dp of it, so a layer covers 768 units: the 512 canvas plus 128 on each side.

Run: uv run --no-project --with pillow --with numpy --with scipy python ArtSource/AppIcon/make_icons.py
"""
import math
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import distance_transform_edt

ASSETS = Path(__file__).resolve().parents[2] / "Assets"
SIZE = 1024
SS = 4  # supersampling
RED, RED_DARK = (0xE3, 0x18, 0x2B), (0x8E, 0x0A, 0x22)
SHARD_DARK, SHARD_LIGHT = "#4A0414", "#6E0A1E"

# Shard outlines continue past the 512 canvas to fill the adaptive layer.
SHARDS = [
    ([(-140, -140), (274, -140), (232, 70), (170, 128), (190, 196), (96, 262), (-140, 217)], SHARD_DARK),
    ([(-140, -140), (274, -140), (232, 70), (120, 60), (60, 150), (-140, 150)], SHARD_LIGHT),
    ([(660, 327), (420, 276), (356, 340), (372, 420), (318, 470), (355, 660), (660, 660)], SHARD_DARK),
    ([(660, 327), (420, 276), (356, 340), (440, 372), (470, 450), (660, 450)], SHARD_LIGHT),
]
FLAME = [(0, -.10), (.15, -.10), (0, -1.35), (-.15, -.10)]
SHIP = [
    ([(x * 1.25, y) for x, y in FLAME], "#FFB400"),
    ([(x * .62, y * .8) for x, y in FLAME], "#FFF06A"),
    ([(0, .45), (.30, -.25), (.10, -.17), (-.10, -.17), (-.30, -.25)], "#FFFFFF"),
    ([(0, .45), (.30, -.25), (.10, -.17), (0, -.17)], "#F3CDD2"),
    ([(0, .20), (.055, .02), (0, -.06), (-.055, .02)], SHARD_DARK),
]


def ship_polys(scale=1.0):
    """Ship and flame on the canvas, scaled around the canvas centre."""
    a, k = math.radians(40), 400
    for pts, color in SHIP:
        out = []
        for x, y in pts:
            px = 292 + k * (x * math.cos(a) + y * math.sin(a))
            py = 214 + k * (x * math.sin(a) - y * math.cos(a))
            out.append((256 + (px - 256) * scale, 256 + (py - 256) * scale))
        yield out, color


def gradient(origin, span):
    """Canvas radial gradient from circle (330,170,r30) to circle (256,256,r400)."""
    n = SIZE * SS
    axis = (origin + (np.arange(n) + .5) * span / n).astype(np.float32)
    x, y = np.meshgrid(axis - 330, axis - 170)
    dx, dy, r0, dr = -74, 86, 30, 370
    a = dx * dx + dy * dy - dr * dr
    b = x * dx + y * dy + r0 * dr
    c = x * x + y * y - r0 * r0
    t = np.clip((b - np.sqrt(b * b - a * c)) / a, 0, 1)[..., None]
    rgb = np.array(RED, np.float32) * (1 - t) + np.array(RED_DARK, np.float32) * t
    return Image.fromarray((rgb + .5).astype(np.uint8), "RGB")


def draw(img, polys, origin, span):
    d, k = ImageDraw.Draw(img), SIZE * SS / span
    for pts, color in polys:
        d.polygon([((x - origin) * k, (y - origin) * k) for x, y in pts], fill=color)
    return img


def shrink(img):
    return img.resize((SIZE, SIZE), Image.BOX)


def bleed(img):
    """Copy edge colours into transparent pixels so scaling leaves no dark fringe."""
    px = np.array(img)
    idx = distance_transform_edt(px[..., 3] == 0, return_distances=False, return_indices=True)
    px[..., :3] = px[..., :3][tuple(idx)]
    return Image.fromarray(px, "RGBA")


full = draw(draw(gradient(0, 512), SHARDS, 0, 512), ship_polys(), 0, 512)
shrink(full).save(ASSETS / "Icon.png", optimize=True)
shrink(draw(gradient(-128, 768), SHARDS, -128, 768)).save(ASSETS / "IconBG.png", optimize=True)
# Slightly smaller ship: its nose stays inside the 66dp zone no launcher mask cuts.
layer = Image.new("RGBA", (SIZE * SS, SIZE * SS), (0, 0, 0, 0))
bleed(shrink(draw(layer, ship_polys(.9), -128, 768))).save(ASSETS / "IconFG.png", optimize=True)
