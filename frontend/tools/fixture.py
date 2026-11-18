"""Builds a test /storage on the PC (build/fixture) with the device's real configs and fake games.

Usage: python tools/fixture.py   (run in KoukiOS/frontend). Then: kouki.exe --root build/fixture --data build/fixture/roms/koukios
"""
import os
import shutil

HERE = os.path.dirname(os.path.abspath(__file__))
FRONT = os.path.dirname(HERE)
PROJ = os.path.dirname(os.path.dirname(FRONT))
if not os.path.isdir(os.path.join(PROJ, "original")):  # repository layout: frontend/ is at the root
    PROJ = os.path.dirname(FRONT)
P8 = os.path.join(PROJ, "original", "extraido", "p8-storage", ".config")
LABELS = os.path.join(PROJ, "label teste")
F = os.path.join(FRONT, "build", "fixture")

GAMES = {
    "gba": [("Pokemon - Emerald Version (USA).gba", "Pokémon Emerald Version", "pokemon_emerald_gba_custom_label_by_fredozero_dfg78sf-pre.png"),
            ("Advance Wars (USA).gba", "Advance Wars", None), ("Mother 3 (Japan).gba", "Mother 3", None),
            ("Sonic Advance (USA).gba", "Sonic Advance", None), ("Golden Sun (USA).gba", "Golden Sun", None),
            ("Kirby's Nightmare (USA).gba", "Kirby &amp; the quotes test", None)],
    "nds": [("Mario Kart DS (Europe).zip", "Mario Kart DS", "label_ds_mariokartds_au_thumb.jpg")],
    "psx": [("Crash Bandicoot (USA).cue", "Crash Bandicoot", None), ("Spyro the Dragon (USA).cue", "Spyro the Dragon", None)],
    "megadrive": [("Sonic the Hedgehog 2 (World).md", "Sonic the Hedgehog 2", None)],
    "snes": [("Super Mario World (USA).sfc", "Super Mario World", None), ("Chrono Trigger (USA).sfc", "Chrono Trigger", None)],
    "n64": [("Paper Mario (USA).z64", "Paper Mario", None)],
}

if __name__ == "__main__":
    if not os.path.isdir(P8):
        raise SystemExit("the extracted firmware is missing: first run system/tools/extract_original.py <your_image.img> original/extraido")
    shutil.rmtree(F, ignore_errors=True)
    for rel in ("emulationstation/es_systems.cfg", "emuelec/configs/emuelec.conf"):
        os.makedirs(os.path.dirname(os.path.join(F, ".config", rel)), exist_ok=True)
        shutil.copy(os.path.join(P8, rel), os.path.join(F, ".config", rel))
    for sys_, games in GAMES.items():
        d = os.path.join(F, "roms", sys_)
        os.makedirs(os.path.join(d, "downloaded_images"), exist_ok=True)
        gl = ["<?xml version=\"1.0\"?>\n<gameList>"]
        for fname, name_, img in games:
            open(os.path.join(d, fname), "wb").close()
            line_ = f"\t<game>\n\t\t<path>./{fname}</path>\n\t\t<name>{name_}</name>"
            if img and os.path.isfile(os.path.join(LABELS, img)):  # optional test images
                shutil.copy(os.path.join(LABELS, img), os.path.join(d, "downloaded_images", img))
                line_ += f"\n\t\t<image>./downloaded_images/{img}</image>"
            gl.append(line_ + "\n\t</game>")
        open(os.path.join(d, "gamelist.xml"), "w", encoding="utf-8").write("\n".join(gl) + "\n</gameList>\n")
    # per-game core override, as ES writes it in emuelec.conf
    with open(os.path.join(F, ".config", "emuelec", "configs", "emuelec.conf"), "a", encoding="utf-8") as c:
        c.write("gba[\"Kirby's Nightmare (USA).gba\"].core=gpsp\n")
    # as on the device: 104 NES homebrews the firmware copies again on every boot + 2 user ROMs,
    # and a factory gamelist with 3000 games that are not on the card (they must not show up)
    fw = os.path.join(F, "usr", "roms", "nes")
    nes = os.path.join(F, "roms", "nes")
    os.makedirs(fw, exist_ok=True)
    os.makedirs(nes, exist_ok=True)
    for i in range(104):
        for d in (fw, nes):
            open(os.path.join(d, f"HOMEBREW {i:03}.NES"), "wb").close()
    for fname in ("Super Mario Bros. (World).nes", "Zelda (USA).nes"):
        open(os.path.join(nes, fname), "wb").close()
    gl = ["<gameList>"] + [f"<game><path>./Fantasma {i}.zip</path><name>Fantasma {i}</name></game>" for i in range(3000)]
    gl.append("<game><path>./Zelda (USA).nes</path><name>The Legend of Zelda</name></game>")
    open(os.path.join(nes, "gamelist.xml"), "w", encoding="utf-8").write(chr(10).join(gl + ["</gameList>"]))
    # a game outside the gamelist (file only), which ES also shows
    open(os.path.join(F, "roms", "gba", "Metroid Fusion (USA).gba"), "wb").close()
    k = os.path.join(F, "roms", "koukios")
    os.makedirs(os.path.join(k, "assets"), exist_ok=True)
    shutil.copytree(os.path.join(FRONT, "assets", "meshes"), os.path.join(k, "assets", "meshes"))
    shutil.copy(os.path.join(FRONT, "assets", "systems.txt"), os.path.join(k, "assets", "systems.txt"))
    shutil.copy(os.path.join(FRONT, "assets", "font.atlas"), os.path.join(k, "assets", "font.atlas"))
    print("fixture in", F)
