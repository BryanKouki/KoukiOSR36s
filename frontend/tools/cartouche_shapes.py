"""Python port of Cartouche's procedural shapes (GPL-3.0):
models/mesh_builder.gd, models/shape_geometry.gd (what the box cartridges use),
models/box_cart_shape.gd + box_cart_geometry.gd, models/disc_shape.gd + disc_geometry.gd.

Measures in millimetres, output in world units (0.01 per mm), front at +Z.
Each part becomes (positions, normals, uvs, indices) with counter-clockwise triangles (GL).
"""
import math
import re

UNITS_PER_MM = 0.01
NONE = 0.0001
BEVEL_STEPS = 3
BACK = (0.0, 0.0, 1.0)  # Godot's Vector3.BACK: out of the front
FORWARD = (0.0, 0.0, -1.0)


# ---------- minimal 2D/3D vectors ----------

def v2sub(a, b): return (a[0] - b[0], a[1] - b[1])
def v2add(a, b): return (a[0] + b[0], a[1] + b[1])
def v2mul(a, s): return (a[0] * s, a[1] * s)
def v2orth(a): return (a[1], -a[0])  # Vector2.orthogonal()
def v2cross(a, b): return a[0] * b[1] - a[1] * b[0]


def v2norm(a):
    l = math.hypot(a[0], a[1])
    return (a[0] / l, a[1] / l) if l else (0.0, 0.0)


def v3norm(a):
    l = math.sqrt(a[0] ** 2 + a[1] ** 2 + a[2] ** 2)
    return (a[0] / l, a[1] / l, a[2] / l) if l else (0.0, 0.0, 1.0)


class Rect:
    def __init__(self, x, y, w, h):
        self.x, self.y, self.w, self.h = x, y, w, h

    @property
    def ex(self): return self.x + self.w

    @property
    def ey(self): return self.y + self.h

    def grow(self, by): return Rect(self.x - by, self.y - by, self.w + 2 * by, self.h + 2 * by)
    def cx(self): return self.x + self.w / 2


# ---------- MeshBuilder ----------

class MeshBuilder:
    def __init__(self):
        self.pos, self.nrm, self.uv, self.idx = [], [], [], []

    def add(self, point, normal, uv):
        self.pos.append(tuple(c * UNITS_PER_MM for c in point))
        self.nrm.append(v3norm(normal))
        self.uv.append(uv)
        return len(self.pos) - 1

    def triangle(self, a, b, c):
        pa, pb, pc = self.pos[a], self.pos[b], self.pos[c]
        u = [pb[i] - pa[i] for i in range(3)]
        v = [pc[i] - pa[i] for i in range(3)]
        f = (u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0])
        t = [self.nrm[a][i] + self.nrm[b][i] + self.nrm[c][i] for i in range(3)]
        # GL: front is counter-clockwise seen from where the face points (Godot is the opposite)
        self.idx += [a, b, c] if sum(f[i] * t[i] for i in range(3)) > 0 else [a, c, b]

    def quad(self, a, b, c, d):
        self.triangle(a, b, c)
        self.triangle(a, c, d)

    def arrays(self):
        return self.pos, self.nrm, self.uv, self.idx


# ---------- triangulation (replaces Geometry2D.triangulate_polygon) ----------

def triangular(poly):
    n = len(poly)
    if n < 3:
        return []
    area = sum(v2cross(poly[i], poly[(i + 1) % n]) for i in range(n))
    sign = 1.0 if area > 0 else -1.0
    left_ = list(range(n))
    tris = []

    def inside(p, a, b, c):
        d1 = v2cross(v2sub(b, a), v2sub(p, a)) * sign
        d2 = v2cross(v2sub(c, b), v2sub(p, b)) * sign
        d3 = v2cross(v2sub(a, c), v2sub(p, c)) * sign
        return d1 > 1e-12 and d2 > 1e-12 and d3 > 1e-12

    keep = 0
    while len(left_) > 3 and keep < 10 * n * n:
        keep += 1
        hit = False
        m = len(left_)
        for k in range(m):
            i0, i1, i2 = left_[k - 1], left_[k], left_[(k + 1) % m]
            a, b, c = poly[i0], poly[i1], poly[i2]
            cr = v2cross(v2sub(b, a), v2sub(c, b)) * sign
            if cr <= 1e-12:
                if abs(cr) <= 1e-12:  # collinear: dropped without a triangle
                    left_.pop(k)
                    hit = True
                    break
                continue
            if any(inside(poly[j], a, b, c) for j in left_ if j not in (i0, i1, i2)):
                continue
            tris.append((i0, i1, i2))
            left_.pop(k)
            hit = True
            break
        if not hit:  # degenerate polygon: fan
            for k in range(1, len(left_) - 1):
                tris.append((left_[0], left_[k], left_[k + 1]))
            return tris
    if len(left_) == 3:
        tris.append(tuple(left_))
    return tris


