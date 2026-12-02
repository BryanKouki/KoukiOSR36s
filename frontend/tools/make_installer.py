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
VERSION = "0.2.2" + ("-debug" if os.environ.get("KOUKI_DEBUG") else "")  # sh build.sh installer / KOUKI_DEBUG=1 ...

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


def copy_licenses(k):
    """koukios/licenses: the license texts and THIRD_PARTY_NOTICES.md (Settings > About points there)."""
    kouki = os.path.dirname(INST)
    shutil.copytree(os.path.join(kouki, "licenses"), os.path.join(k, "licenses"))
    shutil.copy(os.path.join(kouki, "THIRD_PARTY_NOTICES.md"), os.path.join(k, "licenses"))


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
    copy_licenses(k)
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
    copy_licenses(gk)
    for origin, dest_ in (("launcher.sh", os.path.join(G, ".local", "launcher.sh")), ("apps.puppy", os.path.join(G, "apps.puppy")),
                            ("ds.sh", os.path.join(gk, "ds.sh")), ("power.sh", os.path.join(gk, "power.sh")), ("v.sh", os.path.join(gk, "v.sh")),
                            ("port.sh", os.path.join(gk, "port.sh"))):
        data = open(os.path.join(INST, "goodluck", origin), "rb").read().replace(b"\r\n", b"\n")
        open(dest_, "wb").write(data)
    # ports that come with KoukiOS (installer/goodluck/home: the HOME's own paths, as Puppy keeps ports): GAMBIT 21
    home_extra = os.path.join(INST, "goodluck", "home")
    for r, _d, fs in os.walk(home_extra):
        for f in fs:
            src = os.path.join(r, f)
            dst = os.path.join(G, os.path.relpath(src, home_extra))
            os.makedirs(os.path.dirname(dst), exist_ok=True)
            data = open(src, "rb").read()
            if f.endswith((".sh", ".puppy", ".txt")):
                data = data.replace(b"\r\n", b"\n")
            open(dst, "wb").write(data)
    open(os.path.join(gk, "volume"), "w", newline="\n").write("50\n")  # 50% at install; v.sh keeps the user's level from then on
    # DS: desmume2015 core built by system/ds/build_desmume.py + options for the A33 (the Studio does not overwrite the user's)
    core = os.path.join(os.path.dirname(INST), "system", "ds", "build", "desmume2015_libretro.so")
    if os.path.exists(core):
        os.makedirs(os.path.join(gk, "cores"), exist_ok=True)
        shutil.copy(core, os.path.join(gk, "cores"))
    else:
        print("WARNING: no DS core (run KoukiOS/system/ds/build_desmume.py); the Nintendo DS system will not open games")
    # DS, first choice: DSperate built by system/ds/build_dsperate.py, with SELECT as its hotkey modifier (the R36S has
    # no Guide button: without dsperate.ini a DS game could not be quit). bin/dsperate = the GCC build (NEON + JIT,
    # Settings > System > DS emulator "fast", the default); bin/dsperate-safe = the clang build without NEON kernels
    build = os.path.join(os.path.dirname(INST), "system", "ds", "build")
    dsp = os.path.join(build, "dsperate-gcc")
    if os.path.exists(dsp):
        os.makedirs(os.path.join(gk, "bin"), exist_ok=True)
        shutil.copy(dsp, os.path.join(gk, "bin", "dsperate"))
        if os.path.exists(os.path.join(build, "dsperate")):
            shutil.copy(os.path.join(build, "dsperate"), os.path.join(gk, "bin", "dsperate-safe"))
        ini = os.path.join(G, ".config", "dsperate")
        os.makedirs(ini, exist_ok=True)
        data = open(os.path.join(INST, "goodluck", "dsperate.ini"), "rb").read().replace(b"\r\n", b"\n")
        open(os.path.join(ini, "dsperate.ini"), "wb").write(data)
    else:
        print("WARNING: no DSperate (run KoukiOS/system/ds/build_dsperate.py); DS falls back to desmume2015")
    # ours, loaded into the user's own DraStic by ds.sh (colours fix, screen views)
    hook = os.path.join(build, "libkouki_drastic.so")
    if os.path.exists(hook):
        os.makedirs(os.path.join(gk, "bin"), exist_ok=True)
        shutil.copy(hook, os.path.join(gk, "bin"))
    else:
        print("WARNING: no libkouki_drastic.so (run KoukiOS/system/ds/build_kouki_drastic.py); DraStic keeps its broken colours")
    opt = os.path.join(G, ".config", "retroarch", "config", "DeSmuME 2015")
    os.makedirs(opt, exist_ok=True)
    data = open(os.path.join(INST, "goodluck", "config_ds", "DeSmuME 2015.opt"), "rb").read().replace(b"\r\n", b"\n")
    open(os.path.join(opt, "DeSmuME 2015.opt"), "wb").write(data)
    print(f"goodluckOS installer in {G}")
    total = sum(os.path.getsize(os.path.join(r, f)) for r, _d, fs in os.walk(OUTPUT) for f in fs)
    print(f"installer in {OUTPUT} ({total // 1024} KB)")
