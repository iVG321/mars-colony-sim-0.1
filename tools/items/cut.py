#!/usr/bin/env python3
"""Cuts the item sheets (sheets.json) into see-through pictures for the game: python3 tools/items/cut.py. Needs Pillow.

The ground is whatever dark, even stuff reaches in from a cell's edge: the floor and the shadow on it. What is dark inside an object stays, so black rock
gets no holes. Every object is then brought to one size, its longer side the same share of the picture.
"""
import json
from pathlib import Path
from PIL import Image, ImageChops, ImageDraw, ImageFilter

HERE = Path(__file__).resolve().parent
OUT = HERE.parent.parent / "game/art/items"
OVER_GROUND = 9     # a pixel this much brighter than the ground is the object's
CLOSE = 7           # gaps in an outline up to so many pixels wide are closed before the ground is let in
FILLS = 0.94        # the object's longer side, as a share of the picture


def cut(cell, scale):
    rgb = cell.convert("RGB")
    bright = ImageChops.lighter(ImageChops.lighter(*rgb.split()[:2]), rgb.split()[2])
    ground = sorted(bright.crop((0, 0, rgb.width, 6)).tobytes())[rgb.width * 3]
    calm = bright.filter(ImageFilter.MedianFilter(3))
    thing = calm.point(lambda v: 255 if v > ground + OVER_GROUND else 0)
    # close small gaps, let the ground in from the edge, and take the object back to its own outline
    size = 2 * round(CLOSE * scale / 2) + 1
    shut = padded(thing, size).filter(ImageFilter.MaxFilter(size)).filter(ImageFilter.MinFilter(size))
    ImageDraw.floodfill(shut, (0, 0), 128)
    mask = shut.point(lambda v: 0 if v == 128 else 255).crop((size, size, size + cell.width, size + cell.height))
    mask = largest(mask)
    soft = mask.filter(ImageFilter.MinFilter(3)).filter(ImageFilter.GaussianBlur(0.8 * scale))
    out = rgb.copy()
    out.putalpha(soft)
    return out.crop(soft.point(lambda v: 255 if v > 40 else 0).getbbox())


def padded(im, by):
    big = Image.new("L", (im.width + 2 * by, im.height + 2 * by), 0)
    big.paste(im, (by, by))
    return big


def largest(mask):
    """Only the object itself: crumbs lying round it are left out."""
    left, best, most = mask.copy(), None, 0
    while box := left.point(lambda v: 255 if v == 255 else 0).getbbox():
        row = left.crop((box[0], box[1], box[2], box[1] + 1))
        x = row.tobytes().index(255) + box[0]
        ImageDraw.floodfill(left, (x, box[1]), 100)
        one = left.point(lambda v: 255 if v == 100 else 0)
        if (n := one.histogram()[255]) > most:
            best, most = one, n
        ImageDraw.floodfill(left, (x, box[1]), 0)
    return best


def main():
    plan = json.loads((HERE / "sheets.json").read_text())
    px = plan["px"]
    OUT.mkdir(parents=True, exist_ok=True)
    for sheet in plan["sheets"]:
        im = Image.open(HERE / sheet["file"]).convert("RGB")
        high = im.height / len(sheet["rows"])
        for r, names in enumerate(sheet["rows"]):
            wide = im.width / len(names)
            for c, name in enumerate(names):
                if not name:
                    continue
                cell = im.crop((round(c * wide), round(r * high), round((c + 1) * wide), round((r + 1) * high)))
                thing = cut(cell, wide / 313)
                k = px * FILLS / max(thing.size)
                thing = thing.convert("RGBa").resize((round(thing.width * k), round(thing.height * k)), Image.LANCZOS).convert("RGBA")
                pic = Image.new("RGBA", (px, px))
                pic.paste(thing, ((px - thing.width) // 2, (px - thing.height) // 2))
                pic.save(OUT / f"{name}.png")
                print(name, thing.size)


if __name__ == "__main__":
    main()