# ---------- ShapeGeometry ----------

def rounded(box, bottom, top, steps):
    sides = [box.h - bottom - top, box.w - 2 * top, box.h - bottom - top, box.w - 2 * bottom]
    pts = []
    for quarter in range(4):
        r = top if quarter < 2 else bottom
        x = box.ex - r if quarter in (0, 3) else box.x + r
        y = box.ey - r if quarter < 2 else box.y + r
        for step in range(steps + 1):
            if (step == 0 and sides[quarter] < NONE) or (step > 0 and r < NONE):
                continue
            a = math.radians(quarter * 90.0 + 90.0 * step / steps)
            pts.append((x + math.cos(a) * r, y + math.sin(a) * r))
    return pts


def square(box):
    return [(box.x, box.y), (box.ex, box.y), (box.ex, box.ey), (box.x, box.ey)]


def bounds(loop):
    xs = [p[0] for p in loop]
    ys = [p[1] for p in loop]
    return Rect(min(xs), min(ys), max(xs) - min(xs), max(ys) - min(ys))


def crossed(loop, x):
    found = []
    n = len(loop)
    for i in range(n):
        nxt = (i + 1) % n
        found.append(loop[i])
        if not math.isnan(x) and (loop[i][0] - x) * (loop[nxt][0] - x) < 0:
            t = (x - loop[i][0]) / (loop[nxt][0] - loop[i][0])
            found.append((x, loop[i][1] + (loop[nxt][1] - loop[i][1]) * t))
    return found


def rounded_box(box, corner, steps, cut=math.nan):
    return crossed(rounded(box, corner, corner, steps), cut)


