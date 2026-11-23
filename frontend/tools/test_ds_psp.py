"""DS and PSP launch test on the PC (full KoukiOS / goodluckOS path). Run in KoukiOS/frontend after `sh build.sh desktop`:
    python -I tools/test_ds_psp.py

For each scenario it builds a fake goodluckOS root (system apps.puppy from the extracted image, KoukiOS's own
apps.puppy and ds.sh), starts the real carousel on the DS or PSP platform, presses A and lets KoukiOS write the exact
launch script it writes on the device (KOUKI_DRY_LAUNCH). Then it runs that script with stand-in emulators that record
their arguments, and checks game.log: the checks, the command, ONE argument with the full ROM path, the exit code.
Scenarios: goodluckOS 0.0.1 (no DS in the system), goodluckOS main (DS block with "dseperate" and roms/doom),
main with dsperate installed. ROMs on the internal card and on TF-2 (/media/external).
Output: %TEMP%/kouki_ds_psp_test/<scenario>/... and PASS/FAIL lines; exit 1 on any FAIL.
"""
import os
import re
import shutil
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
FRONT = os.path.dirname(HERE)
KOUKI = os.path.dirname(FRONT)
PROJ = os.path.dirname(KOUKI)
EXE = os.path.join(FRONT, "build", "kouki.exe")
import tempfile
# a folder without spaces: the device paths (/home/player/...) have none, and apps.puppy's COMMAND is not quoted
OUT = os.path.join(tempfile.gettempdir(), "kouki_ds_psp_test")
SYS_PUPPY = os.path.join(PROJ, "goodluck_base_a33_panel2", "extraido", "rootfs", "usr", "share", "puppy", "apps.puppy")
BASH = shutil.which("bash") or r"C:\Program Files\Git\bin\bash.exe"
MAIN_DS_BLOCK = """
[ARCHIVE]
NAME=Nintendo DS
Description=Nintendo DS
ENTRY_DIRECTORIES=/home/player/roms/doom;/media/external/roms/nds
ENTRY_EXTENSIONS=nds
ENTRY_ICONS_DIRECTORIES=/home/player/roms/doom/icons;/media/external/roms/nds/icons
DEFAULT_ICON=/usr/share/icons/nds.png
COMMAND=dseperate %s
"""
STUB = """#!/bin/sh
# stand-in for {name}: records how it was called, as the real one would be
echo "STUB {name}: $# args"
for a in "$@"; do echo "  arg: $a"; done
for a in "$@"; do case "$a" in *.nds|*.iso) [ -f "$a" ] && echo "  rom exists: yes" || echo "  rom exists: NO";; esac; done
exit 0
"""
ROMS = {"home/player/roms/nds/Mario Kart DS.nds": "nds", "media/external/roms/nds/Pokemon HeartGold PT BR.nds": "nds",
        "media/external/roms/psp/God of War - Chains of Olympus (USA).iso": "psp"}


def make_root(name, main_ds, with_dsperate, koukios_bin=False):
    root = os.path.join(OUT, name)
    shutil.rmtree(root, ignore_errors=True)
    os.makedirs(os.path.join(root, "usr", "share", "puppy"))
    puppy = open(SYS_PUPPY, encoding="utf-8").read() + (MAIN_DS_BLOCK if main_ds else "")
    open(os.path.join(root, "usr", "share", "puppy", "apps.puppy"), "w", encoding="utf-8", newline="\n").write(puppy)
    home = os.path.join(root, "home", "player")
    k = os.path.join(home, "koukios")
    os.makedirs(k)
    shutil.copy(os.path.join(KOUKI, "installer", "goodluck", "apps.puppy"), home)
    shutil.copy(os.path.join(KOUKI, "installer", "goodluck", "ds.sh"), k)
    shutil.copy(os.path.join(KOUKI, "installer", "goodluck", "port.sh"), k)
    shutil.copytree(os.path.join(FRONT, "assets"), os.path.join(k, "assets"))
    os.makedirs(os.path.join(k, "cores"))
    open(os.path.join(k, "cores", "desmume2015_libretro.so"), "wb").write(b"\x7fELF stand-in")
    open(os.path.join(k, "config.txt"), "w").write("log 2\n")
    for rel in ROMS:
        p = os.path.join(root, rel)
        os.makedirs(os.path.dirname(p), exist_ok=True)
        open(p, "wb").write(b"\0" * 512)
    stubs = os.path.join(root, "stubs")
    os.makedirs(stubs)
    for prog in ["retroarch"] + (["dsperate"] if with_dsperate else []):
        open(os.path.join(stubs, prog), "w", newline="\n").write(STUB.format(name=prog))
    if koukios_bin:  # KoukiOS's own DSperate (koukios/bin), not on the PATH
        os.makedirs(os.path.join(k, "bin"))
        open(os.path.join(k, "bin", "dsperate"), "w", newline="\n").write(STUB.format(name="dsperate"))
    return root


