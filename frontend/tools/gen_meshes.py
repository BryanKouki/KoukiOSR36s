"""Generates assets/meshes/<media>.mesh from Cartouche's media (GPL-3.0).

PC only. Usage: python gen_meshes.py <cartouche>/app/carousel/media <out> [media ...]

.mesh format (little-endian), everything quantized to fit in <= 16 KB:
  header 56 B: 'KMSH' u32 version=1 | u16 nv_shell, ni_shell, nv_label, ni_label | f32 center[3], half[3] | f32 lrect[4]
    center/half: position = center + half * (int16/32767); lrect: UV (u0,v0,u1,v1) the label covers (always 0..1 here)
  shell: nv × 12 B {i16 pos[3], i8 normal[3], u8 color[3]} + ni × u16
  label: nv × 12 B {i16 pos[3], u16 0, u16 uv[2] (0..65535)} + ni × u16
The shell is simplified by vertex clustering (cell + piece + normal direction) until it fits the budget.
"""
import math
import os
import re
import struct
import sys

sys.path.insert(0, os.path.dirname(__file__))
import cartouche_shapes  # noqa: E402
import godot_res  # noqa: E402
import qem  # noqa: E402

DETAIL_MAX = 48  # disc segments / corner steps: Cartouche uses up to 128, at 214x160 it does not show

TRI_BUDGET = 450  # only for generate_old (comparison)
LIMIT_BYTES = 48 * 1024  # = buffer of load_media() in main.c

# --- reading the scene (.tscn) ---


def read_scene(tscn_path, app_root):
    txt = open(tscn_path, encoding="utf-8").read()
    ext = {m[2]: m[1] for m in re.findall(r'\[ext_resource type="(\w+)"[^\]]*path="res://([^"]+)" id="([^"]+)"\]', txt)}
    ext = {k: os.path.join(app_root, v) for k, v in ext.items()}
    mats, prims = {}, {}
    for bloco in re.split(r"\n(?=\[)", txt):
        p = re.match(r'\[sub_resource type="PrimitiveMesh" id="([^"]+)"\]', bloco)
        if p:  # ShapedMesh: procedural shape (box cartridge or disc)
            shape = re.search(r'shape = ExtResource\("([^"]+)"\)', bloco)[1]
            part_ = re.search(r'part = &"(\w+)"', bloco)[1]
            det = re.search(r"detail = (\d+)", bloco)
            prims[p[1]] = ("forma", ext[shape], part_, int(det[1]) if det else 128)
            continue
        m = re.match(r'\[sub_resource type="ShaderMaterial" id="([^"]+)"\]', bloco)
        if not m:
            continue
        # solid: albedo; disc mirror: mirror_color; disc plastic: tint
        a = re.search(r"(?:albedo|mirror_color|tint) = Color\(([^)]+)\)", bloco)
        mats[m[1]] = {
            "albedo": tuple(float(x) for x in a[1].split(","))[:3] if a else None,
            "decal": "label_texture" in bloco,
        }
    scale = 1.0
    r = re.search(r'\[node name="\w+" type="Node3D"\]\s*\ntransform = Transform3D\(([^)]+)\)', txt)
    if r:
        scale = float(r[1].split(",")[0])
    nodes = []
    for bloco in re.split(r"\n(?=\[node)", txt):
        m = re.match(r'\[node name="(\w+)" type="MeshInstance3D"', bloco)
        if not m:
            continue
        mesh_ = re.search(r'mesh = ExtResource\("([^"]+)"\)', bloco)
        sub = re.search(r'mesh = SubResource\("([^"]+)"\)', bloco)
        mat = re.search(r'surface_material_override/0 = SubResource\("([^"]+)"\)', bloco)
        font_ = ext[mesh_[1]] if mesh_ else prims.get(sub[1]) if sub else None
        nodes.append((m[1], font_, mats.get(mat[1]) if mat else None))
    return scale, nodes


# --- decoding Godot 4.2+ surfaces ---

F_VERTEX, F_NORMAL, F_TANGENT, F_COLOR, F_UV, F_UV2, F_INDEX = 1, 2, 4, 8, 16, 32, 1 << 12
F_COMPRESS = 1 << 29