def corner_steps(detail):
    return max(3, detail // 16)


def add(mesh, point, z, normal, box):
    uv = ((point[0] - box.x) / box.w, (box.ey - point[1]) / box.h)
    return mesh.add((point[0], point[1], z), normal, uv)


def flat(mesh, loop, z, normal, box):
    corners_ = [add(mesh, p, z, normal, box) for p in loop]
    for a, b, c in triangular(loop):
        mesh.triangle(corners_[a], corners_[b], corners_[c])


def join(mesh, rings):
    for k in range(len(rings) - 1):
        n = len(rings[k])
        for i in range(n):
            nxt = (i + 1) % n
            mesh.quad(rings[k][i], rings[k + 1][i], rings[k + 1][nxt], rings[k][nxt])


def profile(back, front, bevels):
    found = []
    for end in range(2):
        bevel = bevels[end]
        steps = BEVEL_STEPS if bevel > 0 else 0
        for step in range(steps + 1):
            a = math.pi / 2 * step / BEVEL_STEPS
            sweep = bevel * (1 - math.cos(a))
            drop = bevel * (1 - math.sin(a))
            if end == 0:
                found.insert(0, (sweep, back + drop, math.cos(a), -math.sin(a)))
            else:
                found.append((sweep, front - drop, math.cos(a), math.sin(a)))
    return found


def rounded_sides(mesh, outline, back, front, bevel, uv):
    edges = profile(back, front, (bevel, bevel))
    whole = outline(0.0)
    face = outline(edges[0][0])
    rings = []
    for at in edges:
        loop = outline(at[0])
        ring = []
        for i in range(len(loop)):
            out = v2norm(v2sub(whole[i], face[i]))
            ring.append(add(mesh, loop[i], at[1], (out[0] * at[2], out[1] * at[2], at[3]), uv))
        rings.append(ring)
    join(mesh, rings)
    return face


def block(mesh, box, corners, steps, back, front, bevel, uv, cut=math.nan, closed=True):
    def shrunk(by):
        return crossed(rounded(box.grow(-by), corners[0] - by, corners[1] - by, steps), cut)
    face = rounded_sides(mesh, shrunk, back, front, bevel, uv)
    flat(mesh, face, back, FORWARD, uv)
    if closed:
        flat(mesh, face, front, BACK, uv)
    return face


def wall(mesh, loop, low, high, box):
    n = len(loop)
    for i in range(n):
        nxt = (i + 1) % n
        out = v2norm(v2orth(v2sub(loop[nxt], loop[i])))
        nr = (out[0], out[1], 0.0)
        mesh.quad(add(mesh, loop[i], low, nr, box), add(mesh, loop[nxt], low, nr, box),
                  add(mesh, loop[nxt], high, nr, box), add(mesh, loop[i], high, nr, box))


def sunk(mesh, hole, bottom, top, uv, floored=True):
    wall(mesh, list(reversed(hole)), bottom, top, uv)
    if floored:
        flat(mesh, hole, bottom, BACK, uv)


def prism(mesh, loop, low, high, uv=None):
    uv = uv or bounds(loop)
    wall(mesh, loop, low, high, uv)
    flat(mesh, loop, low, FORWARD, uv)
    flat(mesh, loop, high, BACK, uv)


def cuts(loop, x):
    on = [i for i in range(len(loop)) if abs(loop[i][0] - x) < 1e-5]
    on.sort(key=lambda i: loop[i][1])
    return on[0], on[-1]


def between(loop, a, b):
    found, i = [], a
    while i != b:
        found.append(loop[i])
        i = (i + 1) % len(loop)
    found.append(loop[b])
    return found


def halves(holes, x, upwards):
    crossing = [h for h in holes if bounds(h).x < x < bounds(h).ex]
    crossing.sort(key=lambda h: bounds(h).y * upwards)
    found = []
    for h in crossing:
        e0, e1 = cuts(h, x)
        half = between(h, e0, e1) if upwards < 0 else between(h, e1, e0)
        found += list(reversed(half))
    return found


def holed(mesh, outline, holes, z, normal, uv, lines):
    last = len(lines)
    for k in range(last + 1):
        left = cuts(outline, lines[k - 1]) if k > 0 else None
        right = cuts(outline, lines[k]) if k < last else None
        if k == 0:
            piece = between(outline, right[1], right[0])
        elif k == last:
            piece = between(outline, left[0], left[1])
        else:
            piece = between(outline, left[0], right[0])
        if k < last:
            piece += halves(holes, lines[k], 1.0)
        if 0 < k < last:
            piece += between(outline, right[1], left[1])
        if k > 0:
            piece += halves(holes, lines[k - 1], -1.0)
        flat(mesh, piece, z, normal, uv)


# ---------- box cartridge ----------

GRIP_RISE = 0.5
SUNK_RIDGE = 0.1
BOX_DEFAULT = dict(width=21.0, height=31.0, depth=3.3, corner=1.5, bevel=0.4, label=(1.5, 5.0, 18.0, 24.0),
                  label_corner=1.0, recess=0.3, grip=(0.0, 0.0, 0.0))


def box_label(s):
    lx, ly, lw, lh = s["label"]
    return Rect(lx - s["width"] / 2, s["height"] / 2 - (ly + lh), lw, lh)


def box_ridges(s):
    count, gy, gz = int(s["grip"][0]), s["grip"][1], s["grip"][2]
    box = box_label(s)
    top = (s["height"] / 2 + box.ey + (count - 1) * gy + gz) / 2
    return [Rect(box.x, top - gz - k * gy, box.w, gz) for k in range(count)]


def box_cart(s, part, detail):
    steps = corner_steps(detail)
    mesh = MeshBuilder()
    front = s["depth"] / 2
    label = box_label(s)
    line = label.cx()
    recess = rounded_box(label, s["label_corner"], steps, line)
    if part == "label":
        flat(mesh, recess, front - s["recess"], BACK, label)
    elif part == "shell":
        whole = Rect(-s["width"] / 2, -s["height"] / 2, s["width"], s["height"])
        face = block(mesh, whole, (s["corner"], s["corner"]), steps, -front, front, s["bevel"], whole, line, False)
        holed(mesh, face, [recess], front, BACK, whole, [line])
        sunk(mesh, recess, front - s["recess"], front, whole, False)
        for ridge in box_ridges(s):
            prism(mesh, square(ridge), front - SUNK_RIDGE, front + GRIP_RISE, whole)
    return mesh.arrays()


# ---------- disc ----------

RING_STEPS, EDGE_STEPS = 4, 8
DISC_DEFAULT = dict(radius=60.0, thickness=1.2, hole=7.5, ring=17.0, ring_width=1.2, ring_height=0.15,
                   label_inner=18.5, label_outer=59.0, mirror_inner=18.5, mirror_outer=58.5,
                   data_inner=22.5, data_outer=57.0, data_gap=(0.0, 0.0))


def _with_ring(s, h, side):
    line = [(s["hole"], h)]
    for step in range(2 * RING_STEPS + 1):
        along = step / (2 * RING_STEPS)
        rise = (1 - math.cos(2 * math.pi * along)) / 2 * s["ring_height"]
        line.append((s["ring"] + (along - 0.5) * s["ring_width"], h + side * rise))
    return line


def disc_profiles(s, part):
    top = s["thickness"] / 2
    if part == "label":
        return [[(s["label_inner"], top), (s["label_outer"], top)]]
    if part == "mirror":
        radii = [s["mirror_outer"], s["data_outer"]]
        if tuple(s["data_gap"]) != (0.0, 0.0):
            radii += [s["data_gap"][1], s["data_gap"][0]]
        radii += [s["data_inner"], s["mirror_inner"]]
        return [[(radii[i], -top), (radii[i + 1], -top)] for i in range(len(radii) - 1)]
    if part == "shell":
        edge = s["radius"] - top
        rim = [(s["label_outer"], top)]
        for step in range(EDGE_STEPS + 1):
            a = math.pi / 2 - math.pi * step / EDGE_STEPS
            rim.append((edge + math.cos(a) * top, math.sin(a) * top))
        rim.append((s["mirror_outer"], -top))
        hub_top = _with_ring(s, top, 1.0) + [(s["label_inner"], top)]
        hub_bottom = list(reversed(_with_ring(s, -top, -1.0) + [(s["mirror_inner"], -top)]))
        hole = [(s["hole"], -top), (s["hole"], top)]
        return [rim, hub_top, hub_bottom, hole]
    return []


def disc(s, part, segments):
    mesh = MeshBuilder()
    for depth_ in disc_profiles(s, part):
        n = len(depth_)
        bends = []
        for i in range(n):
            along = v2sub(depth_[min(i + 1, n - 1)], depth_[max(i - 1, 0)])
            o = v2norm(v2orth(along))
            bends.append((-o[0], -o[1]))
        rings = []
        for step in range(segments + 1):
            a = 2 * math.pi * step / segments
            tx, ty = math.cos(a), math.sin(a)
            ring = []
            for i in range(n):
                p = (tx * depth_[i][0], ty * depth_[i][0], depth_[i][1])
                uv = (0.5 + p[0] / (2 * s["radius"]), 0.5 - p[1] / (2 * s["radius"]))
                ring.append(mesh.add(p, (tx * bends[i][0], ty * bends[i][0], bends[i][1]), uv))
            rings.append(ring)
        for step in range(segments):
            for i in range(n - 1):
                mesh.quad(rings[step][i], rings[step][i + 1], rings[step + 1][i + 1], rings[step + 1][i])
    return mesh.arrays()


# ---------- reading the shape .tres ----------

def read_shape(path_):
    txt = open(path_, encoding="utf-8").read()
    klass = re.search(r'script_class="(\w+)"', txt)[1]
    s = dict(BOX_DEFAULT if klass == "BoxCartShape" else DISC_DEFAULT)
    for k, v in re.findall(r"^(\w+) = (.+)$", txt, re.M):
        if k in ("script",):
            continue
        m = re.match(r"(?:Rect2|Vector2|Vector3)\(([^)]*)\)", v)
        s[k] = tuple(float(x) for x in m[1].split(",")) if m else float(v)
    return klass, s


def build(shape_path, part, detail):
    klass, s = read_shape(shape_path)
    if klass == "BoxCartShape":
        return box_cart(s, part, detail)
    return disc(s, part, max(3, detail))
