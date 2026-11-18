"""Minimal reader of Godot 4's binary resource format (RSRC) for ArrayMesh.

Only what Cartouche's meshes use. Usage: python godot_res.py file.res  (prints a summary)
"""
import struct
import sys

V_NIL, V_BOOL, V_INT, V_FLOAT, V_STRING = 1, 2, 3, 4, 5
V_VECTOR2, V_RECT2, V_VECTOR3, V_PLANE, V_QUAT, V_AABB, V_BASIS, V_XFORM3D, V_XFORM2D = 10, 11, 12, 13, 14, 15, 16, 17, 18
V_COLOR, V_NODE_PATH, V_RID, V_OBJECT, V_DICT, V_ARRAY = 20, 22, 23, 24, 26, 30
V_PBYTE, V_PINT32, V_PFLOAT32, V_PSTRING, V_PVEC3, V_PCOLOR, V_PVEC2 = 31, 32, 33, 34, 35, 36, 37
V_INT64, V_DOUBLE, V_STRING_NAME, V_VECTOR2I, V_RECT2I, V_VECTOR3I = 40, 41, 44, 45, 46, 47
V_PINT64, V_PFLOAT64, V_VECTOR4, V_VECTOR4I, V_PROJECTION, V_PVEC4 = 48, 49, 50, 51, 52, 53


class Reader:
    def __init__(self, data):
        self.d, self.p = data, 0

    def u32(self):
        v = struct.unpack_from("<I", self.d, self.p)[0]
        self.p += 4
        return v

    def i32(self):
        v = struct.unpack_from("<i", self.d, self.p)[0]
        self.p += 4
        return v

    def u64(self):
        v = struct.unpack_from("<Q", self.d, self.p)[0]
        self.p += 8
        return v

    def f32(self, n=1):
        v = struct.unpack_from(f"<{n}f", self.d, self.p)
        self.p += 4 * n
        return v if n > 1 else v[0]

    def bytes_(self, n):
        v = self.d[self.p:self.p + n]
        self.p += n
        return v

    def string(self):
        n = self.u32()
        return self.bytes_(n).rstrip(b"\0").decode("utf-8")

    def pad4(self, n):
        self.p += (4 - n % 4) % 4


def variant(r, strings):
    t = r.u32()
    if t == V_NIL: return None
    if t == V_BOOL: return bool(r.u32())
    if t == V_INT: return r.i32()
    if t == V_INT64: return struct.unpack("<q", r.bytes_(8))[0]
    if t == V_FLOAT: return r.f32()
    if t == V_DOUBLE: return struct.unpack("<d", r.bytes_(8))[0]
    if t in (V_STRING, V_STRING_NAME): return r.string()
    if t == V_VECTOR2: return r.f32(2)
    if t in (V_VECTOR2I,): return struct.unpack("<2i", r.bytes_(8))
    if t in (V_RECT2, V_PLANE, V_QUAT, V_COLOR, V_VECTOR4): return r.f32(4)
    if t in (V_RECT2I, V_VECTOR4I): return struct.unpack("<4i", r.bytes_(16))
    if t == V_VECTOR3: return r.f32(3)
    if t == V_VECTOR3I: return struct.unpack("<3i", r.bytes_(12))
    if t == V_AABB: return r.f32(6)
    if t == V_XFORM2D: return r.f32(6)
    if t == V_BASIS: return r.f32(9)
    if t == V_XFORM3D: return r.f32(12)
    if t == V_PROJECTION: return r.f32(16)
    if t == V_OBJECT:
        k = r.u32()
        if k == 0: return None
        if k == 1: return ("ext", r.string(), r.string())
        if k == 2: return ("int", r.u32())
        if k == 3: return ("extidx", r.u32())
        raise ValueError(f"objeto {k}")
    if t == V_DICT:
        n = r.u32() & 0x7FFFFFFF
        return {variant(r, strings): variant(r, strings) for _ in range(n)}
    if t == V_ARRAY:
        n = r.u32() & 0x7FFFFFFF
        return [variant(r, strings) for _ in range(n)]
    if t == V_PBYTE:
        n = r.u32()
        b = r.bytes_(n)
        r.pad4(n)
        return b
    if t == V_PINT32:
        n = r.u32()
        return struct.unpack(f"<{n}i", r.bytes_(4 * n))
    if t == V_PFLOAT32:
        n = r.u32()
        return struct.unpack(f"<{n}f", r.bytes_(4 * n))
    if t == V_PVEC2:
        n = r.u32()
        return struct.unpack(f"<{2 * n}f", r.bytes_(8 * n))
    if t == V_PVEC3:
        n = r.u32()
        return struct.unpack(f"<{3 * n}f", r.bytes_(12 * n))
    if t in (V_PCOLOR, V_PVEC4):
        n = r.u32()
        return struct.unpack(f"<{4 * n}f", r.bytes_(16 * n))
    if t == V_PSTRING:
        return [r.string() for _ in range(r.u32())]
    raise ValueError(f"variant {t} at {r.p - 4}")


def read(path_):
    d = open(path_, "rb").read()
    if d[:4] != b"RSRC":
        raise ValueError("not an uncompressed RSRC")
    r = Reader(d)
    r.p = 4
    big, real64 = r.u32(), r.u32()
    assert not big and not real64
    ver = (r.u32(), r.u32(), r.u32())
    kind = r.string()
    r.u64()  # importmd_ofs
    flags = r.u32()
    if flags & 2:
        r.u64()  # uid
    if flags & 8:
        r.string()  # script_class
    r.p += 11 * 4  # reservados
    strings = [r.string() for _ in range(r.u32())]
    ext = []
    for _ in range(r.u32()):
        ext.append((r.string(), r.string()))
        if flags & 2:
            r.u64()
    inner_ = [(r.string(), r.u64()) for _ in range(r.u32())]
    resources = []
    for _path, ofs in inner_:
        r.p = ofs
        t = r.string()
        props = {}
        for _ in range(r.u32()):
            name_ = strings[r.u32()]
            props[name_] = variant(r, strings)
        resources.append((t, props))
    return {"version": ver, "kind": kind, "ext": ext, "resources": resources}


if __name__ == "__main__":
    info = read(sys.argv[1])
    print(info["version"], info["kind"], info["ext"])
    for t, props in info["resources"]:
        print("--", t)
        for k, v in props.items():
            if k == "_surfaces":
                for s in v:
                    print("   surface:", {kk: (len(vv) if isinstance(vv, (bytes, tuple, list)) and kk.endswith("data") else vv)
                                              for kk, vv in s.items()})
            else:
                print("  ", k, v if not isinstance(v, bytes) else f"<{len(v)} bytes>")
