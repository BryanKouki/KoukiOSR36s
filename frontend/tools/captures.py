"""Captures every screen of the carousel at 640x480 on the PC and builds a contact sheet to inspect.

Usage (in KoukiOS/frontend, after `sh build.sh desktop`): python -I tools/captures.py [--only NAME] [--lang CODE]
Fake /storage = tools/fixture.py + the project's roms_falsas/fabrica (2 fake ROMs for every console).
Output: build/captures/<name>.png, build/captures/sheet_<n>.png and build/captures/run.log (stderr of each run).
Checks done here (FAIL = exit 1): the program exits 0, the PNG exists, and no bright UI pixel reaches the outer
8 px rows at the top and bottom (the background dots are dim so they never count).
"""
import os
import shutil
import subprocess
import sys

from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
FRONT = os.path.dirname(HERE)
PROJ = os.path.dirname(os.path.dirname(FRONT))
FIX = os.path.join(FRONT, "build", "fixture")
OUT = os.path.join(FRONT, "build", "captures")
EXE = os.path.join(FRONT, "build", "kouki.exe")
SETTLE = 45  # frames after the last key (springs settle in ~0.6 s)


def keys(*seq, start=10, step=8):
    """("S","S","Y") -> "10:S,18:S,26:Y" and the frame to shoot."""
    parts = [f"{start + i * step}:{k}" for i, k in enumerate(seq)]
    return ",".join(parts), start + len(seq) * step + SETTLE


def shots(n_systems):
    out = []
    for i in range(n_systems):
        out.append((f"sys_{i:02}", ("S",) * i, {}))
        out.append((f"sys_{i:02}_2d", ("S",) * i, {"KOUKI_2D": "1"}))
    out.append(("scroll_right", ("R", "R"), {}))
    out.append(("customize", ("X",), {}))
    out.append(("customize_colors", ("X", "D", "R"), {}))
    out.append(("apps", ("B",), {}))
    out.append(("power", ("E",), {}))
    out.append(("power_confirm", ("E", "A"), {}))
    # Settings opens on Appearance (tab 1); U goes to Platforms. Tabs: Platforms, Appearance, Display, Carousel,
    # Games, Audio, Controls, System, About
    for t in range(10):
        nav = ("U",) if t == 0 else ("D",) * (t - 1)
        out.append((f"settings_tab{t}", ("Y",) + nav, {}))
        if t < 9:
            out.append((f"settings_tab{t}_items", ("Y",) + nav + ("R", "D"), {}))
    out.append(("settings_display_aa_modal", ("Y", "D", "R", "A"), {}))
    out.append(("settings_display_log_modal", ("Y", "D", "R", "D", "D", "D", "A"), {}))
    out.append(("settings_display_lang_modal", ("Y", "D", "R", "D", "D", "D", "D", "A"), {}))
    out.append(("settings_display_fps_modal", ("Y", "D", "R", "D", "D", "A"), {}))
    out.append(("settings_carousel_sort_modal", ("Y", "D", "D", "R", "D", "A"), {}))
    out.append(("settings_carousel_bottom", ("Y", "D", "D", "R") + ("D",) * 5, {}))
    out.append(("settings_audio_levels", ("Y", "D", "D", "D", "D", "R"), {}))
    out.append(("settings_audio_music_on", ("Y", "D", "D", "D", "D", "R", "D", "D", "D", "A", "D"), {}))
    out.append(("settings_audio_tracks", ("Y", "D", "D", "D", "D", "R", "D", "D", "D", "A", "D", "D", "A"), {}))
    out.append(("settings_games_hidden", ("Y", "D", "D", "D", "R", "D"), {}))
    out.append(("settings_palette_modal", ("Y", "R", "A"), {}))
    out.append(("settings_system_ds_modal", ("Y",) + ("D",) * 6 + ("R", "A"), {}))
    out.append(("settings_system_clock", ("Y",) + ("D",) * 6 + ("R", "D", "A", "R", "R", "U"), {}))
    out.append(("settings_system_tz_modal", ("Y",) + ("D",) * 6 + ("R", "D", "D", "A"), {}))
    out.append(("settings_pattern_modal", ("Y", "R", "D", "D", "A"), {}))
    out.append(("customize_toggles", ("X", "D", "D", "D", "D", "D"), {}))
    out.append(("customize_favorite_on", ("X", "D", "D", "D", "D", "D", "A"), {}))
    out.append(("lava_lamp", (), {}, "pattern 2\n"))
    out.append(("lava_lamp_ocean_light", (), {}, "pattern 2\npalette 7\ndark 0\ngrad_auto 0\n"))
    out.append(("favorites_platform", ("P",), {}))
    out.append(("fast_skip_r2", ("J",), {}))
    return out


def prepare():
    subprocess.run([sys.executable, "-I", os.path.join(HERE, "fixture.py")], check=True, cwd=FRONT)
    fake = os.path.join(PROJ, "roms_falsas", "fabrica", "roms")
    shutil.copytree(fake, os.path.join(FIX, "roms"), dirs_exist_ok=True)  # nested folders too (ports/doom...)
    assets = os.path.join(FIX, "roms", "koukios", "assets")
    for f in os.listdir(os.path.join(FRONT, "assets")):
        if f.endswith(".atlas") or f == "systems.txt":
            shutil.copy(os.path.join(FRONT, "assets", f), assets)
    shutil.rmtree(os.path.join(assets, "lang"), ignore_errors=True)
    shutil.copytree(os.path.join(FRONT, "assets", "lang"), os.path.join(assets, "lang"))
    subprocess.run([sys.executable, "-I", os.path.join(HERE, "pack_labels.py"), os.path.join(FIX, "roms"),
                    os.path.join(FIX, "roms", "koukios", "labels")], check=True, cwd=FRONT)


