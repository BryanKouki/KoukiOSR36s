"""Builds KoukiOS/installer/card/: what is copied to the root of the card's ROMS partition.

Installs through EmuELEC's official mechanism: at boot, /storage/roms/backup/ee_backup_config.tar.gz is extracted
into / (emuelec_autostart.sh -> emuelec-utils ee_backup restore) and then renamed. The tar only CREATES a systemd
drop-in (no existing file is changed):
  /storage/.config/system.d/emustation.service.d/koukios.conf  ->  runs koukios.sh before ES.
Uninstall: the tar in koukios/uninstall/ replaces that drop-in with an empty one (no effect).
"""
import io
import os
import shutil
import tarfile

HERE = os.path.dirname(os.path.abspath(__file__))
FRONT = os.path.dirname(HERE)
INST = os.path.join(os.path.dirname(FRONT), "installer")
OUTPUT = os.path.join(INST, "card")
DROPIN = "storage/.config/system.d/emustation.service.d/koukios.conf"
VERSION = "0.1.0"

CONF_ACTIVE = """# KoukiOS: carousel before EmulationStation. The '-' makes ES open even if KoukiOS fails.
[Service]
TimeoutStartSec=infinity
ExecStartPre=-/bin/bash /storage/roms/koukios/koukios.sh
"""
CONF_EMPTY = "# KoukiOS uninstalled: this drop-in does nothing.\n"
DROPIN_VOL = "storage/.config/system.d/udt-hotkeys.service.d/koukios.conf"
# volume keys: the wrapper fixes volume 0; without the KoukiOS folder, the firmware's original runs again
CONF_VOL = """# KoukiOS: volume 0 is real silence (see koukios/volume.sh).
[Service]
ExecStart=
ExecStart=/bin/bash -c 'if [ -f /storage/roms/koukios/volume.sh ]; then exec /bin/bash /storage/roms/koukios/volume.sh; else exec /usr/bin/udt_events.sh; fi'
"""


def tar_with(tar_path, files):
    os.makedirs(os.path.dirname(tar_path), exist_ok=True)
    with tarfile.open(tar_path, "w:gz", format=tarfile.GNU_FORMAT) as t:
        for d in ["storage/.config/system.d"] + sorted({os.path.dirname(c) for c in files}):
            info = tarfile.TarInfo(d)
            info.type, info.mode = tarfile.DIRTYPE, 0o755
            t.addfile(info)
        for path_, text_ in files.items():
            data = text_.encode("utf-8")
            info = tarfile.TarInfo(path_)
            info.size, info.mode = len(data), 0o644
            t.addfile(info, io.BytesIO(data))


if __name__ == "__main__":
    shutil.rmtree(OUTPUT, ignore_errors=True)
    k = os.path.join(OUTPUT, "koukios")
    os.makedirs(os.path.join(k, "assets"), exist_ok=True)
    os.makedirs(os.path.join(k, "labels"), exist_ok=True)
    shutil.copy(os.path.join(FRONT, "build", "kouki"), k)
    sh = open(os.path.join(INST, "koukios.sh"), "rb").read().replace(b"\r\n", b"\n")
    open(os.path.join(k, "koukios.sh"), "wb").write(sh)
    shutil.copytree(os.path.join(FRONT, "assets", "meshes"), os.path.join(k, "assets", "meshes"))
    shutil.copytree(os.path.join(FRONT, "assets", "lang"), os.path.join(k, "assets", "lang"))
    shutil.copy(os.path.join(FRONT, "assets", "systems.txt"), os.path.join(k, "assets"))
    for f in ("font.atlas", "font_s.atlas", "icons.atlas"):
        shutil.copy(os.path.join(FRONT, "assets", f), os.path.join(k, "assets"))
    open(os.path.join(k, "VERSAO.txt"), "w", encoding="utf-8").write(VERSION + "\n")
    vol = open(os.path.join(INST, "volume.sh"), "rb").read().replace(b"\r\n", b"\n")
    open(os.path.join(k, "volume.sh"), "wb").write(vol)
    tar_with(os.path.join(OUTPUT, "backup", "ee_backup_config.tar.gz"), {DROPIN: CONF_ACTIVE, DROPIN_VOL: CONF_VOL})
    tar_with(os.path.join(k, "desinstalar", "ee_backup_config.tar.gz"), {DROPIN: CONF_EMPTY, DROPIN_VOL: CONF_EMPTY})
    # full KoukiOS (goodluckOS): everything goes to the HOME partition (FAT), which Windows can see
    G = os.path.join(INST, "card_goodluck")
    shutil.rmtree(G, ignore_errors=True)
    gk = os.path.join(G, "koukios")
    os.makedirs(os.path.join(gk, "assets"), exist_ok=True)
    os.makedirs(os.path.join(gk, "labels"), exist_ok=True)
    os.makedirs(os.path.join(G, ".local"), exist_ok=True)
    shutil.copy(os.path.join(FRONT, "build", "kouki-glos"), os.path.join(gk, "kouki"))
    shutil.copytree(os.path.join(FRONT, "assets", "meshes"), os.path.join(gk, "assets", "meshes"))
    shutil.copytree(os.path.join(FRONT, "assets", "lang"), os.path.join(gk, "assets", "lang"))
    for f in ("systems.txt", "font.atlas", "font_s.atlas", "icons.atlas"):
        shutil.copy(os.path.join(FRONT, "assets", f), os.path.join(gk, "assets"))
    shutil.copy(os.path.join(INST, "goodluck", "icon.png"), os.path.join(gk, "assets", "icon.png"))
    open(os.path.join(gk, "VERSAO.txt"), "w", encoding="utf-8").write(VERSION + "\n")
    for origin, dest_ in (("launcher.sh", os.path.join(G, ".local", "launcher.sh")), ("apps.puppy", os.path.join(G, "apps.puppy")),
                            ("ds.sh", os.path.join(gk, "ds.sh")), ("power.sh", os.path.join(gk, "power.sh"))):
        data = open(os.path.join(INST, "goodluck", origin), "rb").read().replace(b"\r\n", b"\n")
        open(dest_, "wb").write(data)
    # DS: desmume2015 core built by system/ds/build_desmume.py + options for the A33 (the Studio does not overwrite the user's)
    core = os.path.join(os.path.dirname(INST), "system", "ds", "build", "desmume2015_libretro.so")
    if os.path.exists(core):
        os.makedirs(os.path.join(gk, "cores"), exist_ok=True)
        shutil.copy(core, os.path.join(gk, "cores"))
    else:
        print("WARNING: no DS core (run KoukiOS/system/ds/build_desmume.py); the Nintendo DS system will not open games")
    opt = os.path.join(G, ".config", "retroarch", "config", "DeSmuME 2015")
    os.makedirs(opt, exist_ok=True)
    data = open(os.path.join(INST, "goodluck", "config_ds", "DeSmuME 2015.opt"), "rb").read().replace(b"\r\n", b"\n")
    open(os.path.join(opt, "DeSmuME 2015.opt"), "wb").write(data)
    print(f"goodluckOS installer in {G}")
    total = sum(os.path.getsize(os.path.join(r, f)) for r, _d, fs in os.walk(OUTPUT) for f in fs)
    print(f"installer in {OUTPUT} ({total // 1024} KB)")
