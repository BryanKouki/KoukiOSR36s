"""Quadric error decimation (Garland-Heckbert 1997), in pure Python, for Cartouche's meshes.

PC only. Unlike vertex clustering, it keeps silhouette, corners and creases: each edge collapse
costs the squared distance to the original planes, and we stop when the next collapse would exceed `tol` (mesh units).
Open borders (where a piece meets another) get perpendicular planes so they do not shrink.
"""
import heapq
import math


def _sub(a, b): return (a[0] - b[0], a[1] - b[1], a[2] - b[2])
def _cross(a, b): return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])
def _dot(a, b): return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]


def _norm(a):
    l = math.sqrt(_dot(a, a))
    return (a[0] / l, a[1] / l, a[2] / l) if l > 1e-20 else (0.0, 0.0, 0.0)


def _flat(n, p, weight):
    """quadric (10 coefficients of the symmetric 4x4 matrix) of the plane n·x + d = 0, with weight"""
    a, b, c = n
    d = -_dot(n, p)
    return [weight * x for x in (a * a, a * b, a * c, a * d, b * b, b * c, b * d, c * c, c * d, d * d)]


def _error(q, p):
    x, y, z = p
    return (q[0] * x * x + 2 * q[1] * x * y + 2 * q[2] * x * z + 2 * q[3] * x + q[4] * y * y + 2 * q[5] * y * z
            + 2 * q[6] * y + q[7] * z * z + 2 * q[8] * z + q[9])


def weld(pos, tris, eps=1e-6):
    """merges vertices at the same position (the meshes come with corners duplicated per normal)"""
    mapping, new_ones, idx = {}, [], []
    for p in pos:
        ch = (round(p[0] / eps), round(p[1] / eps), round(p[2] / eps))
        if ch not in mapping:
            mapping[ch] = len(new_ones)
            new_ones.append(p)
        idx.append(mapping[ch])
    out = []
    for a, b, c in tris:
        t = (idx[a], idx[b], idx[c])
        if len(set(t)) == 3:
            out.append(t)
    return new_ones, out


def decimate(pos, tris, tol, min_tris=4):
    """pos: [(x,y,z)], tris: [(a,b,c)] already welded. Returns (pos, tris) with error <= tol."""
    pos = [tuple(p) for p in pos]
    tris = [list(t) for t in tris]
    alive = [True] * len(tris)
    q = [[0.0] * 10 for _ in pos]
    neigh = [set() for _ in pos]  # triangles of each vertex
    for i, (a, b, c) in enumerate(tris):
        n = _cross(_sub(pos[b], pos[a]), _sub(pos[c], pos[a]))
        area = math.sqrt(_dot(n, n)) / 2
        if area < 1e-20:
            continue
        pl = _flat(_norm(n), pos[a], 1.0)  # no area weight: the error becomes a squared-distance ceiling, not an average
        for v in (a, b, c):
            q[v] = [x + y for x, y in zip(q[v], pl)]
            neigh[v].add(i)
    # borders: an edge with a single triangle gets a perpendicular plane with a high weight
    cont = {}
    for i, t in enumerate(tris):
        for k in range(3):
            e = tuple(sorted((t[k], t[(k + 1) % 3])))
            cont.setdefault(e, []).append(i)
    for (a, b), fs in cont.items():
        if len(fs) != 1:
            continue
        t = tris[fs[0]]
        n = _norm(_cross(_sub(pos[t[1]], pos[t[0]]), _sub(pos[t[2]], pos[t[0]])))
        e = _sub(pos[b], pos[a])
        comp = math.sqrt(_dot(e, e))
        pn = _norm(_cross(e, n))
        if comp < 1e-12:
            continue
        pl = _flat(pn, pos[a], 10.0)
        for v in (a, b):
            q[v] = [x + y for x, y in zip(q[v], pl)]

    version = [0] * len(pos)
    heap = []

    def cost(a, b):
        qq = [x + y for x, y in zip(q[a], q[b])]
        best = None
        for p in (pos[a], pos[b], tuple((pos[a][c] + pos[b][c]) / 2 for c in range(3))):
            e = _error(qq, p)
            if best is None or e < best[0]:
                best = (e, p)
        return best

    def stack(a, b):
        e, p = cost(a, b)
        heapq.heappush(heap, (e, a, b, version[a], version[b], p))

    edges_ = set()
    for t in tris:
        for k in range(3):
            edges_.add(tuple(sorted((t[k], t[(k + 1) % 3]))))
    for a, b in edges_:
        stack(a, b)

    n_alive = len(tris)
    limit = tol * tol
    while heap and n_alive > min_tris:
        e, a, b, va, vb, p = heapq.heappop(heap)
        if va != version[a] or vb != version[b]:
            continue
        if e > limit:
            break
        # never lets a triangle flip over or degenerate
        ok = True
        for f in neigh[a] | neigh[b]:
            if not alive[f]:
                continue
            t = tris[f]
            if a in t and b in t:
                continue
            before_ = _cross(_sub(pos[t[1]], pos[t[0]]), _sub(pos[t[2]], pos[t[0]]))
            nt = [p if v in (a, b) else pos[v] for v in t]
            after = _cross(_sub(nt[1], nt[0]), _sub(nt[2], nt[0]))
            if _dot(_norm(before_), _norm(after)) < 0.3:
                ok = False
                break
        if not ok:
            continue
        pos[a] = p
        q[a] = [x + y for x, y in zip(q[a], q[b])]
        for f in list(neigh[b]):
            if not alive[f]:
                continue
            t = tris[f]
            if a in t:
                alive[f] = False
                n_alive -= 1
                for v in t:
                    neigh[v].discard(f)
                continue
            t[t.index(b)] = a
            neigh[a].add(f)
        neigh[b] = set()
        version[a] += 1
        version[b] += 1
        neighbours = {v for f in neigh[a] for v in tris[f] if v != a}
        for v in neighbours:
            stack(a, v)
    used_ = sorted({v for i, t in enumerate(tris) if alive[i] for v in t})
    remap = {o: k for k, o in enumerate(used_)}
    return [pos[o] for o in used_], [tuple(remap[v] for v in t) for i, t in enumerate(tris) if alive[i]]


