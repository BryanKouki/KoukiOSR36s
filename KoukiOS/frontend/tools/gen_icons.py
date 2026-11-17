"""Generates assets/icons.atlas: 16x16 interface icons, drawn here (own art, simple strokes).

PC only (Pillow). Usage: python gen_icons.py <out.atlas>
Same format as font.atlas (KFNT, 4 bits of alpha); each icon is a "glyph" (order = enum ICO_* in ui.h).
"""
import struct
import sys

from PIL import Image, ImageDraw

S = 64  # draws at 64 and scales down to 16 (antialias)


def joystick(d):
    d.rounded_rectangle((8, 40, 56, 56), 6, fill=255)
    d.rectangle((29, 18, 35, 42), fill=255)
    d.ellipse((20, 4, 44, 28), fill=255)


def brush(d):
    d.polygon([(10, 30), (30, 10), (52, 32), (32, 52)], fill=255)
    d.polygon([(18, 30), (30, 18), (44, 32), (32, 44)], fill=0)
    d.ellipse((46, 40, 60, 58), fill=255)


def monitor(d):
    d.rounded_rectangle((4, 8, 60, 44), 5, fill=255)
    d.rectangle((26, 44, 38, 52), fill=255)
    d.rounded_rectangle((16, 52, 48, 58), 2, fill=255)


def sound(d):
    d.polygon([(6, 24), (18, 24), (34, 10), (34, 54), (18, 40), (6, 40)], fill=255)
    d.arc((26, 18, 50, 46), -50, 50, fill=255, width=6)
    d.arc((26, 6, 62, 58), -50, 50, fill=255, width=6)


def floppy(d):
    d.polygon([(6, 6), (48, 6), (58, 16), (58, 58), (6, 58)], fill=255)
    d.rectangle((16, 6, 42, 22), fill=0)
    d.rectangle((32, 9, 38, 19), fill=255)
    d.rounded_rectangle((16, 34, 48, 52), 3, fill=0)


def info(d):
    d.ellipse((4, 4, 60, 60), fill=255)
    d.rectangle((28, 28, 36, 48), fill=0)
    d.ellipse((27, 14, 37, 24), fill=0)


def palette(d):
    d.ellipse((4, 6, 60, 58), fill=255)
    d.ellipse((34, 34, 50, 50), fill=0)
    for x, y in ((16, 22), (28, 14), (42, 18), (14, 36)):
        d.ellipse((x - 5, y - 5, x + 5, y + 5), fill=0)


def padrao(d):
    d.ellipse((4, 4, 60, 60), fill=255)
    for k in range(-60, 60, 12):
        d.line((k, 64, k + 64, 0), fill=0, width=4)


def gradient(d):
    d.rounded_rectangle((6, 10, 58, 54), 4, fill=255)
    for y in range(3):
        for x in range(6):
            if (x + y) % 2:
                d.rectangle((10 + x * 8, 26 + y * 8, 17 + x * 8, 33 + y * 8), fill=0)


def cube(d):
    d.polygon([(32, 4), (58, 18), (58, 46), (32, 60), (6, 46), (6, 18)], fill=255)
    d.line((6, 18, 32, 32, 58, 18), fill=0, width=4)
    d.line((32, 32, 32, 60), fill=0, width=4)


def arrow_down(d):
    d.line((14, 24, 32, 42, 50, 24), fill=255, width=9, joint="curve")


def arrow_left(d):
    d.polygon([(40, 14), (40, 50), (16, 32)], fill=255)


def arrow_right(d):
    d.polygon([(24, 14), (24, 50), (48, 32)], fill=255)


def controle(d):
    d.rounded_rectangle((2, 16, 62, 50), 14, fill=255)
    d.rectangle((12, 30, 26, 36), fill=0)
    d.rectangle((16, 26, 22, 40), fill=0)
    d.ellipse((40, 24, 48, 32), fill=0)
    d.ellipse((48, 32, 56, 40), fill=0)


def chart(d):
    for i, h in enumerate((18, 34, 26, 46)):
        d.rectangle((6 + i * 14, 58 - h, 16 + i * 14, 58), fill=255)


def carousel(d):
    d.rounded_rectangle((18, 8, 46, 56), 5, fill=255)
    d.rounded_rectangle((2, 16, 14, 48), 3, fill=255)
    d.rounded_rectangle((50, 16, 62, 48), 3, fill=255)


def power(d):
    d.arc((8, 10, 56, 58), -50, 230, fill=255, width=8)
    d.rounded_rectangle((28, 2, 36, 32), 3, fill=255)


def restart(d):
    d.arc((8, 8, 56, 56), 20, 320, fill=255, width=8)
    d.polygon([(38, 0), (60, 18), (34, 26)], fill=255)


ICONS = [joystick, brush, monitor, sound, floppy, info, palette, padrao, gradient, cube, arrow_down, arrow_left,
          arrow_right, controle, chart, carousel, power, restart]
CELL, COLS = 16, 8

if __name__ == "__main__":
    lines_ = (len(ICONS) + COLS - 1) // COLS
    atlas = Image.new("L", (COLS * CELL, lines_ * CELL), 0)
    for i, f in enumerate(ICONS):
        im = Image.new("L", (S, S), 0)
        f(ImageDraw.Draw(im))
        atlas.paste(im.resize((CELL, CELL), Image.LANCZOS), ((i % COLS) * CELL, (i // COLS) * CELL))
    px = atlas.tobytes()
    data = bytearray((px[i] >> 4) | ((px[i + 1] >> 4) << 4 if i + 1 < len(px) else 0) for i in range(0, len(px), 2))
    with open(sys.argv[1], "wb") as o:
        o.write(b"KFNT" + struct.pack("<4B2H", CELL, CELL, CELL, CELL, COLS, lines_) + data)
    print(f"{sys.argv[1]}: {len(ICONS)} icons, {12 + len(data)} B")
