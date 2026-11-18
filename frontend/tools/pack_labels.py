"""Generates the label packs (one per system) from the card's ROMs partition. PC only (Pillow).

Usage: python pack_labels.py <roms_dir> <out> [--meshes DIR] [--systems FILE]
  <roms_dir>: the root of the ROMS partition on Windows (e.g. E:\\), with the gba/, psx/... folders
  <out>: usually <roms_dir>/koukios/labels
Image of each game, in order: <roms_dir>/koukios/labels_manual/<system>/<file without extension>.png|jpg,
then <thumbnail>, then <image> from gamelist.xml. Centre-cropped to the media's label proportion.

Pack: 'KLBL' u32 version=1, u32 n, n × {u32 FNV-1a hash of the file name, u32 offset} sorted
by hash, then the data (128x128 RGB565 each). The frontend reads only the visible labels.
"""
import argparse
import html
import os
import re
import struct

from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))


def fnv1a(text_):
    h = 2166136261
    for b in text_.encode("utf-8"):
        h = ((h ^ b) * 16777619) & 0xFFFFFFFF
    return h


def label_aspect(mesh_path):
    d = open(mesh_path, "rb").read()
    assert d[:4] == b"KMSH"
    nvc, nic, nvl, _nil = struct.unpack_from("<4H", d, 8)
    half_ = struct.unpack_from("<3f", d, 28)
    o = 56 + nvc * 12 + nic * 2
    xs, ys = [], []
    for i in range(nvl):
        x, y, _z = struct.unpack_from("<3h", d, o + i * 12)
        xs.append(x * half_[0] / 32767)
        ys.append(y * half_[1] / 32767)
    return (max(xs) - min(xs)) / (max(ys) - min(ys))


KEEP_MIN = 0.7  # crop only if >= 70% of the image stays; else the whole cover fits, never stretched (same in the Studio)


def fit_label(im, prop, anchor_y=0.5):
    """image -> label area of proportion prop (w/h): crop when little is lost, else the whole image centred on its
    border colour (a portrait Genesis/Master System box on a wide label keeps its title)"""
    w, h = im.size
    keep = min(w / h / prop, prop / (w / h))
    if keep >= KEEP_MIN:
        if w / h > prop:
            nw = round(h * prop)
            return im.crop(((w - nw) // 2, 0, (w - nw) // 2 + nw, h))
        nh = round(w / prop)
        y = max(0, min(h - nh, round((h - nh) * anchor_y)))
        return im.crop((0, y, w, y + nh))
    border = [im.getpixel((x, y)) for x in range(0, w, max(1, w // 16)) for y in (0, h - 1)] + \
             [im.getpixel((x, y)) for y in range(0, h, max(1, h // 16)) for x in (0, w - 1)]
    fill = tuple(sum(c[k] for c in border) // len(border) for k in range(3))
    cw, ch = (round(512 * prop), 512) if prop < 1 else (512, round(512 / prop))
    s = min(cw / w, ch / h)
    canvas = Image.new("RGB", (cw, ch), fill)
    canvas.paste(im.resize((max(1, round(w * s)), max(1, round(h * s))), Image.LANCZOS),
                 ((cw - round(w * s)) // 2, (ch - round(h * s)) // 2))
    return canvas


def to_565(img_path, prop):
    im = fit_label(Image.open(img_path).convert("RGB"), prop).resize((128, 128), Image.LANCZOS)
    out = bytearray()
    px = im.tobytes()
    for i in range(0, len(px), 3):
        r, g, b = px[i], px[i + 1], px[i + 2]
        out += struct.pack("<H", ((r >> 3) << 11) | ((g >> 2) << 5) | (b >> 3))
    return bytes(out)


def tag(bloco, name_):
    m = re.search(rf"<{name_}>\s*(.*?)\s*</{name_}>", bloco, re.S)
    return html.unescape(m[1]) if m else None


def read_media_map(fname):
    mapping = {}
    for line_ in open(fname, encoding="utf-8"):
        p = line_.split()
        if len(p) == 2 and not line_.startswith("#"):
            mapping[p[0]] = p[1]
    return mapping


def pack(roms_dir, system, prop, output):
    folder = os.path.join(roms_dir, system)
    gl = os.path.join(folder, "gamelist.xml")
    manual = os.path.join(roms_dir, "koukios", "labels_manual", system)
    entries = {}
    games = []
    if os.path.isfile(gl):
        txt = open(gl, encoding="utf-8", errors="replace").read()
        for bloco in re.findall(r"<game\b.*?</game>", txt, re.S):
            path_ = tag(bloco, "path")
            if path_:
                games.append((os.path.basename(path_), [tag(bloco, "thumbnail"), tag(bloco, "image")]))
    for base, images in games:
        candidates = []
        no_ext = os.path.splitext(base)[0]
        for ext in (".png", ".jpg", ".jpeg"):
            candidates.append(os.path.join(manual, no_ext + ext))
        candidates += [os.path.join(folder, i[2:] if i.startswith("./") else i) for i in images if i]
        for c in candidates:
            if os.path.isfile(c):
                try:
                    entries[fnv1a(base)] = to_565(c, prop)
                except OSError as e:
                    print(f"  {system}/{base}: unreadable image ({e})")
                break
    if not entries:
        return 0
    keys_ = sorted(entries)
    os.makedirs(output, exist_ok=True)
    ofs = 12 + 8 * len(keys_)
    with open(os.path.join(output, system + ".pack"), "wb") as f:
        f.write(b"KLBL" + struct.pack("<II", 1, len(keys_)))
        for i, k in enumerate(keys_):
            f.write(struct.pack("<II", k, ofs + i * 32768))
        for k in keys_:
            f.write(entries[k])
    return len(keys_)


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("roms_dir")
    ap.add_argument("output")
    ap.add_argument("--meshes", default=os.path.join(HERE, "..", "assets", "meshes"))
    ap.add_argument("--systems", default=os.path.join(HERE, "..", "assets", "systems.txt"))
    a = ap.parse_args()
    mapping = read_media_map(a.systems)
    props = {}
    total = 0
    for system in sorted(os.listdir(a.roms_dir)):
        if not os.path.isdir(os.path.join(a.roms_dir, system)) or mapping.get(system) == "-":
            continue
        media = mapping.get(system, "card:0.75")  # no 3D model: flat card with the cover (library.c)
        if media not in props:
            props[media] = float(media[5:]) if media.startswith("card:") else label_aspect(os.path.join(a.meshes, media + ".mesh"))
        n = pack(a.roms_dir, system, props[media], a.output)
        if n:
            print(f"{system:16} {n:5} labels ({media})")
            total += n
    print(f"total: {total} labels in {a.output}")
