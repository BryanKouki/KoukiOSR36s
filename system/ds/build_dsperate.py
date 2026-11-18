"""Builds DSperate (beebono/DSperate, GPL-3.0) for the R36S: armhf, glibc 2.36, Cortex-A7, NEON + the ARMv7 JIT,
SDL2 frontend linked against the goodluckOS image's SDL2 (the same way frontend/build.sh links kouki-glos).

Why: goodluckOS adopted DSperate (main branch, 2026-11-13) but no released image ships it. It has an ARM -> ARMv7
recompiler and needs no BIOS. No cmake/ninja on Windows: this reads the source lists of the project's CMakeLists
(the options goodluckOS uses minus what the A33 cannot use: no Wayland, no Vulkan, no RetroAchievements, no Wi-Fi,
no tests, no headless), writes the two files CMake would generate (embedded translations, version stamp) and calls
zig in parallel.

Usage: python KoukiOS/system/ds/build_dsperate.py <DSperate clone folder> [out]
Output: system/ds/build/dsperate (default)
"""
import os
import re
import subprocess
import sys
from concurrent.futures import ThreadPoolExecutor

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(HERE)))
ZIG = os.environ.get("ZIG") or os.path.join(ROOT, "ferramentas", "zig-x86_64-windows-0.17.1", "zig.exe")
SDL = os.environ.get("SDL") or os.path.join(ROOT, "ferramentas", "SDL2-2.32.10", "x86_64-w64-mingw32")
SYSROOT_GLOS = os.path.join(ROOT, "KoukiOS", "frontend", "build", "sysroot-glos")  # libSDL2.so from build.sh goodluck
TARGET = ["-target", "arm-linux-gnueabihf.2.36", "-mcpu=cortex_a7", "-mfpu=neon-vfpv4", "-mfloat-abi=hard"]
DEFS = ["-O3", "-DNDEBUG", "-fno-stack-protector", "-U_FORTIFY_SOURCE", "-D_FORTIFY_SOURCE=0", "-DDSPERATE_JIT=1",
        "-DDSPERATE_JIT_A32=1", "-DDSPERATE_GLES=1", "-w"]
# Default ("safe"): no NEON kernels and no automatic vectorization. Built with clang, those two put alignment hints on
# NEON loads/stores ([rN:64]/[rN:128]; 92 in kernels_neon.cpp, 128 in engine2d.cpp); on ARMv7 a hinted access to a
# misaligned address is a SIGBUS the kernel cannot fix, and the first device test died of SIGBUS (exit 135) in Mario
# Kart DS. Upstream builds ARMv7 with GCC and tests on ARM64 only. --fast = the first build (NEON + vectorized), to compare.
FAST = "--fast" in sys.argv
# --gcc: GCC like upstream (Arm GNU Toolchain 14.2 for arm-none-linux-gnueabihf, the Windows-hosted equivalent of the
# Buildroot GCC goodluckOS uses), with NEON kernels and its own vectorizer: GCC barely puts alignment hints on NEON
# loads/stores, which is the clang difference behind the SIGBUS. Static libstdc++/libgcc: no dependency on the image's.
GCC = "--gcc" in sys.argv
GCC_BIN = os.path.join(ROOT, "ferramentas", "arm-gnu-toolchain-14.2.rel1", "bin")
if GCC:
    FAST = True  # NEON + vectorization, the way upstream builds
    TARGET = ["-march=armv7-a", "-mtune=cortex-a7", "-mfpu=neon-vfpv4", "-mfloat-abi=hard", "-marm"]
SAFE_FLAGS = [] if FAST else ["-fno-vectorize", "-fno-slp-vectorize"]
NEON_DEFS = ["-DDSPERATE_NEON=1", "-DDS_A32_SUBSET=1"] if FAST else []
CRASHLOG = os.path.join(HERE, "dsperate_crashlog.c")  # KoukiOS's crash report (signal, code, pc, address) into game.log

