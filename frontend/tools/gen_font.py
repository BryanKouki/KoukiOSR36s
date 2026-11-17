"""Generates assets/font.atlas: monospaced bitmap font (4 bits of alpha per pixel) for the frontend's text.

PC only (Pillow). Usage: python gen_font.py <font.ttf> <out.atlas> [size_px]
Font used: Noto Sans Mono Regular (SIL OFL 1.1), the same one the device firmware ships.
Glyphs: ASCII 32..126 and Latin-1 160..255 (Portuguese/Spanish accents), 16 columns.
Format: 'KFNT' u8 cell_width, u8 cell_height, u8 advance, u8 baseline, u16 columns, u16 rows,
        then width*height atlas pixels (columns*width x rows*height), 2 pixels per byte (low nibble first).
"""
import struct
import sys

from PIL import Image, ImageDraw, ImageFont

CODES = list(range(32, 127)) + list(range(160, 256))
COLS = 16

if __name__ == "__main__":
    ttf, output = sys.argv[1], sys.argv[2]
    px = int(sys.argv[3]) if len(sys.argv) > 3 else 15
    f = ImageFont.truetype(ttf, px)
    asc, desc = f.getmetrics()
    av = round(f.getlength("M"))
    cw, ch = av + 1, asc + desc
    lines_ = (len(CODES) + COLS - 1) // COLS
    W, H = COLS * cw, lines_ * ch
    im = Image.new("L", (W, H), 0)
    d = ImageDraw.Draw(im)
    for i, c in enumerate(CODES):
        x, y = (i % COLS) * cw, (i // COLS) * ch
        d.text((x, y), chr(c), font=f, fill=255)
    px_ = im.tobytes()
    data = bytearray()
    for i in range(0, len(px_), 2):
        a = px_[i] >> 4
        b = (px_[i + 1] >> 4) if i + 1 < len(px_) else 0
        data.append(a | (b << 4))
    with open(output, "wb") as o:
        o.write(b"KFNT" + struct.pack("<4B2H", cw, ch, av, asc, COLS, lines_) + data)
    print(f"{output}: cell {cw}x{ch}, advance {av}, atlas {W}x{H}, {12 + len(data)} B")