def octa(x, y):
    fx, fy = x / 65535 * 2 - 1, y / 65535 * 2 - 1
    nz = 1 - abs(fx) - abs(fy)
    t = min(max(-nz, 0.0), 1.0)
    fx += -t if fx >= 0 else t
    fy += -t if fy >= 0 else t
    l = math.sqrt(fx * fx + fy * fy + nz * nz) or 1
    return (fx / l, fy / l, nz / l)


def surfaces(path_):
    info = godot_res.read(path_)
    output = []
    for _t, props in info["resources"]:
        for s in props.get("_surfaces", []):
            fmt, nv = s["format"], s["vertex_count"]
            assert s["primitive"] == 3, "triangles only"
            assert not fmt & F_COMPRESS, "compressed attributes not supported"
            vd, ad = s["vertex_data"], s.get("attribute_data", b"")
            # Godot 4.2+: block of positions (12 B each) then a normal+tangent block (4+4 B each)
            nt = (4 if fmt & F_NORMAL else 0) + (4 if fmt & F_TANGENT else 0)
            assert len(vd) == nv * (12 + nt), f"unexpected layout in {path_}"
            as_ = len(ad) // nv if ad else 0
            pos, nrm, uv = [], [], []
            for i in range(nv):
                pos.append(struct.unpack_from("<3f", vd, i * 12))
                if fmt & F_NORMAL:
                    x, y = struct.unpack_from("<2H", vd, nv * 12 + i * nt)
                    nrm.append(octa(x, y))
                else:
                    nrm.append((0.0, 0.0, 1.0))
                a = i * as_ + (4 if fmt & F_COLOR else 0)
                uv.append(struct.unpack_from("<2f", ad, a) if fmt & F_UV else (0.0, 0.0))
            if fmt & F_INDEX:
                ni = s["index_count"]
                width_ = "H" if nv <= 65535 else "I"
                idx = list(struct.unpack_from(f"<{ni}{width_}", s["index_data"]))
            else:
                idx = list(range(nv))
            # Godot: front is clockwise; GL: counter-clockwise
            for k in range(0, len(idx), 3):
                idx[k + 1], idx[k + 2] = idx[k + 2], idx[k + 1]
            output.append((pos, nrm, uv, idx))
    return output


# --- simplification by clustering ---


def cluster(tris, cell):
    """tris: list of (p0,p1,p2, n0,n1,n2, color, piece). Merges vertices in the same cell/piece/direction."""
    key_idx, sum_, vert, ind = {}, [], [], []
    for t in tris:
        ids = []
        for k in range(3):
            p, n = t[k], t[3 + k]
            ch = (int(math.floor(p[0] / cell)), int(math.floor(p[1] / cell)), int(math.floor(p[2] / cell)),
                  t[7], round(n[0] * 1.5), round(n[1] * 1.5), round(n[2] * 1.5))
            j = key_idx.get(ch)
            if j is None:
                j = key_idx[ch] = len(sum_)
                sum_.append([0, 0, 0, 0, 0, 0, 0, t[6]])
            s = sum_[j]
            for c in range(3):
                s[c] += p[c]
                s[3 + c] += n[c]
            s[6] += 1
            ids.append(j)
        if len(set(ids)) == 3:
            ind.append(ids)
    for s in sum_:
        c = s[6]
        n = (s[3], s[4], s[5])
        l = math.sqrt(sum(x * x for x in n)) or 1
        vert.append(((s[0] / c, s[1] / c, s[2] / c), (n[0] / l, n[1] / l, n[2] / l), s[7]))
    used_ = sorted({i for t in ind for i in t})
    remap = {o: k for k, o in enumerate(used_)}
    return [vert[o] for o in used_], [[remap[i] for i in t] for t in ind]


def simplify(tris, target):
    if len(tris) <= target:
        return cluster(tris, 1e-6)
    ext = max(max(abs(t[k][c]) for t in tris for k in range(3)) for c in range(3))
    lo, hi = 1e-5, ext / 4
    best = cluster(tris, hi)
    while len(best[1]) > target and hi < ext * 4:  # separate pieces/normals hold vertices: widen the cell
        hi *= 2
        best = cluster(tris, hi)
    for _ in range(24):
        middle = math.sqrt(lo * hi)
        v, i = cluster(tris, middle)
        if len(i) > target:
            lo = middle
        else:
            hi, best = middle, (v, i)
    return best


