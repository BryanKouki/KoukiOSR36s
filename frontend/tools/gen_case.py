"""Generates assets/meshes/case_<NNN>.mesh: KoukiOS's own 3D game case for consoles without a model, NNN = the
cover's width/height x 100 (case_075: 3:4). A PSP-style case: a rounded box (no cut corner), soft front and back
edges, the cover recessed in the front face behind a thin frame. Same .mesh format as gen_meshes.py (its write_),
shell in dark grey plastic (the game's colour still tints it, like the cartridges).

Usage: python gen_case.py [assets/meshes]   (writes every aspect in CASES)
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from gen_meshes import write_  # noqa: E402

CASES = (0.58, 0.72, 0.75, 1.0, 1.12)  # assets/systems.txt: PSP, Game Gear, the default 3:4, Ports (square icons), DS (its box art)
H_LABEL = 1.0
MARGIN = 0.045   # frame around the cover, x the case height
DEPTH = 0.09     # thickness, x the case height (a PSP case is ~8%)
RADIUS = 0.07    # corner radius, x the case height
BEVEL = 0.012    # rounded front/back edge, x the case height
RECESS = 0.012   # how deep the cover sits behind the frame
SEG = 10         # steps per corner
GREY = (0.30, 0.31, 0.34)  # dark plastic, like a PSP case


def rounded_rect(w, h, r, seg):
    """outline counter-clockwise from the right side, with its outward normals"""
    pts = []
    for cx, cy, a0 in ((w / 2 - r, h / 2 - r, 0), (-w / 2 + r, h / 2 - r, 90), (-w / 2 + r, -h / 2 + r, 180), (w / 2 - r, -h / 2 + r, 270)):
        for k in range(seg + 1):
            a = math.radians(a0 + 90 * k / seg)
            pts.append(((cx + r * math.cos(a), cy + r * math.sin(a)), (math.cos(a), math.sin(a))))
    return pts


def on_rect(d, w, h):
    """where the ray from the centre along d meets the w x h rectangle"""
    tx = (w / 2) / abs(d[0]) if abs(d[0]) > 1e-9 else 1e9
    ty = (h / 2) / abs(d[1]) if abs(d[1]) > 1e-9 else 1e9
    t = min(tx, ty)
    return (d[0] * t, d[1] * t)


def norm(v):
    n = math.sqrt(sum(c * c for c in v)) or 1
    return tuple(c / n for c in v)


def build(asp):
    hl, wl = H_LABEL, asp * H_LABEL
    hc = hl / (1 - 2 * MARGIN)
    m = MARGIN * hc
    wc, r, d, b, rc = wl + 2 * m, RADIUS * hc, DEPTH * hc, BEVEL * hc, RECESS * hc
    outer = rounded_rect(wc, hc, r, SEG)
    inner = rounded_rect(wc - 2 * b, hc - 2 * b, max(r - b, 1e-4), SEG)  # the flat faces, inside the soft edges
    zf, zb = d / 2, -d / 2
    v, tris = [], []

    def add(p, n):
        v.append((p, n, GREY))
        return len(v) - 1

    def tri(a, bb, c):  # facing its vertices' normal
        pa, pb, pc = v[a][0], v[bb][0], v[c][0]
        u = [pb[i] - pa[i] for i in range(3)]
        w = [pc[i] - pa[i] for i in range(3)]
        g = (u[1] * w[2] - u[2] * w[1], u[2] * w[0] - u[0] * w[2], u[0] * w[1] - u[1] * w[0])
        nn = [v[a][1][i] + v[bb][1][i] + v[c][1][i] for i in range(3)]
        tris.append([a, bb, c] if sum(g[i] * nn[i] for i in range(3)) >= 0 else [a, c, bb])

    def band(ring_a, ring_b):
        n = len(ring_a)
        for i in range(n):
            j = (i + 1) % n
            tri(ring_a[i], ring_a[j], ring_b[j])
            tri(ring_a[i], ring_b[j], ring_b[i])

    # side wall, and the soft edges into the front and back faces
    side_f = [add((p[0], p[1], zf - b), (nx, ny, 0)) for (p, (nx, ny)) in outer]
    side_b = [add((p[0], p[1], zb + b), (nx, ny, 0)) for (p, (nx, ny)) in outer]
    band(side_f, side_b)
    for z_edge, z_face, s in ((zf - b, zf, 1), (zb + b, zb, -1)):
        e0 = [add((p[0], p[1], z_edge), norm((nx, ny, 0.6 * s))) for (p, (nx, ny)) in outer]
        e1 = [add((p[0], p[1], z_face), norm((0.4 * nx, 0.4 * ny, s))) for (p, (nx, ny)) in inner]
        band(e0, e1)
    # back face: a fan
    c = add((0, 0, zb), (0, 0, -1))
    back = [add((p[0], p[1], zb), (0, 0, -1)) for (p, _n) in inner]
    for i in range(len(back)):
        tri(c, back[i], back[(i + 1) % len(back)])
    # front frame: from the flat face's outline in to the cover's rectangle, then the wall down to the cover
    front = [add((p[0], p[1], zf), (0, 0, 1)) for (p, _n) in inner]
    hole = [on_rect(norm(p), wl, hl) for (p, _n) in inner]
    rim = [add((q[0], q[1], zf), (0, 0, 1)) for q in hole]
    band(front, rim)
    wall_t = [add((q[0], q[1], zf), norm((-q[0], -q[1], 0))) for q in hole]
    wall_b = [add((q[0], q[1], zf - rc), norm((-q[0], -q[1], 0))) for q in hole]
    band(wall_t, wall_b)
    # the cover: a quad recessed by RECESS, UV 0..1 (v down, as the cartridges' labels)
    zl = zf - rc
    label_v = [((-wl / 2, hl / 2, zl), (0, 0)), ((wl / 2, hl / 2, zl), (1, 0)), ((wl / 2, -hl / 2, zl), (1, 1)), ((-wl / 2, -hl / 2, zl), (0, 1))]
    label_i = [[0, 2, 1], [0, 3, 2]]
    return v, tris, label_v, label_i


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "assets", "meshes")
    for asp in CASES:
        v, t, lv, li = build(asp)
        name = f"case_{round(asp * 100):03d}"
        size = write_(os.path.join(out, name + ".mesh"), v, t, lv, li)
        # self-check: the cover's proportion is what the carousel and the Manager will read from the mesh
        xs = [p[0] for p, _u in lv]
        ys = [p[1] for p, _u in lv]
        assert abs((max(xs) - min(xs)) / (max(ys) - min(ys)) - asp) < 1e-6
        print(f"{name}: {len(t)} tri, {size} B")
