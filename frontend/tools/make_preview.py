"""Builds "KoukiOS Preview" (at the project's root): the carousel on Windows over a sample KoukiOS complete card, to
see KoukiOS without the handheld. Open it with "Abrir KoukiOS.bat".

What is in it: build/kouki.exe (sh build.sh desktop) + SDL2.dll; a fake root with goodluckOS's apps.puppy and
KoukiOS's (the systems), sample ROMs (empty files with real names), the ports that come with KoukiOS (GAMBIT 21), and
the covers fetched for those names by the Manager's own "Fetch all covers" (windows/manager/tests --fetch: internet).
Those covers are third-party art: this folder is for looking on this PC, never for the GitHub release.

Usage (in KoukiOS/frontend): python tools/make_preview.py [--no-covers]
"""
import os
import shutil
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
FRONT = os.path.dirname(HERE)
KOUKI = os.path.dirname(FRONT)
PROJ = os.path.dirname(KOUKI)
OUT = os.path.join(PROJ, "KoukiOS Preview")
ROOT = os.path.join(OUT, "root")
HOME = os.path.join(ROOT, "home", "player")
SYS_PUPPY = os.path.join(PROJ, "goodluck_base_a33_panel2", "extraido", "rootfs", "usr", "share", "puppy", "apps.puppy")

SAMPLES = {
    "nes": ["Super Mario Bros. 3 (USA).nes", "The Legend of Zelda (USA).nes", "Mega Man 2 (USA).nes", "Metroid (USA).nes"],
    "snes": ["Super Mario World (USA).sfc", "The Legend of Zelda - A Link to the Past (USA).sfc", "Chrono Trigger (USA).sfc",
             "Donkey Kong Country (USA).sfc", "Super Metroid (Japan, USA).sfc"],
    "gb": ["Tetris (World).gb", "Pokemon - Red Version (USA, Europe).gb", "Super Mario Land (World).gb"],
    "gbc": ["Pokemon - Crystal Version (USA, Europe).gbc", "The Legend of Zelda - Link's Awakening DX (USA, Europe).gbc"],
    "gba": ["Pokemon - Emerald Version (USA, Europe).gba", "Advance Wars (USA).gba", "Golden Sun (USA, Europe).gba",
            "Metroid Fusion (USA).gba", "The Legend of Zelda - The Minish Cap (USA).gba"],
    "nds": ["Mario Kart DS (USA).nds", "New Super Mario Bros. (USA).nds", "Pokemon - HeartGold Version (USA).nds"],
    "genesis": ["Sonic The Hedgehog 2 (World).md", "Streets of Rage 2 (USA).md", "Gunstar Heroes (USA).md"],
    "sms": ["Alex Kidd in Miracle World (USA, Europe).sms", "Sonic The Hedgehog (USA, Europe).sms"],
    "gg": ["Sonic The Hedgehog (USA, Europe).gg", "Shinobi (USA, Europe).gg"],
    "psx": ["Crash Bandicoot (USA).cue", "Spyro the Dragon (USA).cue", "Final Fantasy VII (USA) (Disc 1).cue"],
    "psp": ["God of War - Chains of Olympus (USA).iso", "Monster Hunter Freedom Unite (USA).iso"],
}

BAT = r"""@echo off
rem KoukiOS Preview: the carousel on Windows over a sample card (keys in LEIA-ME.txt)
cd /d "%~dp0"
set LANG=pt_BR.UTF-8
start "" kouki.exe --root "%~dp0root" --data "%~dp0root\home\player\koukios"
"""

README = """KoukiOS Preview: o carrossel do KoukiOS no Windows, sobre um cartão de exemplo (KoukiOS completo).
Abra com "Abrir KoukiOS.bat".

Teclas (o controle do aparelho no teclado):
  setas            direcional
  Z ou Enter       A (jogar: aqui só registra o que rodaria)
  X ou Backspace   B (Apps)
  C                X (Inspecionar)
  V                Y (Ajustes)
  Q / W            L / R (plataforma anterior / próxima)
  E / R            L2 / R2
  M                SELECT (jogo aleatório)
  Esc              START
  P                botão de energia (menu de desligar)

Os jogos são arquivos vazios com nomes reais; as capas foram baixadas pelo "Buscar todas as capas" do Manager.
Ajustes, favoritos e tempos de jogo ficam em root\\home\\player\\koukios (apague a pasta root para recomeçar:
rode de novo tools\\make_preview.py).
"""


def main():
    exe = os.path.join(FRONT, "build", "kouki.exe")
    if not os.path.exists(exe):
        subprocess.run(["sh", "build.sh", "desktop"], cwd=FRONT, check=True)
    shutil.rmtree(OUT, ignore_errors=True)
    os.makedirs(os.path.join(ROOT, "usr", "share", "puppy"))
    shutil.copy(SYS_PUPPY, os.path.join(ROOT, "usr", "share", "puppy", "apps.puppy"))
    k = os.path.join(HOME, "koukios")
    os.makedirs(os.path.join(HOME, ".local"))
    open(os.path.join(HOME, ".local", "launcher.sh"), "w", newline="\n").write("# KoukiOS Preview\n")  # a goodluckOS HOME
    shutil.copy(os.path.join(KOUKI, "installer", "goodluck", "apps.puppy"), HOME)
    shutil.copytree(os.path.join(FRONT, "assets"), os.path.join(k, "assets"))
    open(os.path.join(k, "config.txt"), "w", newline="\n").write("log 0\n")
    home_extra = os.path.join(KOUKI, "installer", "goodluck", "home")  # the ports that come with KoukiOS
    for r, _d, fs in os.walk(home_extra):
        for f in fs:
            dst = os.path.join(HOME, os.path.relpath(os.path.join(r, f), home_extra))
            os.makedirs(os.path.dirname(dst), exist_ok=True)
            shutil.copy(os.path.join(r, f), dst)
    n = 0
    for system, games in SAMPLES.items():
        d = os.path.join(HOME, "roms", system)
        os.makedirs(d, exist_ok=True)
        for g in games:
            open(os.path.join(d, g), "wb").close()
            n += 1
    for f in (exe, os.path.join(FRONT, "build", "SDL2.dll")):
        shutil.copy(f, OUT)
    open(os.path.join(OUT, "Abrir KoukiOS.bat"), "w", newline="\r\n").write(BAT)
    open(os.path.join(OUT, "LEIA-ME.txt"), "w", encoding="utf-8", newline="\r\n").write(README)
    print(f"{n} sample games in {len(SAMPLES)} systems")
    if "--no-covers" not in sys.argv:  # the Manager's own Fetch all covers (labels where there are scans, else boxes)
        subprocess.run(["dotnet", "run", "-c", "Release", "--", "--fetch", HOME], cwd=os.path.join(KOUKI, "windows", "manager", "tests"), check=True)
    print(f"preview: {OUT}")


if __name__ == "__main__":
    main()
