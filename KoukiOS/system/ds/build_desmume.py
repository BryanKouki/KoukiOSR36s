"""Builds the libretro desmume2015 core (GPL-2.0) for the R36S: armhf, glibc 2.36, Cortex-A7, with the ARM JIT (arm_arm).

Why desmume2015: it is the only open source DS core with a recompiler for 32-bit ARM (melonDS only has a JIT for ARM64,
and DraStic is closed). No make on Windows: reads the source list from Makefile.common and calls zig in parallel.

Usage: python KoukiOS/system/ds/build_desmume.py <libretro/desmume2015 clone folder> [out.so]
"""
import os
import re
import subprocess
import sys
from concurrent.futures import ThreadPoolExecutor

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(HERE)))
ZIG = os.environ.get("ZIG") or os.path.join(ROOT, "ferramentas", "zig-x86_64-windows-0.17.1", "zig.exe")
TARGET = ["-target", "arm-linux-gnueabihf.2.36", "-mcpu=cortex_a7", "-marm"]
DEFS = ["-O2", "-DNDEBUG", "-fPIC", "-DUSE_POSIX_MEMALIGN", "-D__RETRO_ARM__", "-DARM", "-DHAVE_JIT", "-w"]


def sources(mk):
    """Sources of Makefile.common with DESMUME_JIT_ARM=1 (without the DEBUG and x86 JIT blocks)."""
    txt = open(mk, encoding="utf-8").read().replace("\\\n", " ")
    cxx, c = [], []
    skip = False
    for line_ in txt.splitlines():
        l = line_.strip()
        if l.startswith("ifeq"):
            skip = "DEBUG" in l or "(DESMUME_JIT)," in l
            continue
        if l.startswith("endif"):
            skip = False
            continue
        if skip:
            continue
        m = re.match(r"(SOURCES_CXX|SOURCES_C)\s*:?\+?=\s*(.*)", l)
        if m:
            (cxx if m.group(1) == "SOURCES_CXX" else c).extend(x.replace("$(CORE_DIR)", "src") for x in m.group(2).split())
    return cxx, c


def main():
    base = os.path.join(os.path.abspath(sys.argv[1]), "desmume")
    output = os.path.abspath(sys.argv[2] if len(sys.argv) > 2 else os.path.join(HERE, "build", "desmume2015_libretro.so"))
    obj = os.path.join(os.path.dirname(output), "obj")
    os.makedirs(obj, exist_ok=True)
    cxx, c = sources(os.path.join(base, "Makefile.common"))
    inc = ["-Isrc/libretro-common/include", "-Isrc", "-Isrc/libretro"]

    def compile_(f):
        o = os.path.join(obj, f.replace("/", "_") + ".o")
        if os.path.exists(o) and os.path.getmtime(o) > os.path.getmtime(os.path.join(base, f)):
            return o, None
        is_c = f.endswith(".c")
        cmd = [ZIG, "cc" if is_c else "c++"] + TARGET + DEFS + inc + (["-std=gnu99"] if is_c else ["-std=gnu++11", "-fpermissive", "-Wno-c++11-narrowing"])
        r = subprocess.run(cmd + ["-c", f, "-o", o], cwd=base, capture_output=True, text=True)
        return o, (r.stderr if r.returncode else None)

    with ThreadPoolExecutor(os.cpu_count() or 4) as ex:
        res = list(ex.map(compile_, cxx + c))
    errors_ = [(f, e) for f, (_o, e) in zip(cxx + c, res) if e]
    for f, e in errors_:
        print(f"ERROR {f}:\n{e[-3000:]}")
    if errors_:
        sys.exit(f"{len(errors_)} file(s) did not compile")
    link = [ZIG, "c++"] + TARGET + ["-shared", "-fPIC", "-s", "-Wl,--no-undefined", "-Wl,--version-script=src/libretro/link.T",
                                  "-o", output] + [o for o, _e in res] + ["-lpthread"]
    r = subprocess.run(link, cwd=base, capture_output=True, text=True)
    if r.returncode:
        sys.exit("link failed:\n" + r.stderr[-4000:])
    print(f"{output} ({os.path.getsize(output) // 1024} KB, {len(res)} sources)")


if __name__ == "__main__":
    main()