CORE = """nds.cpp nds_dsi.cpp crypto/aes.c crypto/sha1.cpp bios/freebios_data.cpp bios/firmware_gen.cpp profile.cpp
handoff_stats.cpp host_cores.cpp pc_sampler.cpp mem/page_table.cpp mem/fastmem_census.cpp mem/fastmem.cpp mem/bus.cpp
mem/timing.cpp dma/dma.cpp dma/ndma.cpp cart/cart.cpp cart/rom_source.cpp cart/zip.cpp cart/zip_cache.cpp
cart/miniz/miniz_tinfl.c cart/miniz/miniz_tdef.c cart/miniz/miniz.c slot2/slot2.cpp slot2/compat.cpp cheat/ar_engine.cpp
cheat/analog_db.cpp cheat/database.cpp sched/scheduler.cpp cpu/cpu.cpp cpu/cp15.cpp cpu/idle_loop.cpp cpu/wait_loop.cpp
cpu/interp/interp.cpp cpu/interp/interp_arm.cpp cpu/interp/interp_thumb.cpp gpu/gpu.cpp gpu/pow_compat.c gpu/engine2d.cpp
gpu/engine2d_regs.cpp gpu/vram_map.cpp gpu/gpu3d.cpp gpu/render3d.cpp gpu/texcache.cpp gpu/kernels_ref.cpp gpu/colour.cpp
spu/spu.cpp input/input_log.cpp io/io.cpp io/wifi.cpp io/dsi_aes.cpp io/dsi_dsp.cpp io/dsi_camera.cpp io/dsi_sd.cpp
io/dsi_nand_fs.cpp io/dsi_nand_persist.cpp io/dsi_title_install.cpp io/dsi_nand_launch.cpp io/dsi_nand_synth.cpp
io/dsi_sd_card.cpp io/dsi_font.cpp io/dsi_nwifi.cpp
cpu/jit/runtime.cpp cpu/jit/bios_sha1.cpp cpu/jit/a32/stubs.cpp cpu/jit/a32/translate.cpp
gpu/vk/vk_device.cpp gpu/vk/vk_lean.cpp gpu/gpu_raster.cpp gpu/gl/gl_api.cpp gpu/gl/gl_shaders.cpp gpu/gl/gl_lean.cpp""".split()
VIDEO = ["layout.cpp", "select.cpp"]
# GCC accepts these, clang (zig) does not; fixed in a copy at build time, the clone stays as it is (GPL: documented here)
PATCHES = {
    # function pointer stored as const void*: clang refuses the cast that drops const
    "gpu/render3d.cpp": [(r"reinterpret_cast<GatherNFn>\(sh\.gather4\)", "reinterpret_cast<GatherNFn>(const_cast<void*>(sh.gather4))")],
    # clang's arm_neon.h makes vst1_u32 & co. macros: a braced vector literal inside needs parentheses
    "gpu/kernels_neon.cpp": [(r"\b((?:u?int|float)\d+x\d+_t)\{([^{}()]*)\}", r"(\1{\2})")],
}
SDLFE = """main.cpp config.cpp display.cpp audio.cpp input.cpp pad_faces.cpp menu.cpp ui_font.cpp settings.cpp lid.cpp
mic_alsa.cpp loader_cart.cpp dmaheap.cpp display_drm.cpp display_disp.cpp display_fbdev.cpp display_wl_stub.cpp
gpu_present.cpp video/present_vk_import.cpp video/present_rga.cpp""".split()


def gen_po(base, out):
    """= cmake/embed_po.cmake: every po/*.po as a byte array plus the table i18n.cpp reads."""
    po = sorted(f for f in os.listdir(os.path.join(base, "po")) if f.endswith(".po"))
    src = ("// Generated by build_dsperate.py (= cmake/embed_po.cmake) from po/*.po; do not edit.\nnamespace ds::i18n::detail {\n"
           "struct BuiltinPo { const char* code; const char* begin; const char* end; };\n")
    table = ""
    for n, f in enumerate(po):
        data = open(os.path.join(base, "po", f), "rb").read()
        src += f"static const unsigned char kPo{n}[] = {{{''.join(f'0x{b:02x},' for b in data)}0}};\n"
        table += f'  {{"{f[:-3]}", reinterpret_cast<const char*>(kPo{n}), reinterpret_cast<const char*>(kPo{n}) + {len(data)}}},\n'
    src += (f"extern const BuiltinPo kBuiltinPo[] = {{\n{table}  {{nullptr, nullptr, nullptr}},\n}};\n"
            f"extern const unsigned kBuiltinPoCount = {len(po)};\n}}  // namespace ds::i18n::detail\n")
    open(out, "w", encoding="utf-8", newline="\n").write(src)
    return len(po)


def gen_version(base, out):
    """= cmake/version.cmake: nearest tag (or "unknown") and the short commit."""
    def git(*a):
        r = subprocess.run(["git", *a], cwd=base, capture_output=True, text=True)
        return r.stdout.strip() if r.returncode == 0 else ""
    tag, h = git("describe", "--tags", "--abbrev=0") or "unknown", git("rev-parse", "--short", "HEAD") or "unknown"
    open(out, "w", encoding="utf-8", newline="\n").write(
        "// Generated by build_dsperate.py (= cmake/version.cmake).\nextern const char* const kDsperateVersion;\n"
        f'extern const char* const kDsperateCommit;\nconst char* const kDsperateVersion = "{tag}";\n'
        f'const char* const kDsperateCommit = "{h}";\n')
    return tag, h