# --- writing ---


def write_(path_, shell_v, shell_i, label_v, label_i):
    all_ = [v[0] for v in shell_v] + [v[0] for v in label_v]
    mn = [min(p[c] for p in all_) for c in range(3)]
    mx = [max(p[c] for p in all_) for c in range(3)]
    center = [(a + b) / 2 for a, b in zip(mn, mx)]
    half_ = [max((b - a) / 2, 1e-6) for a, b in zip(mn, mx)]

    def q(p):
        return [max(-32767, min(32767, round((p[c] - center[c]) / half_[c] * 32767))) for c in range(3)]

    out = bytearray(b"KMSH")
    out += struct.pack("<I4H", 1, len(shell_v), len(shell_i) * 3, len(label_v), len(label_i) * 3)
    out += struct.pack("<6f", *center, *half_)
    out += struct.pack("<4f", 0, 0, 1, 1)
    for p, n, color in shell_v:
        out += struct.pack("<3h3b3B", *q(p), *[max(-127, min(127, round(x * 127))) for x in n],
                           *[max(0, min(255, round(c * 255))) for c in color])
    for t in shell_i:
        out += struct.pack("<3H", *t)
    for p, uv in label_v:
        out += struct.pack("<3hH2H", *q(p), 0, *[max(0, min(65535, round(x * 65535))) for x in uv])
    for t in label_i:
        out += struct.pack("<3H", *t)
    with open(path_, "wb") as f:
        f.write(out)
    return len(out)


# --- size on screen: the tolerated error comes from how many FBO pixels (214x160) the media covers ---
WORLD_PIXEL = 2 * 3.7 * math.tan(math.radians(16)) / 160  # carousel camera: fov 32 at a distance of 3.7
POSE_SCALE = {"ps1_cd": 0.68, "dreamcast_gd": 0.68}  # media_poses.json (main.c); the rest is 0.85
# maximum error in FBO pixels on the centre item. A single level: LOD for the neighbours would save ~2% of the
# Mali-400's vertices (its bottleneck is fill-rate) and add ~100 KB; KOUKI_TOL changes it to compare
TOL_PIXEL = (float(os.environ.get("KOUKI_TOL", "0.25")),)


def screen_scale(name_, w, h):
    """same as load_media() in main.c: pose x fit in the 1.2 x 0.95 box x GLOBAL_SCALE"""
    return POSE_SCALE.get(name_, 0.85) * min(1.0, 1.2 / w, 0.95 / h) * 1.55


def generate(media_dir, name_, output):
    app_root = os.path.dirname(os.path.dirname(os.path.abspath(media_dir)))
    tscn = os.path.join(media_dir, name_, name_ + ".tscn")
    scale, nodes = read_scene(tscn, app_root)
    pieces, label_v, label_i = [], [], []
    for no, mesh_, mat in nodes:
        if mat and mat["decal"]:
            continue  # logos/brands: decals with brand SVGs, few pixels in pixel-3D
        if isinstance(mesh_, tuple):
            _f, shape, part_, det = mesh_
            sources = [cartouche_shapes.build(shape, part_, min(det, DETAIL_MAX))]
        elif mesh_ and mesh_.endswith(".res"):
            sources = surfaces(mesh_)
        else:
            continue
        for pos, _nrm, uv, idx in sources:
            pos = [tuple(c * scale for c in p) for p in pos]
            if no == "Label":
                base = len(label_v)
                label_v += [(p, u) for p, u in zip(pos, uv)]
                label_i += [[base + idx[k], base + idx[k + 1], base + idx[k + 2]] for k in range(0, len(idx), 3)]
                continue
            pieces.append((pos, [tuple(idx[k:k + 3]) for k in range(0, len(idx), 3)], (mat or {}).get("albedo") or (0.5, 0.5, 0.5)))
    all_ = [p for ps, _t, _c in pieces for p in ps] + [v[0] for v in label_v]
    w = max(p[0] for p in all_) - min(p[0] for p in all_)
    h = max(p[1] for p in all_) - min(p[1] for p in all_)
    s = screen_scale(name_, w, h)
    original = sum(len(t) for _p, t, _c in pieces)
    line_ = f"{name_:14} {original:5} tri"
    for lod, tp in enumerate(TOL_PIXEL):
        tol = tp * WORLD_PIXEL / s
        cv, ci = [], []
        for pos, tris, color in pieces:  # piece by piece: each one has its own colour and the edge between them stays in place
            p, t = qem.weld(pos, tris, eps=tol * 1e-3)
            p, t = qem.decimate(p, t, tol)
            v, t = qem.normals(p, t)
            base = len(cv)
            cv += [(pp, n, color) for pp, n in v]
            ci += [[base + a for a in tri] for tri in t]
        fname = os.path.join(output, name_ + (".mesh" if lod == 0 else f"_lod{lod}.mesh"))
        size = write_(fname, cv, ci, label_v, label_i)
        line_ += f" | LOD{lod} {len(ci):4} tri {size:6} B"
        assert size <= LIMIT_BYTES, f"{fname}: {size} B > {LIMIT_BYTES}"
    print(line_)