BASE_CFG = BASE_GAMES = ""


def run(name, seq, env, log, extra=""):
    k, frame = keys(*seq)
    with open(os.path.join(FIX, "roms", "koukios", "config.txt"), "w") as c:  # base config + this shot's lines
        c.write(BASE_CFG + extra)
    with open(os.path.join(FIX, "roms", "koukios", "games.txt"), "w") as c:  # shots must not see each other's favorites
        c.write(BASE_GAMES)
    png = os.path.join(OUT, name + ".png")
    e = dict(os.environ, **env)
    st = os.path.join(FIX, "roms", "koukios", "state.txt")  # every shot starts on the first system, first game
    if os.path.exists(st):
        os.remove(st)
    r = subprocess.run([EXE, "--root", FIX, "--data", os.path.join(FIX, "roms", "koukios"),
                        "--screenshot", png, "--frame", str(frame), "--keys", k],
                       env=e, capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=60)
    log.write(f"=== {name} keys={k} frame={frame} rc={r.returncode}\n{r.stderr}\n")
    problems = []
    if r.returncode != 0:
        problems.append(f"exit {r.returncode}")
    if not os.path.isfile(png):
        problems.append("no png")
        return problems
    im = Image.open(png).convert("L")
    w, h = im.size
    if (w, h) != (640, 480):
        problems.append(f"size {w}x{h}")
    # UI text/boxes crossing the outer 8 px (near-white UI; background dots blend to <= 250): left/top/bottom only,
    # the carousel legitimately runs off the left/right edges in the middle band, so check top and bottom strips
    px = im.load()
    for y in list(range(0, 8)) + list(range(h - 8, h)):
        hits = sum(1 for x in range(w) if px[x, y] > 250)
        if hits > 12:
            problems.append(f"bright pixels at the {'top' if y < 8 else 'bottom'} edge (row {y}: {hits})")
            break
    return problems


def sheet(names):
    cols, tw, th = 4, 320, 240
    pages = []
    for p in range(0, len(names), 16):
        chunk = names[p:p + 16]
        rows = (len(chunk) + cols - 1) // cols
        im = Image.new("RGB", (cols * tw, rows * (th + 16)), (60, 60, 60))
        d = ImageDraw.Draw(im)
        for i, n in enumerate(chunk):
            x, y = (i % cols) * tw, (i // cols) * (th + 16)
            f = os.path.join(OUT, n + ".png")
            if os.path.isfile(f):
                im.paste(Image.open(f).convert("RGB").resize((tw, th)), (x, y + 16))
            d.text((x + 4, y + 2), n, fill=(255, 255, 0))
        path = os.path.join(OUT, f"sheet_{p // 16}.png")
        im.save(path)
        pages.append(path)
    return pages


if __name__ == "__main__":
    only = sys.argv[sys.argv.index("--only") + 1] if "--only" in sys.argv else None
    lang = sys.argv[sys.argv.index("--lang") + 1] if "--lang" in sys.argv else "pt-BR"
    if lang != "pt-BR":
        OUT = os.path.join(OUT, lang)
    os.makedirs(OUT, exist_ok=True)
    prepare()
    BASE_CFG = "log 2\nlang " + lang + "\n"
    k = os.path.join(FIX, "roms", "koukios")
    # favorites (one GBA, one PSX), one hidden game and some playtime, as a user would have them
    def h(n):
        x = 2166136261
        for b in n.encode():
            x = ((x ^ b) * 16777619) & 0xFFFFFFFF
        return x
    BASE_GAMES = (f"g gba {h('Advance Wars (USA).gba'):08x} 1 0 7380 1763000000\n"
                  f"g psx {h('Crash Bandicoot (USA).cue'):08x} 1 0 600 1763100000\n"
                  f"g gba {h('Golden Sun (USA).gba'):08x} 0 1 0 0\n")
    # one short WAV in koukios/music: the music path is exercised (log line "music: 1 tracks")
    import struct, math
    os.makedirs(os.path.join(k, "background-menu"), exist_ok=True)
    pcm = b"".join(struct.pack("<h", int(8000 * math.sin(2 * math.pi * 440 * i / 44100))) for i in range(44100))
    with open(os.path.join(k, "background-menu", "test tone.wav"), "wb") as w:
        w.write(b"RIFF" + struct.pack("<I", 36 + len(pcm)) + b"WAVEfmt " + struct.pack("<IHHIIHH", 16, 1, 1, 44100, 88200, 2, 16)
                + b"data" + struct.pack("<I", len(pcm)) + pcm)
    # one system per folder the ES config lists and that has games: count by stepping until the first repeats
    n_systems = int(os.environ.get("KOUKI_NSYS", "0")) or 14
    fails = 0
    with open(os.path.join(OUT, "run.log"), "w", encoding="utf-8") as log:
        todo = [s for s in shots(n_systems) if not only or s[0].startswith(only)]
        for name, seq, env, *extra in todo:
            p = run(name, seq, env, log, *extra)
            print(f"{'FAIL' if p else 'PASS'} {name} {'; '.join(p)}")
            fails += bool(p)
    for page in sheet([s[0] for s in todo]):
        print(page)
    sys.exit(1 if fails else 0)