def main():
    args = [a for a in sys.argv[1:] if a not in ("--fast", "--gcc")]
    base = os.path.abspath(args[0])
    src = os.path.join(base, "src")
    output = os.path.abspath(args[1] if len(args) > 1 else os.path.join(HERE, "build", "dsperate-gcc" if GCC else "dsperate-fast" if FAST else "dsperate"))
    obj = os.path.join(os.path.dirname(output), "obj_dsperate_gcc" if GCC else "obj_dsperate_fast" if FAST else "obj_dsperate")  # flags differ per variant
    os.makedirs(obj, exist_ok=True)
    npo = gen_po(base, os.path.join(obj, "builtin_po.cpp"))
    tag, h = gen_version(base, os.path.join(obj, "version.cpp"))
    p = lambda *a: os.path.join(*a).replace("\\", "/")  # noqa: E731  (forward slashes: .incbin and -D strings)
    core_dir = p(src, "core")
    jobs = [(p(core_dir, f), []) for f in CORE + (["gpu/kernels_neon.cpp"] if FAST else [])]
    jobs += [(p(CRASHLOG), [])]
    jobs += [(p(src, "frontend", "video", f), ["-ffp-contract=off"] if f == "layout.cpp" else []) for f in VIDEO]
    jobs += [(p(src, "frontend", "i18n", "i18n.cpp"), []), (p(obj, "builtin_po.cpp"), [])]
    jobs += [(p(src, "frontend", "sdl", f), []) for f in SDLFE]
    jobs += [(p(obj, "version.cpp"), [])]
    per_file = {
        "cart/miniz/miniz_tinfl.c": ["-DMINIZ_NO_DEFLATE_APIS", "-DMINIZ_NO_STDIO", "-DMINIZ_NO_TIME"],
        "cart/miniz/miniz.c": ["-DMINIZ_NO_ZLIB_APIS", "-DMINIZ_NO_STDIO", "-DMINIZ_NO_TIME"],
        "cart/miniz/miniz_tdef.c": ["-DMINIZ_NO_INFLATE_APIS", "-DMINIZ_NO_STDIO", "-DMINIZ_NO_TIME"],
        "io/dsi_font.cpp": [f'-DDSPERATE_DSI_FONT_DIR="{p(core_dir, "io", "dsi_font")}"'],
        "cheat/analog_db.cpp": [f'-DDSPERATE_ANALOG_DB_DIR="{p(core_dir, "cheat", "analog_db")}"'],
        "gpu/gl/gl_shaders.cpp": [f'-DDSPERATE_GL_SHADER_DIR="{p(core_dir, "gpu", "gl", "shaders")}"',
                                  f'-DDSPERATE_VK_DIR="{p(core_dir, "gpu", "vk")}"'],
    }
    inc = ["-I" + p(src), "-I" + p(src, "core", "cart", "miniz"), "-I" + p(SDL, "include"), "-I" + p(SDL, "include", "SDL2")]

    def compile_(job):
        f, extra = job
        rel = os.path.relpath(f, core_dir).replace("\\", "/") if f.startswith(core_dir) else ""
        if rel in PATCHES and not GCC:  # patched copy (clang only); its own folder stays first for "..." includes
            t = open(f, encoding="utf-8").read()
            for a, b in PATCHES[rel]:
                t, n = re.subn(a, b, t)
                assert n, f"patch for {rel} no longer applies: {a}"
            pf = os.path.join(obj, "patched", rel.replace("/", "_"))
            os.makedirs(os.path.dirname(pf), exist_ok=True)
            if not os.path.exists(pf) or open(pf, encoding="utf-8").read() != t:
                open(pf, "w", encoding="utf-8", newline="\n").write(t)
            extra = extra + ["-iquote", os.path.dirname(f)]
            f = pf
        o = os.path.join(obj, os.path.relpath(f, base if f.startswith(p(base)) else obj).replace("\\", "_").replace("/", "_") + ".o")
        if os.path.exists(o) and os.path.getmtime(o) > os.path.getmtime(f):
            return o, None
        is_c = f.endswith(".c")
        cc = [os.path.join(GCC_BIN, "arm-none-linux-gnueabihf-" + ("gcc" if is_c else "g++") + ".exe")] if GCC else [ZIG, "cc" if is_c else "c++"]
        cmd = cc + TARGET + DEFS + NEON_DEFS + SAFE_FLAGS + inc + per_file.get(rel, []) + extra
        cmd += ["-std=gnu11"] if is_c else ["-std=c++17"]
        r = subprocess.run(cmd + ["-c", f, "-o", o], capture_output=True, text=True)
        return o, (r.stderr if r.returncode else None)

    with ThreadPoolExecutor(os.cpu_count() or 4) as ex:
        res = list(ex.map(compile_, jobs))
    errors_ = [(f, e) for (f, _x), (_o, e) in zip(jobs, res) if e]
    for f, e in errors_[:8]:
        print(f"ERROR {f}:\n{e[-2500:]}")
    if errors_:
        sys.exit(f"{len(errors_)} file(s) did not compile")
    objs = [o for o, _e in res] + ["-L" + SYSROOT_GLOS, "-lSDL2", "-ldl", "-lpthread", "-lm"]
    for out_, strip in ((output + ".debug", []), (output, ["-s"])):  # .debug keeps the symbols: crash pc -> function
        ld = [os.path.join(GCC_BIN, "arm-none-linux-gnueabihf-g++.exe"), "-static-libstdc++", "-static-libgcc"] if GCC else [ZIG, "c++"]
        r = subprocess.run(ld + TARGET + strip + ["-Wl,--allow-shlib-undefined", "-o", out_] + objs,
                           capture_output=True, text=True)
        if r.returncode:
            sys.exit("link failed:\n" + r.stderr[-4000:])
    print(f"{output} ({os.path.getsize(output) // 1024} KB, {len(res)} sources, {npo} translations, {tag} {h})")


if __name__ == "__main__":
    main()
