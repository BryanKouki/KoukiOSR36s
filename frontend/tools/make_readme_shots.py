"""Builds the README's picture (github/_manual/docs/img/carrossel.png): six screens of the carousel on a demo KoukiOS
complete card, with made-up games and covers drawn here (no third-party art, unlike tools/make_preview.py).

Usage (in KoukiOS/frontend, after `sh build.sh desktop`): python tools/make_readme_shots.py
"""
import os
import random
import shutil
import subprocess
import sys

from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
FRONT = os.path.dirname(HERE)
KOUKI = os.path.dirname(FRONT)
PROJ = os.path.dirname(KOUKI)
EXE = os.path.join(FRONT, "build", "kouki.exe")
WORK = os.path.join(FRONT, "build", "readme_demo")
ROOT = os.path.join(WORK, "root")
HOME = os.path.join(ROOT, "home", "player")
OUT = os.path.join(PROJ, "github", "_manual", "docs", "img", "carrossel.png")
SYS_PUPPY = os.path.join(PROJ, "goodluck_base_a33_panel2", "extraido", "rootfs", "usr", "share", "puppy", "apps.puppy")
sys.path.insert(0, HERE)
import pack_labels  # noqa: E402

# made-up games: (file, title on the cover, two colours)
GAMES = {
    "gba": [("Kouki Quest.gba", "KOUKI\nQUEST", ("#3b2a8f", "#e0569b")), ("Neon Drift.gba", "NEON\nDRIFT", ("#0c3d5c", "#21d4c6")),
            ("Pocket Cat Tales.gba", "POCKET\nCAT", ("#7a3e12", "#f6c453"))],
    "snes": [("Lava Lamp Legends.sfc", "LAVA LAMP\nLEGENDS", ("#5b0f2e", "#ff7b3a")), ("Super Pixel Run.sfc", "PIXEL\nRUN", ("#14532d", "#a3e635"))],
    "nds": [("Dual Screen Garden.nds", "DUAL\nGARDEN", ("#1e3a8a", "#86efac")), ("Moon Postman.nds", "MOON\nPOSTMAN", ("#312e81", "#c4b5fd"))],
    "psp": [("Midnight Circuit.iso", "MIDNIGHT\nCIRCUIT", ("#0f172a", "#f43f5e")), ("Sky Harbor.iso", "SKY\nHARBOR", ("#075985", "#fde68a"))],
    "gb": [("Tiny Tetrapod.gb", "TINY\nTETRAPOD", ("#365314", "#d9f99d"))],
    "nes": [("Retro Rocket.nes", "RETRO\nROCKET", ("#7f1d1d", "#fca5a5"))],
    "psx": [("Orbit Zero.cue", "ORBIT\nZERO", ("#111827", "#60a5fa"))],
    "genesis": [("Blast Speed.md", "BLAST\nSPEED", ("#1e1b4b", "#38bdf8"))],
}
SHOTS = [("gba", ""), ("nds", ""), ("psp", ""), ("ports", ""), ("snes", "10:Y"), ("psx", "10:E")]  # --keys: Y = Settings, E = power button


def font(size):
    for f in ("C:/Windows/Fonts/arialbd.ttf", "C:/Windows/Fonts/segoeuib.ttf"):
        if os.path.exists(f):
            return ImageFont.truetype(f, size)
    return ImageFont.load_default()


def cover(path, title, colours, seed):
    """an original cover: a gradient, a few soft shapes, the title"""
    w, h = 480, 480
    a, b = (int(colours[0][i:i + 2], 16) for i in (1, 3, 5)), (int(colours[1][i:i + 2], 16) for i in (1, 3, 5))
    a, b = list(a), list(b)
    im = Image.new("RGB", (w, h))
    d = ImageDraw.Draw(im)
    for y in range(h):
        t = y / (h - 1)
        d.line([(0, y), (w, y)], fill=tuple(int(a[c] * (1 - t) + b[c] * t) for c in range(3)))
    rnd = random.Random(seed)
    for _ in range(7):
        r = rnd.randint(30, 120)
        x, y = rnd.randint(0, w), rnd.randint(0, h)
        d.ellipse([x - r, y - r, x + r, y + r], outline=(255, 255, 255), width=3)
    f = font(76)
    lines = title.split("\n")
    y = h // 2 - len(lines) * 44
    for line in lines:
        tw = d.textlength(line, font=f)
        d.text(((w - tw) / 2 + 4, y + 4), line, font=f, fill=(0, 0, 0))
        d.text(((w - tw) / 2, y), line, font=f, fill=(255, 255, 255))
        y += 88
    im.save(path)


