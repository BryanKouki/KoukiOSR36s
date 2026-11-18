"""Generates system/boot/bootlogo.bmp: the KoukiOS cat (white line art on black) peeking from the right edge, 640x480.

PC only (Pillow). Usage: python gen_bootlogo.py
The art is system/boot/cat_outline.bmp (the approved cat, exact). The only change: the outline was cut where the
drawing touched its own frame, leaving the tip of the right ear open (top) and a gap in the left ear (left side).
Both are closed here with strokes of the same width (3 px). 24-bit BMP, same size as the factory one (921,654 bytes).
"""
import os
import sys

from PIL import Image, ImageDraw

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from brand_koukios import SYSTEM_DIR  # noqa: E402

W, H, MARGIN, S = 640, 480, 0.05, 4  # S: supersampling for the new strokes


def close_tips(img):
    big = Image.new("L", (W * S, H * S), 0)
    d = ImageDraw.Draw(big)
    # right ear: the two sides stop at y=40 (x 575 and 583); a rounded tip joins them
    tip = [(569, 42.5), (572, 39.5), (575.5, 37.8), (579, 37.3), (582.5, 37.8), (586, 39.5), (589, 42.5)]
    d.line([(x * S, y * S) for x, y in tip], fill=255, width=3 * S, joint="curve")
    # left ear: the outer side is a 1 px column at x=314 with a hole at y 175..186; same 3 px stroke there
    d.line([(315.5 * S, 168 * S), (315.5 * S, 204 * S)], fill=255, width=3 * S)
    add = big.resize((W, H), Image.LANCZOS).point(lambda v: 255 if v > 110 else 0)
    return Image.composite(Image.new("L", (W, H), 255), img, add)


def connected(img, a, b):
    """True when pixels a and b are on the same white stroke (4-neighbour flood fill)."""
    px, seen, todo = img.load(), {a}, [a]
    while todo:
        x, y = todo.pop()
        if (x, y) == b:
            return True
        for n in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
            if 0 <= n[0] < W and 0 <= n[1] < H and n not in seen and px[n] > 40:
                seen.add(n)
                todo.append(n)
    return False


if __name__ == "__main__":
    art = Image.open(os.path.join(SYSTEM_DIR, "boot", "cat_outline.bmp")).convert("L")
    before = art.copy()
    cat = close_tips(art)
    # self-check: the two sides of each ear are now one stroke, and nothing else of the art changed
    assert not connected(before, (568, 40), (590, 40)) and connected(cat, (568, 40), (590, 40)), "right ear tip"
    assert not connected(before, (314, 174), (314, 187)) and connected(cat, (314, 174), (314, 187)), "left ear side"
    changed = [(x, y) for y in range(H) for x in range(W) if cat.getpixel((x, y)) != before.getpixel((x, y))]
    assert all(560 <= x <= 600 and 30 <= y <= 50 or 310 <= x <= 320 and 160 <= y <= 210 for x, y in changed), "art changed"
    box = cat.getbbox()
    assert box[1] >= H * MARGIN, f"ear tip above the safe area: {box}"
    screen = Image.merge("RGB", (cat, cat, cat))
    out = os.path.join(SYSTEM_DIR, "boot", "bootlogo.bmp")
    screen.save(out, "BMP")
    assert os.path.getsize(out) == 921654, os.path.getsize(out)
    screen.save(os.path.join(SYSTEM_DIR, "boot", "splash.png"))
    print(f"{out}: cat {box}, {len(changed)} pixels added")
