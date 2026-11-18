"""Builds <project>/roms_falsas: 2 fake ROMs (famous games, No-Intro/Redump or MAME names) for EVERY console of both systems.

Usage (in KoukiOS/frontend): python -I tools/make_fake_roms.py
  roms_falsas/fabrica/roms/<folder>            factory system (EmuELEC): copy "roms" onto the ROMS partition
  roms_falsas/koukios-completo/roms/<folder>   full KoukiOS (goodluckOS): copy "roms" onto the HOME partition
The files are small text files: menus, covers, media and navigation work; the emulators do not run them.
The folders and extensions come from the real configs (es_systems.cfg extracted from your factory image, goodluckOS
apps.puppy); every name is checked against them, so the carousel lists every console.
"""
import os
import re
import shutil
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
PROJ = os.path.dirname(os.path.dirname(os.path.dirname(HERE)))
OUT = os.path.join(PROJ, "roms_falsas")
ES = os.path.join(PROJ, "original", "extraido", "p8-storage", ".config", "emulationstation", "es_systems.cfg")
PUPPY = [os.path.join(PROJ, "goodluck_base_a33_panel2", "extraido", "rootfs", "usr", "share", "puppy", "apps.puppy"),
         os.path.join(PROJ, "KoukiOS", "installer", "goodluck", "apps.puppy")]
NOT_GAMES = {"imageviewer", "mplayer", "karaoke"}