def main():
    if not os.path.exists(EXE):
        subprocess.run(["sh", "build.sh", "desktop"], cwd=FRONT, check=True)
    shutil.rmtree(WORK, ignore_errors=True)
    os.makedirs(os.path.join(ROOT, "usr", "share", "puppy"))
    shutil.copy(SYS_PUPPY, os.path.join(ROOT, "usr", "share", "puppy", "apps.puppy"))
    k = os.path.join(HOME, "koukios")
    os.makedirs(HOME)
    shutil.copy(os.path.join(KOUKI, "installer", "goodluck", "apps.puppy"), HOME)
    shutil.copytree(os.path.join(FRONT, "assets"), os.path.join(k, "assets"))
    open(os.path.join(k, "config.txt"), "w", newline="\n").write("log 0\nlang en\n")
    home_extra = os.path.join(KOUKI, "installer", "goodluck", "home")  # GAMBIT 21, with its own icon
    for r, _d, fs in os.walk(home_extra):
        for f in fs:
            dst = os.path.join(HOME, os.path.relpath(os.path.join(r, f), home_extra))
            os.makedirs(os.path.dirname(dst), exist_ok=True)
            shutil.copy(os.path.join(r, f), dst)
    roms = os.path.join(HOME, "roms")
    manual = os.path.join(roms, "koukios", "labels_manual")  # where pack_labels looks (the factory layout)
    n = 0
    for system, games in GAMES.items():
        os.makedirs(os.path.join(roms, system), exist_ok=True)
        os.makedirs(os.path.join(manual, system), exist_ok=True)
        for fname, title, colours in games:
            open(os.path.join(roms, system, fname), "wb").close()
            cover(os.path.join(manual, system, os.path.splitext(fname)[0] + ".png"), title, colours, n)
            n += 1
        # pack_labels.py takes the games its gamelist.xml lists
        open(os.path.join(roms, system, "gamelist.xml"), "w", encoding="utf-8").write(
            "<gameList>" + "".join(f"<game><path>./{g[0]}</path><name>{os.path.splitext(g[0])[0]}</name></game>" for g in games) + "</gameList>")
    # the Ports platform's cover: the port's icon, keyed by its entry file (as the Manager's Ports.GerarPack does)
    os.makedirs(os.path.join(roms, "ports"))
    os.makedirs(os.path.join(manual, "ports"))
    open(os.path.join(roms, "ports", "gamelist.xml"), "w").write("<gameList><game><path>./gambit21.puppy</path></game></gameList>")
    shutil.copy(os.path.join(HOME, ".local", "share", "icons", "gambit21.png"), os.path.join(manual, "ports", "gambit21.png"))
    subprocess.run([sys.executable, os.path.join(HERE, "pack_labels.py"), roms, os.path.join(k, "labels"),
                    "--meshes", os.path.join(FRONT, "assets", "meshes"), "--systems", os.path.join(FRONT, "assets", "systems.txt")], check=True)
    shutil.rmtree(os.path.join(roms, "ports"))
    shots = []
    for i, (system, keys) in enumerate(SHOTS):
        open(os.path.join(k, "state.txt"), "w").write(f"{system} 0\n")
        png = os.path.join(WORK, f"shot{i}.png")
        args = [EXE, "--root", ROOT, "--data", k, "--screenshot", png, "--frame", "110"] + (["--keys", keys] if keys else [])
        subprocess.run(args, env=dict(os.environ, LANG="en_US.UTF-8"), capture_output=True, timeout=60, check=True)
        shots.append(Image.open(png).convert("RGB"))
    # 3 x 2, each screen at 2/3 of its size: 1280 x 640, a thin gap between them
    sw, sh, gap = 426, 320, 2
    sheet = Image.new("RGB", (3 * sw + 2 * gap, 2 * sh + gap), (24, 24, 27))
    for i, im in enumerate(shots):
        sheet.paste(im.resize((sw, sh), Image.LANCZOS), ((i % 3) * (sw + gap), (i // 3) * (sh + gap)))
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    sheet.save(OUT, optimize=True)
    print(f"{OUT}: {sheet.size}, {os.path.getsize(OUT) // 1024} KB, {n} made-up games")


if __name__ == "__main__":
    main()
