"""Draws the logo, the app icon and the README banner. Needs Pillow. Run from anywhere: python tools/make_logo.py"""
import math
import random
from pathlib import Path
from PIL import Image, ImageChops, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parent.parent
INK, RED, SHINE, STEEL, NOTE, FOLD = "#1F1410", "#C4242B", "#EF8A80", "#7E8B92", "#F4D35E", "#C99F2E"
SS = 4  # drawn this much larger, then scaled down


def heart(r):
    pts = []
    for i in range(240):
        t = 2 * math.pi * i / 240
        pts.append((16 * math.sin(t) ** 3 / 16 * r, -(13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t)) / 16 * r - r * 0.06))
    return pts


def cog(r, teeth=8, depth=0.24):
    pts = []
    for i in range(teeth):
        a = 2 * math.pi * (i + 0.5) / teeth
        for off, rad in ((-0.27, r * (1 - depth)), (-0.17, r), (0.17, r), (0.27, r * (1 - depth))):
            b = a + off * 2 * math.pi / teeth
            pts.append((rad * math.cos(b), rad * math.sin(b)))
    return pts


def mark(size):
    """The note with half a heart and half a cog. Small sizes get fatter lines and no tilt."""
    small = size <= 32
    s = size * SS
    c, line = s / 2, s * (0.062 if small else 0.034)
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    lo, hi, fold = s * (0.04 if small else 0.09), s * (0.96 if small else 0.91), s * (0.0 if small else 0.17)

    note = [(lo, lo), (hi, lo), (hi, hi - fold), (hi - fold, hi), (lo, hi)] if fold else [(lo, lo), (hi, lo), (hi, hi), (lo, hi)]
    if not small:  # a hand-cut edge
        rnd = random.Random(7)
        rough = []
        for (x0, y0), (x1, y1) in zip(note, note[1:] + note[:1]):
            for k in range(6):
                f = k / 6
                j = 0 if k == 0 else s * 0.005
                rough.append((x0 + (x1 - x0) * f + rnd.uniform(-j, j), y0 + (y1 - y0) * f + rnd.uniform(-j, j)))
        note = rough
    outline(d, note, NOTE, line)
    if fold:
        outline(d, [(hi, hi - fold), (hi - fold * 0.92, hi - fold * 0.92), (hi - fold, hi)], FOLD, line * 0.8)

    r = s * (0.36 if small else 0.29)
    left, right = Image.new("L", (s, s), 0), Image.new("L", (s, s), 0)
    ImageDraw.Draw(left).rectangle((0, 0, c, s), fill=255)
    ImageDraw.Draw(right).rectangle((c, 0, s, s), fill=255)
    for half, shape, fill in ((left, heart(r * 1.04), RED), (right, cog(r * 1.06), STEEL)):
        layer = Image.new("RGBA", (s, s), (0, 0, 0, 0))
        ld = ImageDraw.Draw(layer)
        outline(ld, [(c + x, c + y) for x, y in shape], fill, line)
        if fill == STEEL:
            hole = r * 0.36
            ld.ellipse((c - hole - line / 2, c - hole - line / 2, c + hole + line / 2, c + hole + line / 2), fill=INK)
            ld.ellipse((c - hole + line / 2, c - hole + line / 2, c + hole - line / 2, c + hole - line / 2), fill=NOTE)
        elif not small:
            ld.line([(c - r * 0.74, c - r * 0.28), (c - r * 0.62, c - r * 0.53), (c - r * 0.42, c - r * 0.6)], fill=SHINE, width=int(line * 1.1), joint="curve")
        layer.putalpha(ImageChops.multiply(layer.getchannel("A"), half))
        img.alpha_composite(layer)
    # The seam covers the full height of both halves.
    ImageDraw.Draw(img).line([(c, c - r * 1.12), (c, c + r * 1.16)], fill=INK, width=int(line))
    if not small:
        img = img.rotate(5, Image.BICUBIC)
    return img.resize((size, size), Image.LANCZOS)


def outline(d, pts, fill, width):
    d.polygon(pts, fill=fill)
    d.line(pts + pts[:2], fill=INK, width=int(width), joint="curve")


def banner(text, sub):
    fonts = ROOT / "src/BasementKeeper.App/Assets/Fonts"
    img = Image.new("RGBA", (1280, 320), (0, 0, 0, 0))
    img.alpha_composite(mark(300), (10, 10))
    d = ImageDraw.Draw(img)
    d.text((340, 52), "Basement Keeper", font=ImageFont.truetype(str(fonts / "LondrinaSolid-Black.ttf"), 132), fill=text)
    d.text((346, 212), "Mods, load order and saves for Isaac", font=ImageFont.truetype(str(fonts / "AtkinsonHyperlegible-Regular.ttf"), 42), fill=sub)
    return img


def main():
    assets, app = ROOT / "assets", ROOT / "src/BasementKeeper.App/Assets"
    assets.mkdir(exist_ok=True)
    mark(1024).save(assets / "icon.png")
    sizes = [256, 128, 64, 48, 32, 24, 20, 16]
    marks = [mark(n) for n in sizes]
    marks[0].save(app / "icon.ico", sizes=[(n, n) for n in sizes], append_images=marks[1:])
    mark(104).save(app / "logo.png")
    banner("#1F1410", "#5A4A40").save(assets / "logo-light.png")
    banner("#F3E3C0", "#C9B797").save(assets / "logo-dark.png")


if __name__ == "__main__":
    main()