# es_systems name -> two file names (extension included)
FACTORY = {
    "amiga": ["Lemmings (1991)(Psygnosis).adf", "Sensible Soccer (1992)(Renegade).adf"],
    "amigacd32": ["Microcosm (1994)(Psygnosis).iso", "Super Stardust (1994)(Team17).iso"],
    "amstradcpc": ["Gryzor (1987)(Ocean).dsk", "Batman (1986)(Ocean).dsk"],
    "amstradgx4000": ["Burnin' Rubber (1990)(Ocean).cpr", "Pang (1990)(Ocean).cpr"],
    "arcade": ["pacman.zip", "galaga.zip"],
    "fbn": ["mslug.zip", "sf2.zip"],
    "cps1": ["ffight.zip", "sf2ce.zip"],
    "cps2": ["ssf2t.zip", "mvsc.zip"],
    "cps3": ["sfiii3.zip", "jojoba.zip"],
    "megaduck": ["Snake Roy (World).bin", "Suleiman's Treasure (World).bin"],
    "daphne": ["lair.daphne", "ace.daphne"],
    "mame": ["dkong.zip", "1942.zip"],
    "atomiswave": ["kofxi.zip", "mslug6.zip"],
    "naomi": ["mvsc2.zip", "crzytaxi.zip"],
    "3do": ["Road Rash (USA).chd", "Gex (USA).chd"],
    "atari800": ["Boulder Dash (USA).atr", "Star Raiders (USA).atr"],
    "atari2600": ["Pitfall! (USA).a26", "River Raid (USA).a26"],
    "atari5200": ["Pac-Man (USA).rom", "Centipede (USA).rom"],
    "atari7800": ["Asteroids (USA).a78", "Ms. Pac-Man (USA).a78"],
    "atarist": ["Dungeon Master (1987)(FTL).st", "Speedball 2 (1990)(Image Works).st"],
    "atarijaguar": ["Alien vs Predator (World).j64", "Tempest 2000 (World).j64"],
    "atarilynx": ["California Games (USA, Europe).lnx", "Chip's Challenge (USA, Europe).lnx"],
    "wonderswan": ["Gunpey (Japan).ws", "Klonoa - Moonlight Museum (Japan).ws"],
    "wonderswancolor": ["Final Fantasy (Japan).wsc", "Digimon Adventure 02 - D1 Tamers (Japan).wsc"],
    "odyssey2": ["K.C. Munchkin! (USA, Europe).bin", "Pick Axe Pete! (USA, Europe).bin"],
    "videopac": ["Quest for the Rings (Europe).bin", "Satellite Attack (Europe).bin"],
    "pcengine": ["Bomberman '93 (Japan).pce", "PC Genjin (Japan).pce"],
    "pcenginecd": ["Akumajou Dracula X - Chi no Rondo (Japan).cue", "Ys I & II (Japan).cue"],
    "tg16": ["Blazing Lazers (USA).pce", "Bonk's Adventure (USA).pce"],
    "tg16cd": ["Ys Book I & II (USA).cue", "Lords of Thunder (USA).cue"],
    "supergrafx": ["1941 - Counter Attack (Japan).sgx", "Daimakaimura (Japan).sgx"],
    "famicom": ["Super Mario Bros. 3 (Japan).nes", "Rockman 2 - Dr. Wily no Nazo (Japan).nes"],
    "fds": ["Zelda no Densetsu (Japan).fds", "Metroid (Japan).fds"],
    "sfc": ["Super Mario World (Japan).sfc", "Seiken Densetsu 3 (Japan).sfc"],
    "nes": ["Super Mario Bros. (World).nes", "Legend of Zelda, The (USA).nes"],
    "nesh": ["Super Mario Bros. 3Mix.nes", "Legend of Zelda, The - Outlands.nes"],
    "snes": ["Super Mario World (USA).sfc", "Legend of Zelda, The - A Link to the Past (USA).sfc"],
    "snesmsu1": ["Super Metroid (MSU-1).sfc", "Chrono Trigger (MSU-1).sfc"],
    "snesh": ["Super Metroid Redesign.sfc", "Super Mario World - The Second Reality Project.sfc"],
    "n64": ["Super Mario 64 (USA).z64", "Legend of Zelda, The - Ocarina of Time (USA).z64"],
    "virtualboy": ["Mario's Tennis (Japan, USA).vb", "Virtual Boy Wario Land (Japan, USA).vb"],
    "gb": ["Tetris (World).gb", "Pokemon - Red Version (USA, Europe).gb"],
    "gbc": ["Pokemon - Gold Version (USA, Europe).gbc", "Legend of Zelda, The - Link's Awakening DX (USA, Europe).gbc"],
    "gba": ["Pokemon - Emerald Version (USA, Europe).gba", "Legend of Zelda, The - The Minish Cap (USA).gba"],
    "gameandwatch": ["Ball.mgw", "Donkey Kong.mgw"],
    "nds": ["Mario Kart DS (USA).nds", "New Super Mario Bros. (USA).nds"],
    "gbah": ["Pokemon Unbound.gba", "Fire Emblem - The Last Promise.gba"],
    "gbch": ["Pokemon Crystal Clear.gbc", "Pokemon Prism.gbc"],
    "gbh": ["Pokemon Brown.gb", "Super Mario Land DX.gb"],
    "wii": ["Mario Kart Wii (USA).iso", "Super Mario Galaxy (USA).iso"],
    "gamecube": ["Super Mario Sunshine (USA).iso", "Legend of Zelda, The - The Wind Waker (USA).iso"],
    "pokemini": ["Pokemon Party Mini (Europe).min", "Pokemon Pinball Mini (Japan).min"],
    "sg-1000": ["Girl's Garden (Japan).sg", "Congo Bongo (Japan).sg"],
    "mastersystem": ["Alex Kidd in Miracle World (USA, Europe).sms", "Sonic The Hedgehog (USA, Europe).sms"],
    "megadrive": ["Sonic The Hedgehog 2 (World).md", "Streets of Rage 2 (USA).md"],
    "megadrivemsu": ["Sonic The Hedgehog (MSU).md", "Streets of Rage 2 (MSU).md"],
    "genesis": ["Sonic The Hedgehog (USA, Europe).md", "Gunstar Heroes (USA).md"],
    "segacd": ["Sonic CD (USA).chd", "Lunar - The Silver Star (USA).chd"],
    "sega32x": ["Knuckles' Chaotix (Japan, USA).32x", "Virtua Racing Deluxe (USA).32x"],
    "saturn": ["Nights into Dreams... (USA).chd", "Panzer Dragoon Saga (USA).chd"],
    "dreamcast": ["Sonic Adventure (USA).chd", "Crazy Taxi (USA).chd"],
    "gamegear": ["Sonic The Hedgehog (USA, Europe).gg", "Shinobi (USA, Europe).gg"],
    "ggh": ["Sonic The Hedgehog - Triple Trouble (Hack).gg", "Shinobi II (Hack).gg"],
    "genh": ["Sonic 1 Megamix.md", "Streets of Rage - Remix.md"],
    "megadrive-japan": ["Sonic The Hedgehog (Japan).md", "Puyo Puyo (Japan).md"],
    "sc-3000": ["Champion Golf (Japan).sg", "Star Jacker (Japan).sg"],
    "neogeo": ["mslug.zip", "kof98.zip"],
    "neocd": ["Metal Slug (Japan).chd", "King of Fighters '96, The (Japan).chd"],
    "ngp": ["King of Fighters R-1 (Europe).ngp", "Samurai Shodown! (Japan).ngp"],
    "ngpc": ["Sonic The Hedgehog - Pocket Adventure (World).ngc", "SNK vs. Capcom - The Match of the Millennium (World).ngc"],
    "openbor": ["Streets of Rage Remake.pak", "Double Dragon Reloaded.pak"],
    "psx": ["Crash Bandicoot (USA).pbp", "Final Fantasy VII (USA).pbp"],
    "psp": ["God of War - Chains of Olympus (USA).iso", "Grand Theft Auto - Liberty City Stories (USA).iso"],
    "pspminis": ["Hero of Sparta (USA).pbp", "Zombie Tycoon (USA).pbp"],
    "intellivision": ["Astrosmash (USA).int", "Burgertime (USA).int"],
    "colecovision": ["Donkey Kong (USA).col", "Zaxxon (USA).col"],
    "tic-80": ["8 Bit Panda.tic", "Secret Agent.tic"],
    "vectrex": ["Mine Storm (World).vec", "Scramble (World).vec"],
    "msx": ["Metal Gear (Japan).rom", "Penguin Adventure (Japan).rom"],
    "msx2": ["Space Manbow (Japan).rom", "Metal Gear 2 - Solid Snake (Japan).rom"],
    "zx81": ["3D Monster Maze (1981).p", "Mazogs (1981).p"],
    "zxspectrum": ["Manic Miner (1983)(Bug-Byte).tzx", "Jet Set Willy (1984)(Software Projects).tzx"],
    "x1": ["Hydlide (Japan).2d", "Thexder (Japan).2d"],
    "x68000": ["Akumajou Dracula (Japan).dim", "Gradius (Japan).dim"],
    "c16": ["Commando (1986)(Elite).t64", "Kikstart (1985)(Mastertronic).t64"],
    "c64": ["Impossible Mission (1984)(Epyx).d64", "Maniac Mansion (1987)(Lucasfilm).d64"],
    "c128": ["Ultima V (1988)(Origin).d64", "Bard's Tale III, The (1988)(Interplay).d64"],
    "vic20": ["Gorf (1982)(Commodore).t64", "Omega Race (1982)(Commodore).t64"],
    "pc-9800": ["Policenauts (Japan).d98", "Touhou Reiiden (Japan).d98"],
    "pcfx": ["Battle Heat (Japan).chd", "Zenki (Japan).chd"],
    "pc": ["Commander Keen.exe", "Prince of Persia.exe"],
    "supervision": ["Crystball (World).sv", "Pacboy & Mouse (World).sv"],
    "prboom": ["doom.wad", "doom2.wad"],
    "ecwolf": ["wolf3d.wl6", "spear.sod"],
    "pico8": ["celeste.p8", "jelpi.p8"],
    "solarus": ["zsdx.solarus", "zelda-roth-se.solarus"],
    "uzebox": ["Megatris.uze", "Arkanoid.uze"],
    "fmtmarty": ["After Burner III.cmd", "Raiden Densetsu.cmd"],
    "pgm2": ["orleg2.zip", "kov2nl.zip"],
    "phillips-cdi": ["Hotel Mario (Europe).chd", "Burn Cycle (Europe).chd"],
    "freej2me": ["Asphalt Urban GT.jar", "Prince of Persia - Harem Adventures.jar"],
    "gmloader": ["AM2R.apk", "Spelunky.apk"],
}
# goodluckOS folder (the last of ENTRY_DIRECTORIES) -> two file names
FULL = {
    "psx": ["Crash Bandicoot (USA).chd", "Final Fantasy VII (USA).chd"],
    "gbc": FACTORY["gbc"],
    "snes": FACTORY["snes"],
    "gba": FACTORY["gba"],
    "nes": FACTORY["nes"],
    "dos": FACTORY["pc"],
    "psp": FACTORY["psp"],
    "genesis": FACTORY["genesis"],
    "sms": FACTORY["mastersystem"],
    "gg": FACTORY["gamegear"],
    "segacd": FACTORY["segacd"],
    "doom": FACTORY["prboom"],
    "nds": FACTORY["nds"],
}