# an emulator that saves on SIGTERM, like RetroArch: it takes 1 s to write the save, and a SECOND SIGTERM makes it exit
# at once without saving (RetroArch's own handler does exit(1) on the second signal)
SAVER = """#!/bin/sh
echo "{name} running" >"$SAVEDIR/started"
n=0
trap 'n=$((n+1)); [ $n -ge 2 ] && exit 1; stop=1' TERM
while [ -z "$stop" ]; do sleep 0.1; done
sleep 1
echo saved >"$SAVEDIR/{name}.sav"
exit 0
"""
# appd's stop-application, then what appd does when the game's main process ends: SIGTERM to every process of the game
# at once, wait for the main process, then SIGKILL whatever is left (cg_stop)
APPCTL_STOP = r"""#!/bin/bash
# a parent that only waits for the script (as a su that forwards signals would), in the game's group too
bash -c 'trap ":" TERM; bash "$1"; exit $?' su "$1" & MAIN=$!
for i in $(seq 100); do [ -f "$SAVEDIR/started" ] && break; sleep 0.1; done
sleep 0.3
PIDS=$(ps -e | awk -v r=$MAIN 'NR>1{par[$1]=$2} END{k[r]=1; c=1; while(c){c=0; for(p in par) if(!(p in k) && (par[p] in k)){k[p]=1; c=1}} for(p in k) print p}')
echo "$PIDS" >"$KOUKI_CGPROCS"
T0=$(date +%s%N)
kill -TERM $PIDS 2>/dev/null
wait $MAIN
echo $(( ($(date +%s%N) - T0) / 1000000 )) >"$SAVEDIR/stop_ms"
kill -KILL $PIDS 2>/dev/null
exit 0
"""


def launch(root, system, label, stop=None):
    k = os.path.join(root, "home", "player", "koukios")
    open(os.path.join(k, "state.txt"), "w").write(f"{system} 0\n")
    script = os.path.join(root, f"launch_{label}.sh")
    if os.path.exists(script):
        os.remove(script)
    r = subprocess.run([EXE, "--root", root, "--data", k, "--screenshot", os.path.join(root, f"{label}.png"), "--frame", "120",
                        "--keys", "10:A"], env=dict(os.environ, KOUKI_DRY_LAUNCH=script), capture_output=True, text=True,
                       encoding="utf-8", errors="replace", timeout=60)
    log = r.stderr
    if not os.path.exists(script):
        return None, log
    # the device paths become the fake root's (the script itself is untouched otherwise)
    body = open(script, encoding="utf-8").read().replace("/home/player", root.replace("\\", "/") + "/home/player")
    body = body.replace("/media/", root.replace("\\", "/") + "/media/")
    run = os.path.join(root, f"run_{label}.sh")
    open(run, "w", encoding="utf-8", newline="\n").write(body)
    ds = os.path.join(k, "ds.sh")
    open(ds, "w", encoding="utf-8", newline="\n").write(open(os.path.join(KOUKI, "installer", "goodluck", "ds.sh"), encoding="utf-8").read()
                                                        .replace("K=/home/player/koukios", "K='" + k.replace("\\", "/") + "'"))
    gl = os.path.join(k, "game.log")
    if os.path.exists(gl):
        os.remove(gl)
    env = dict(os.environ, PATH=os.path.join(root, "stubs") + os.pathsep + os.environ["PATH"])
    if stop:  # stopped as SELECT+START stops it on the device (appd), saves land in the folder `stop`
        drive = os.path.join(root, "appctl_stop.sh")
        open(drive, "w", newline="\n").write(APPCTL_STOP)
        subprocess.run([BASH, drive, run], env=dict(env, SAVEDIR=stop.replace("\\", "/"), KOUKI_CGPROCS=os.path.join(root, "cgprocs").replace("\\", "/")), timeout=60)
    else:
        subprocess.run([BASH, run], env=env, timeout=60)
    return open(gl, encoding="utf-8").read() if os.path.exists(gl) else "", log


def check(name, cond, detail=""):
    print(f"{'PASS' if cond else 'FAIL'} {name}{(' — ' + detail) if detail and not cond else ''}")
    return cond