def generate_old(media_dir, name_, output):  # shortcut: clustering by cells, kept only for comparison
    app_root = os.path.dirname(os.path.dirname(os.path.abspath(media_dir)))
    tscn = os.path.join(media_dir, name_, name_ + ".tscn")
    scale, nodes = read_scene(tscn, app_root)
    tris, label_v, label_i = [], [], []
    for piece_, (no, mesh_, mat) in enumerate(nodes):
        if mat and mat["decal"]:
            continue  # logos/brands: decals with brand SVGs, invisible in pixel-3D
        if isinstance(mesh_, tuple):  # forma procedural portada (cartouche_shapes.py)
            _f, shape, part_, det = mesh_
            sources = [cartouche_shapes.build(shape, part_, min(det, DETAIL_MAX))]
        elif mesh_ and mesh_.endswith(".res"):
            sources = surfaces(mesh_)
        else:
            continue
        for pos, nrm, uv, idx in sources:
            pos = [tuple(c * scale for c in p) for p in pos]
            if no == "Label":
                base = len(label_v)
                label_v += [(p, u) for p, u in zip(pos, uv)]
                label_i += [[base + idx[k], base + idx[k + 1], base + idx[k + 2]] for k in range(0, len(idx), 3)]
                continue
            color = (mat or {}).get("albedo") or (0.5, 0.5, 0.5)
            for k in range(0, len(idx), 3):
                a, b, c = idx[k], idx[k + 1], idx[k + 2]
                tris.append((pos[a], pos[b], pos[c], nrm[a], nrm[b], nrm[c], color, piece_))
    target = TRI_BUDGET
    while True:
        cv, ci = simplify(tris, target)
        size = write_(os.path.join(output, name_ + ".mesh"), cv, ci, label_v, label_i)
        if size <= LIMIT_BYTES or target < 200:
            break
        target = int(target * 0.85)
    print(f"{name_:14} {len(tris):5} -> {len(ci):4} tri casca, {len(label_i):3} tri label, {size:6} B")
    assert size <= LIMIT_BYTES, f"{name_}: {size} B > 16 KB"


BAKED = ["gb_cart", "gba_cart", "nes_cart", "famicom_cart", "snes_us_cart", "snes_pal_cart", "n64_cart"]
PROCEDURAL = ["genesis_cart", "master_cart", "ps1_cd", "dreamcast_gd"]
# media Cartouche does not have, in its same parametric shapes, with our own measures (tools/media/<name>/)
OWN_MEDIA = ["nds_card"]
OWN_DIR = os.path.join(os.path.dirname(os.path.abspath(__file__)), "media")

if __name__ == "__main__":
    folder, output = sys.argv[1], sys.argv[2]
    os.makedirs(output, exist_ok=True)
    for name_ in sys.argv[3:] or BAKED + PROCEDURAL + OWN_MEDIA:
        generate(OWN_DIR if name_ in OWN_MEDIA else folder, name_, output)