def es_systems():
    t = open(ES, encoding="utf-8", errors="replace").read()
    out = {}
    for b in re.findall(r"<system>(.*?)</system>", t, re.S):
        g = lambda k: (re.search(rf"<{k}>(.*?)</{k}>", b, re.S) or [None, ""])[1].strip()  # noqa: E731
        out[g("name")] = (g("path").replace("/storage/roms/", "", 1), g("extension").lower().split())
    return out


def puppy_systems():
    out = {}
    for f in PUPPY:
        for b in open(f, encoding="utf-8").read().split("[")[1:]:
            if b.startswith("ARCHIVE]"):
                d = dict(re.findall(r"^(\w+)=(.*)$", b, re.M))
                folder = d["ENTRY_DIRECTORIES"].split(";")[-1].rsplit("/", 1)[-1]
                out[folder] = ["." + e for e in d["ENTRY_EXTENSIONS"].lower().split(";") if e]
    return out


def write(base, folder, names, exts, label):
    for n in names:
        ext = "." + n.rsplit(".", 1)[-1].lower()
        assert ext in exts, f"{label}: {n} has {ext}, the system reads only {' '.join(exts)}"
        p = os.path.join(base, "roms", folder, n)
        os.makedirs(os.path.dirname(p), exist_ok=True)
        open(p, "w", encoding="utf-8").write(f"KoukiOS fake ROM for testing the menu (not a game): {n}\n")