if __name__ == "__main__":
    shutil.rmtree(OUT, ignore_errors=True)
    os.makedirs(OUT)
    ok = True
    for scen, main_ds, dsp, kbin in (("glos-0.0.1", False, False, False), ("glos-main", True, False, False),
                                     ("glos-main+dsperate", True, True, False), ("glos-0.0.1+koukios-dsperate", False, False, True)):
        root = make_root(scen, main_ds, dsp, kbin)
        dsp = dsp or kbin
        for system, label, expect_prog in (("nds", "ds", "dsperate" if dsp else "retroarch"), ("psp", "psp", "retroarch")):
            gl, log = launch(root, system, label)
            open(os.path.join(root, f"{label}_kouki.log"), "w", encoding="utf-8").write(log)
            open(os.path.join(root, f"{label}_game.log"), "w", encoding="utf-8").write(gl or "")
            t = f"{scen} {label}"
            ok &= check(f"{t}: platform found and A launched", gl is not None, "no launch script written; see " + label + "_kouki.log")
            if gl is None:
                continue
            ok &= check(f"{t}: script runs the command (not only the header)", f"STUB {expect_prog}" in gl, gl[-400:])
            ok &= check(f"{t}: ROM arrives as ONE argument and exists", "rom exists: yes" in gl and
                        (" 1 args" in gl if expect_prog == "dsperate" else True), gl[-400:])
            ok &= check(f"{t}: checks logged (program, ls -l)", "check:" in gl and ("-rw" in gl or "-r-" in gl), gl[:400])
            ok &= check(f"{t}: exit code and time logged", "exited: 0 after" in gl, gl[-200:])
            if label == "ds":
                ok &= check(f"{t}: KoukiOS's DS entry used (not the broken dseperate)", "dseperate" not in gl, gl[:300])
                ok &= check(f"{t}: {'dsperate' if dsp else 'desmume2015 fallback'} chosen", ("run: " in gl and "dsperate" in gl.split("run: ", 1)[1].split("\n", 1)[0]) if dsp
                            else ("desmume2015_libretro.so" in gl and "run: retroarch" in gl), gl[:600])
            else:
                ok &= check(f"{t}: PPSSPP core command", "-L /usr/lib/libretro/ppsspp_libretro.so" in gl, gl[:400])
    # the device's failure, reproduced: DSperate runs 5 s, prints, then dies of SIGBUS. ds.sh must log the samples taken
    # while it ran, the end of its output, exit 135 and the signal's name, and still return to the carousel
    root = make_root("crash-sigbus", False, False, True)
    k = os.path.join(root, "home", "player", "koukios")
    open(os.path.join(k, "bin", "dsperate"), "w", newline="\n").write(
        '#!/bin/sh\necho "dsperate stand-in: running $1"\nsleep 5\necho "last line before the crash"\nkill -BUS $$\n')
    open(os.path.join(k, "dsperate_args"), "w").write("--interp\n")
    gl, log = launch(root, "nds", "ds")
    open(os.path.join(root, "ds_game.log"), "w", encoding="utf-8").write(gl or "")
    t = "crash-sigbus ds"
    ok &= check(f"{t}: exit 135 = SIGBUS named", gl is not None and re.search(r"DS exited: 1[0-9][0-9] = signal [0-9]+ SIGBUS", gl) is not None, (gl or "")[-500:])
    ok &= check(f"{t}: samples while it ran (memory/temperature every 2 s)", gl is not None and
                len(re.findall(r"^sample [0-9]+s .*VmRSS", gl, re.M)) >= 2, (gl or "")[-700:])
    ok &= check(f"{t}: end of the emulator's output kept", gl is not None and "last line before the crash" in gl, (gl or "")[-500:])
    ok &= check(f"{t}: dsperate_args passed (--interp)", gl is not None and "--interp" in gl.split("run: ", 1)[-1].split("\n", 1)[0])
    ok &= check(f"{t}: memory before/after logged", gl is not None and "before: MemTotal" in gl and "after: MemTotal" in gl)
    ok &= check(f"{t}: launch script still ends (back to the carousel)", gl is not None and re.search(r"^exited: 1[0-9][0-9] after", gl, re.M) is not None)  # SIGBUS is 7 on ARM Linux (135), 10 on Windows (138)
    # Settings > System > DS emulator: safe DSperate, DraStic (the user's copy), and DraStic chosen but not on the card
    for scen, emu, files, expect in (("emu-safe", 1, ["bin/dsperate-safe"], "STUB dsperate-safe"),
                                     ("emu-drastic", 2, ["drastic/drastic"], "STUB drastic"),
                                     ("emu-drastic-missing", 2, [], "STUB dsperate")):
        root = make_root(scen, False, False, True)
        k = os.path.join(root, "home", "player", "koukios")
        open(os.path.join(k, "config.txt"), "w").write(f"log 2\nds_emu {emu}\n")
        for rel in files:
            os.makedirs(os.path.dirname(os.path.join(k, rel)), exist_ok=True)
            open(os.path.join(k, rel), "w", newline="\n").write(STUB.format(name=os.path.basename(rel)))
        gl, log = launch(root, "nds", "ds")
        open(os.path.join(root, "ds_game.log"), "w", encoding="utf-8").write(gl or "")
        ok &= check(f"{scen}: ds_emu {emu} runs {expect[5:]}", gl is not None and expect + ":" in gl and "rom exists: yes" in gl, (gl or "")[-500:])
        if not files:
            ok &= check(f"{scen}: the fallback is logged", gl is not None and "is not on the card, using DSperate" in gl, (gl or "")[:500])
    # SELECT+START on the device = appd's stop-application: the save must be written before anything is killed, for every
    # way a game runs (RetroArch: GBA, PSP...; DS: DSperate safe/fast, DraStic, the desmume2015 fallback)
    for scen, system, emu, rel, name in (("stop-retroarch", "psp", None, None, "retroarch"),
                                         ("stop-dsperate-safe", "nds", 1, "bin/dsperate-safe", "dsperate-safe"),
                                         ("stop-dsperate-fast", "nds", 0, "bin/dsperate", "dsperate"),
                                         ("stop-drastic", "nds", 2, "drastic/drastic", "drastic"),
                                         ("stop-desmume", "nds", None, None, "retroarch")):
        root = make_root(scen, False, False, False)
        k = os.path.join(root, "home", "player", "koukios")
        open(os.path.join(k, "config.txt"), "w").write("log 1\n" + (f"ds_emu {emu}\n" if emu is not None else ""))
        if rel:
            os.makedirs(os.path.dirname(os.path.join(k, rel)), exist_ok=True)
            open(os.path.join(k, rel), "w", newline="\n").write(SAVER.format(name=name))
        else:
            open(os.path.join(root, "stubs", "retroarch"), "w", newline="\n").write(SAVER.format(name=name))
        saves = os.path.join(root, "saves")
        os.makedirs(saves)
        gl, log = launch(root, system, "stop", stop=saves)
        open(os.path.join(root, "stop_game.log"), "w", encoding="utf-8").write(gl or "")
        ok &= check(f"{scen}: SELECT+START (appd stop) keeps the save", os.path.exists(os.path.join(saves, name + ".sav")),
                    "the emulator was killed before it saved; " + (gl or "")[-400:])
        ms = int(open(os.path.join(saves, "stop_ms")).read()) if os.path.exists(os.path.join(saves, "stop_ms")) else 99999
        ok &= check(f"{scen}: back to the launcher right after the save ({ms} ms, the stand-in saves in 1 s)", ms < 4000)
    # Ports: Puppy's CATEGORY=Ports entries are a platform; a port's script runs its game (a LOVE runtime) in the
    # foreground and dies at once on SIGTERM: the game must still get the time to save. A non-port entry is left out
    root = make_root("stop-port", False, False, False)
    apps = os.path.join(root, "home", "player", ".local", "share", "applications")
    port = os.path.join(root, "home", "player", "ports", "gambit")
    os.makedirs(apps), os.makedirs(port)
    open(os.path.join(port, "love"), "w", newline="\n").write(SAVER.format(name="love"))
    open(os.path.join(port, "run.sh"), "w", newline="\n").write('#!/bin/sh\nhere=$(dirname "$0")\nsh "$here/love" game.love\necho "run.sh after love"\n')
    rs = port.replace("\\", "/") + "/run.sh"
    open(os.path.join(apps, "gambit.puppy"), "w", newline="\n").write(f"[ENTRY]\nCATEGORY=Ports\nNAME=GAMBIT 21\nCOMMAND=sh {rs}\n")
    open(os.path.join(apps, "aaa.puppy"), "w", newline="\n").write("[ENTRY]\nCATEGORY=Tools\nNAME=AAA Tool\nCOMMAND=echo NOT-A-PORT\n")
    saves = os.path.join(root, "saves")
    os.makedirs(saves)
    gl, log = launch(root, "ports", "stop", stop=saves)
    open(os.path.join(root, "stop_game.log"), "w", encoding="utf-8").write(gl or "")
    ok &= check("ports: platform found, the port launched (not the Tools entry)", gl is not None and "port.sh: sh " in gl and "NOT-A-PORT" not in gl, (gl or "")[-400:] + (log or "")[-300:])
    ok &= check("stop-port: SELECT+START keeps the LOVE game's save", os.path.exists(os.path.join(saves, "love.sav")), (gl or "")[-400:])
    ms = int(open(os.path.join(saves, "stop_ms")).read()) if os.path.exists(os.path.join(saves, "stop_ms")) else 99999
    ok &= check(f"stop-port: back to the launcher right after the save ({ms} ms)", ms < 4000)
    ok &= check("stop: the stop is logged", "stop: SELECT+START, the game saved and closed" in (gl or ""), (gl or "")[-300:])
    print("ALL PASS" if ok else "FAILURES")
    sys.exit(0 if ok else 1)
