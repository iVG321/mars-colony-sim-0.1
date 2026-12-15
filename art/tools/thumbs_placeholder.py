"""Placeholder build-menu thumbs (128 px and @2x 256 px) for kinds that have no icon yet.

Stand-in art: a faceted isometric model on a dark ground with a soil patch, drawn with
iso.py. It is NOT the AI-generated look of the sheet-cut thumbs in game/art/thumbs; swap
in a sheet-cut icon when one exists (same file names, same sizes).

Run from the repo root:  python art/tools/thumbs_placeholder.py
"""
import math
import os
import random
import sys

from PIL import Image, ImageDraw

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from iso import Scene  # noqa: E402

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "game", "art", "thumbs")
CANVAS = 512          # final square, before the 2x / 1x down-sampling
SS = 2                # supersampling inside the Scene
BG = (34, 32, 36)
SOIL = (168, 92, 58)
SOIL_EDGE = (112, 58, 38)

WHITE = (226, 222, 212)
STEEL = (178, 184, 190)
DARK = (58, 60, 66)
ORANGE = (214, 122, 46)
DOOR = (96, 102, 110)
GLASS = (70, 120, 160)
PLANT = (74, 146, 78)
PLANT_LIT = (112, 178, 96)
LED = (206, 92, 226)
ICE = (206, 230, 244)
ICE_SHADE = (150, 190, 214)


def new_scene():
    return Scene(CANVAS, CANVAS, 56, (CANVAS / 2, CANVAS * 0.6), ss=SS)


def ground(scene, radius=3.3):
    """A soil disc at z=0, edge darker, speckled, like the sheet-cut thumbs."""
    rnd = random.Random(11)
    ring = [(radius * 1.04 * math.cos(a), radius * 1.04 * math.sin(a), 0.0)
            for a in [i * 2 * math.pi / 96 for i in range(96)]]
    base = [(radius * math.cos(a), radius * math.sin(a), 0.0)
            for a in [i * 2 * math.pi / 96 for i in range(96)]]
    scene.faces.append((-1e9, ring, SOIL_EDGE))
    scene.faces.append((-1e9 + 1, base, SOIL))
    for _ in range(260):
        r = rnd.uniform(0, radius * 0.95)
        a = rnd.uniform(0, 2 * math.pi)
        x, y = r * math.cos(a), r * math.sin(a)
        size = rnd.uniform(0.05, 0.22)
        col = rnd.choice([(140, 74, 46), (196, 116, 74), (120, 62, 40), (210, 136, 92)])
        pts = [(x + size * math.cos(t), y + size * math.sin(t), 0.0)
               for t in [k * 2 * math.pi / 6 for k in range(6)]]
        scene.faces.append((-1e9 + 2, pts, col))


def render(scene, kind):
    W = CANVAS * SS
    img = Image.new("RGB", (W, W), BG)
    d = ImageDraw.Draw(img)
    for depth, pts, color in sorted(scene.faces, key=lambda f: f[0]):
        poly = [scene.proj(p) for p in pts]
        d.polygon(poly, fill=color, outline=tuple(max(0, c - 30) for c in color))
    img = img.resize((CANVAS, CANVAS), Image.LANCZOS)
    os.makedirs(OUT, exist_ok=True)
    img.resize((256, 256), Image.LANCZOS).save(os.path.join(OUT, f"{kind}@2x.png"))
    img.resize((128, 128), Image.LANCZOS).save(os.path.join(OUT, f"{kind}.png"))


def salad_shelf():
    """A grow rack: four posts, three shelves of plants with a violet LED strip under each."""
    s = new_scene()
    ground(s)
    W, D = 2.0, 1.0
    x0, y0 = -W / 2, -D / 2
    for x in (x0, x0 + W - 0.08):
        for y in (y0, y0 + D - 0.08):
            s.box(x, y, 0, 0.08, 0.08, 2.3, DARK)
    for i, z in enumerate((0.25, 1.0, 1.75)):
        s.box(x0, y0, z, W, D, 0.07, WHITE)                   # shelf
        s.box(x0 + 0.1, y0 + 0.1, z + 0.07, W - 0.2, D - 0.2, 0.22, PLANT)  # tray of plants
        s.box(x0 + 0.1, y0 + 0.1, z + 0.07 + 0.22, W - 0.2, D - 0.2, 0.05, PLANT_LIT)
        s.box(x0 + 0.05, y0 - 0.02, z + 0.45, W - 0.1, 0.05, 0.05, LED)   # LED bar on the front
    s.box(x0 - 0.1, y0 - 0.1, 2.3, W + 0.2, D + 0.2, 0.08, WHITE)     # top cover
    return s, "salad_shelf"


def medbay():
    """A small sick bay: white hull, an orange band, a door, a lit window and a roof vent."""
    s = new_scene()
    ground(s)
    x0, y0 = -2.0, -1.2
    s.box(x0, y0, 0, 4.0, 2.4, 2.4, WHITE)
    s.box(x0 - 0.05, y0 - 0.05, 2.4, 4.1, 2.5, 0.12, STEEL)           # roof lip
    s.box(-0.5, -0.5, 2.52, 1.0, 0.8, 0.22, DARK)                      # roof vent
    s.box(x0, y0, 0.3, 4.0, 2.4, 0.12, ORANGE)                          # band
    s.panel([(-0.45, y0 + 2.4 + 0.01, 0.35), (0.45, y0 + 2.4 + 0.01, 0.35),
             (0.45, y0 + 2.4 + 0.01, 2.0), (-0.45, y0 + 2.4 + 0.01, 2.0)], DOOR, bias=0.6)
    s.panel([(x0 + 4.0 + 0.01, -0.7, 0.9), (x0 + 4.0 + 0.01, 0.7, 0.9),
             (x0 + 4.0 + 0.01, 0.7, 1.8), (x0 + 4.0 + 0.01, -0.7, 1.8)], GLASS, bias=0.6)
    return s, "medbay"


def ice_melter():
    """An outdoor melt rig on a skid: a steel tank, a control box, a pump, pipes, an ice pile."""
    s = new_scene()
    ground(s)
    s.box(-1.6, -1.0, 0, 3.2, 2.0, 0.3, DARK)                                  # skid
    s.cyl((0.4, 0.0, 0.3), "z", 0.75, 1.9, STEEL, n=40)                         # melt tank
    s.box(-1.3, -0.75, 0.3, 0.8, 1.5, 1.6, WHITE)                               # control box
    s.box(-1.3, -0.75, 1.2, 0.8, 1.5, 0.08, ORANGE)
    s.cyl((-0.45, 0.25, 0.45), "x", 0.22, 0.55, DARK, n=20)                     # pump
    s.beam((0.4, 0.0, 2.2), (0.4, 0.9, 2.3), 0.16, DARK)                         # pipe over the tank
    s.beam((-0.45, 0.25, 0.7), (0.4, 0.0, 0.7), 0.14, DARK)                      # pump to tank
    for (x, y, w, h) in [(2.1, -0.7, 0.9, 0.6), (2.8, 0.2, 0.7, 0.45), (2.2, 0.9, 0.6, 0.35)]:
        s.box(x, y, 0, w, w, h, ICE)                                            # ice pile
        s.box(x + w * 0.6, y, 0, w * 0.4, w, h * 0.7, ICE_SHADE)
    return s, "ice_melter"


if __name__ == "__main__":
    for build in (salad_shelf, medbay, ice_melter):
        scene, kind = build()
        render(scene, kind)
        print("wrote", kind)
