"""Generates system/boot/bootlogo.bmp: the KoukiOS cat (white line art on black) peeking from the right edge, 640x480.

PC only (Pillow). Usage: python gen_bootlogo.py
The art is system/boot/cat_outline.bmp (the approved cat). Changes, all at the ears:
- right ear: the outline was cut where the drawing touched its frame, leaving the tip open; it is closed with a round
  arch that continues both sides (no flat top);
- left ear: its outer side went straight up and met the top in a square corner; that corner is redrawn as one curve,
  the side bowing out a little and rounding into the top (as asked: "a orelha do gato tipo assim, não uma reta").
Strokes are the art's own width (3 px), drawn 4x larger and reduced. 24-bit BMP, same size as the factory one
(921,654 bytes).
"""
import os
import sys

from PIL import Image, ImageDraw

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from brand_koukios import SYSTEM_DIR  # noqa: E402

W, H, MARGIN, S = 640, 480, 0.05, 4  # S: supersampling for the new strokes
LEFT_EAR = (300, 160, 348, 221)  # the square corner: erased, then redrawn as a curve (x0, y0, x1, y1), nothing else in it
RIGHT_EAR = (556, 30, 604, 47)   # the open tip and the cut ends of its sides: erased, then one arch from lower down


def bezier(p0, p1, p2, p3, n=64):
    return [tuple((1 - t) ** 3 * a + 3 * (1 - t) ** 2 * t * b + 3 * (1 - t) * t ** 2 * c + t ** 3 * d
                  for a, b, c, d in zip(p0, p1, p2, p3)) for t in (i / n for i in range(n + 1))]


def round_ears(img):
    img = img.copy()
    img.paste(0, LEFT_EAR)
    img.paste(0, RIGHT_EAR)
    big = Image.new("L", (W * S, H * S), 0)
    d = ImageDraw.Draw(big)

    def stroke(pts, width):
        d.line([(x * S, y * S) for x, y in pts], fill=255, width=round(width * S), joint="curve")

    # right ear: its sides are ~4 px thick; at y 47 their centres are x 563.5 and 595.5, rising at dx/dy 1.05 (left)
    # and 1.2 (right). The arch leaves each one along its own direction: a round tip, no flat top, no step
    stroke(bezier((563.5, 47.5), (576, 35.5), (581.5, 35.5), (595.5, 47.5)), 4.2)
    # left ear: from the lower side (centre x 321.5 at y 221, going up-left at dx/dy 0.45) bowing out to x ~310, then
    # round into the top line at x 348 (centre y 168.5, nearly level)
    stroke(bezier((321.5, 221.5), (299, 196), (303, 167.5), (349, 168.5)), 3)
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
    cat = round_ears(art)
    # self-check: each ear is one closed stroke, the square corner is gone, nothing else of the art changed
    assert not connected(before, (562, 48), (597, 48)) and connected(cat, (562, 48), (597, 48)), "right ear tip"
    assert connected(cat, (323, 224), (355, 170)), "left ear: lower side joined to the top"
    assert cat.getpixel((315, 168)) == 0 and cat.getpixel((315, 190)) == 0, "left ear: the square corner is still there"
    assert min(x for y in range(175, 215) for x in range(300, 330) if cat.getpixel((x, y)) > 128) <= 312, "left ear: no bow"
    top = [y for y in range(30, 45) if cat.getpixel((579, y)) > 128][0]
    flat = sum(1 for x in range(570, 590) if cat.getpixel((x, top)) > 128)
    changed = [(x, y) for y in range(H) for x in range(W) if cat.getpixel((x, y)) != before.getpixel((x, y))]
    assert all(554 <= x <= 606 and 28 <= y <= 50 or 295 <= x <= 352 and 158 <= y <= 224 for x, y in changed), "art changed"
    box = cat.getbbox()
    assert box[1] >= H * MARGIN, f"ear tip above the safe area: {box}"
    screen = Image.merge("RGB", (cat, cat, cat))
    out = os.path.join(SYSTEM_DIR, "boot", "bootlogo.bmp")
    screen.save(out, "BMP")
    assert os.path.getsize(out) == 921654, os.path.getsize(out)
    screen.save(os.path.join(SYSTEM_DIR, "boot", "splash.png"))
    print(f"{out}: cat {box}, {len(changed)} pixels changed (right ear tip {flat} px across its top)")