def normals(pos, tris, crease_deg=40.0):
    """per-corner normals: mean of the neighbour triangles within the crease angle; splits vertices at the crease.
    Returns (vertices [(p, n)], tris)."""
    fn = []
    for a, b, c in tris:
        n = _cross(_sub(pos[b], pos[a]), _sub(pos[c], pos[a]))
        fn.append(n)  # not normalized: area-weighted mean
    unit = [_norm(n) for n in fn]
    neigh = [[] for _ in pos]
    for i, t in enumerate(tris):
        for v in t:
            neigh[v].append(i)
    lim = math.cos(math.radians(crease_deg))
    vert, mapping, out = [], {}, []
    for i, t in enumerate(tris):
        new = []
        for v in t:
            s = [0.0, 0.0, 0.0]
            for f in neigh[v]:
                if _dot(unit[f], unit[i]) >= lim:
                    s = [s[c] + fn[f][c] for c in range(3)]
            n = _norm(s) if any(s) else unit[i]
            ch = (v, round(n[0] * 64), round(n[1] * 64), round(n[2] * 64))
            if ch not in mapping:
                mapping[ch] = len(vert)
                vert.append((pos[v], n))
            new.append(mapping[ch])
        out.append(new)
    return vert, out


if __name__ == "__main__":  # self-test: a subdivided cube goes back to 12 triangles without changing shape
    N = 6
    pos, tris = [], []

    def face(o, u, v):
        base = len(pos)
        for j in range(N + 1):
            for i in range(N + 1):
                pos.append(tuple(o[c] + u[c] * i / N + v[c] * j / N for c in range(3)))
        for j in range(N):
            for i in range(N):
                a = base + j * (N + 1) + i
                tris.extend([(a, a + 1, a + N + 2), (a, a + N + 2, a + N + 1)])
    face((0, 0, 0), (0, 1, 0), (1, 0, 0)); face((0, 0, 1), (1, 0, 0), (0, 1, 0))
    face((0, 0, 0), (1, 0, 0), (0, 0, 1)); face((0, 1, 0), (0, 0, 1), (1, 0, 0))
    face((0, 0, 0), (0, 0, 1), (0, 1, 0)); face((1, 0, 0), (0, 1, 0), (0, 0, 1))
    p, t = weld(pos, tris)
    p2, t2 = decimate(p, t, 1e-4)
    assert len(t2) == 12, len(t2)
    assert all(min(abs(x), abs(x - 1)) < 1e-9 for v in p2 for x in v), "corners out of place"
    v, t3 = normals(p2, t2)
    assert len(v) == 24, len(v)  # 8 corners x 3 faces
    print(f"qem ok: {len(t)} -> {len(t2)} triangles, {len(v)} vertices")