if __name__ == "__main__":
    es, pup = es_systems(), puppy_systems()
    games_es = sorted(set(es) - NOT_GAMES)
    missing = [s for s in games_es if s not in FACTORY] + [f for f in pup if f not in FULL]
    extra = [s for s in FACTORY if s not in es] + [f for f in FULL if f not in pup]
    assert not missing and not extra, f"missing: {missing}; unknown: {extra}"
    if os.path.isdir(OUT):
        old = os.path.join(os.environ.get("TEMP", PROJ), "roms_falsas_old")
        shutil.rmtree(old, ignore_errors=True)
        shutil.move(OUT, old)  # the previous set is kept outside the project, not deleted
        print("previous set moved to", old)
    for s in games_es:
        write(os.path.join(OUT, "fabrica"), es[s][0], FACTORY[s], es[s][1], s)
    for f in sorted(pup):
        write(os.path.join(OUT, "koukios-completo"), f, FULL[f], pup[f], f)
    open(os.path.join(OUT, "LEIA-ME.txt"), "w", encoding="utf-8").write(
        "ROMs FALSAS para testar o menu do KoukiOS: 2 jogos famosos por console, em TODOS os consoles dos dois sistemas.\n"
        "Nomes no padrão No-Intro/Redump (arcade: nome do MAME/FBNeo), para as capas serem achadas pelo nome.\n\n"
        f"fabrica/roms            {len(games_es)} consoles do sistema de fábrica (EmuELEC). Copie a pasta 'roms' para a\n"
        "                        partição ROMS do cartão (junte com a que já existe).\n"
        f"koukios-completo/roms   {len(pup)} consoles do KoukiOS completo (goodluckOS). Copie a pasta 'roms' para a\n"
        "                        partição HOME do cartão (KOUKIOS).\n\n"
        "Depois, no Studio, aba 3, Gerar labels (com internet) para baixar as capas pelos nomes.\n"
        "Os arquivos são texto: o carrossel, as capas, as mídias 3D/planas e a navegação funcionam,\n"
        "mas o emulador não abre esses jogos (ele mostra erro e volta ao KoukiOS).\n"
        "Gerado por KoukiOS/frontend/tools/make_fake_roms.py.\n")
    n1 = sum(len(fs) for _r, _d, fs in os.walk(os.path.join(OUT, "fabrica")))
    n2 = sum(len(fs) for _r, _d, fs in os.walk(os.path.join(OUT, "koukios-completo")))
    print(f"fabrica: {len(games_es)} consoles, {n1} files; koukios-completo: {len(pup)} consoles, {n2} files")
    sys.exit(0)
