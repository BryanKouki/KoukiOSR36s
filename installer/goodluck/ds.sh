#!/bin/sh
# Nintendo DS for KoukiOS and Puppy ([ARCHIVE] block of apps.puppy), logged in koukios/game.log (KOUKIOS partition).
# Settings > Display > Log:  Off = nothing.  Basic = what ran and how it ended (+ the emulator's last lines if it failed).
# Complete = everything AS IT HAPPENS (the emulator's output, memory/temperature every 2 s): a run cut short by a crash,
# a kill or a power-off still leaves what happened up to that moment. Order:
# Settings > System > DS emulator (config.txt "ds_emu"):
#   0 DSperate fast: koukios/bin/dsperate (beebono/DSperate GPL-3.0, GCC + NEON + JIT, system/ds/build_dsperate.py --gcc)
#   1 DSperate safe (the default): koukios/bin/dsperate-safe (no NEON kernels, no auto-vectorization)
#   2 DraStic: koukios/drastic/drastic, copied by KoukiOS Manager from YOUR factory image (proprietary: never shipped by us)
#     + bin/libkouki_drastic.so (ours): colours fix and screen views, R2 / SELECT+R2 view, R3 swap, SELECT+R3 background
#   DSperate: FN+START quits, FN+X opens its menu, FN+R1/L1 save/load, FN+R2 fast, R2 next layout, L2 swaps the screens (~/.config/dsperate/dsperate.ini)
# The chosen one missing: the fast DSperate, then the system's dsperate (goodluckOS main), then RetroArch + desmume2015.
# Optional koukios/dsperate_args: extra options for one comparison (e.g. --interp, --frameskip 1).
K=/home/player/koukios
LOG=$K/game.log
LEVEL=$(sed -n 's/^log \([0-2]\).*/\1/p' "$K/config.txt" 2>/dev/null)
[ -z "$LEVEL" ] && LEVEL=1
( : >>"$LOG" ) 2>/dev/null || LEVEL=0
[ "$LEVEL" = 0 ] && LOG=/dev/null
CORE="$K/cores/desmume2015_libretro.so"
ROM="$*" # Puppy may pass %s unquoted: the words of a name with spaces are joined back
OUT=/tmp/kouki_ds_out.txt
T0=$(date +%s)
EMU=$(sed -n 's/^ds_emu \([0-2]\).*/\1/p' "$K/config.txt" 2>/dev/null)
[ -z "$EMU" ] && EMU=1 # not chosen yet: DSperate safe, the default
DSP=""
DRASTIC=""
case "$EMU" in
    1) [ -f "$K/bin/dsperate-safe" ] && DSP="$K/bin/dsperate-safe" ;;
    2) [ -f "$K/drastic/drastic" ] && DRASTIC="$K/drastic" ;;
esac
[ -n "$EMU" ] && [ "$EMU" != 0 ] && [ -z "$DSP$DRASTIC" ] && echo "ds.sh: the chosen DS emulator ($EMU) is not on the card, using DSperate" >>"$LOG"
[ -z "$DSP$DRASTIC" ] && [ -f "$K/bin/dsperate" ] && DSP="$K/bin/dsperate"
[ -z "$DSP$DRASTIC" ] && DSP=$(command -v dsperate 2>/dev/null)
EXTRA=$(cat "$K/dsperate_args" 2>/dev/null)
PID=""

temp() { for z in /sys/class/thermal/thermal_zone*/temp; do [ -r "$z" ] && printf '%s ' "$(( $(cat "$z") / 1000 ))C"; done; }
mem() { grep -E '^(MemTotal|MemAvailable|Shmem|SwapTotal|SwapFree):' /proc/meminfo | tr -s ' ' | tr '\n' ' '; }
# SELECT+START (appd's stop-application) sends SIGTERM to every process of the game at once and kills what is left
# when the launch script ends: the emulator saves while it exits, so this script waits for it instead of leaving.
# The signal is only logged: the emulator already got it, and a second one makes it quit without saving
trap 'echo "ds.sh: stop requested after $(( $(date +%s) - T0 )) s, waiting for the emulator to save and exit" >>"$LOG"' TERM HUP INT

echo "=== $(date) DS: $ROM" >>"$LOG"
if [ "$LEVEL" = 2 ]; then
    {
        ls -l "$ROM" 2>&1
        echo "check: dsperate -> ${DSP:-missing}; retroarch -> $(command -v retroarch || echo missing)"
        echo "before: $(mem)"
        echo "before: temp $(temp)| swap: $(tail -n +2 /proc/swaps 2>/dev/null | tr -s ' ' | tr '\n' ';')zram: $(ls /sys/block 2>/dev/null | grep -c zram)"
        echo "before: alignment trap: $( (cat /proc/cpu/alignment 2>/dev/null || echo n/a) | tr '\n' ' ')"
        echo "before: cpu governor $(cat /sys/devices/system/cpu/cpu0/cpufreq/scaling_governor 2>/dev/null) $(( $(cat /sys/devices/system/cpu/cpu0/cpufreq/scaling_cur_freq 2>/dev/null || echo 0) / 1000 )) MHz"
    } >>"$LOG"
fi

if [ -n "$DRASTIC" ]; then # its own folder: config, saves and cheats live there (as on the factory system)
    # DraStic was built for the factory system's SDL (2.0.9, Mali fbdev); here it runs on SDL 2.32 / KMSDRM. Optional
    # koukios/drastic_env: VAR=value lines exported only for it (e.g. SDL_RENDER_DRIVER=software), to try a fix
    # on the device without reinstalling; they are logged with the run.
    if [ -f "$K/drastic_env" ]; then
        while IFS= read -r line; do
            case "$line" in '' | '#'*) ;; *=*) export "${line%%=*}=${line#*=}"; echo "drastic env: $line" >>"$LOG" ;; esac
        done <"$K/drastic_env"
    fi
    # its drastic.cfg comes from the factory system, whose gamepad numbers A as button 0 and B as button 1; here A is 1 and
    # B is 0 (RetroArch's ga36-mb-gamepad.cfg), so A/B were swapped in games and in DraStic's menu. Swapped once: the
    # factory value (A = 1024) is the mark, so a file already fixed, or remapped by the user, is left alone
    CFG="$DRASTIC/config/drastic.cfg"
    if grep -q '^controls_a\[CONTROL_INDEX_A\] = 1024' "$CFG" 2>/dev/null; then
        sed -i -e '/^controls_[ab]\[/{s/= 1024$/= KOUKI_B1/;s/= 1025$/= 1024/;s/= KOUKI_B1$/= 1025/}' "$CFG" &&
            echo "ds.sh: DraStic's A/B mapped to this gamepad (drastic.cfg)" >>"$LOG"
    fi
    # bin/libkouki_drastic.so (system/ds/kouki_drastic.c), loaded into DraStic: right colours (no stripes) and Advanced
    # Drastic's 15 screen views on our backgrounds. In game: R2 next view, SELECT+R2 previous, R3 swaps the screens,
    # SELECT+R3 background; kept in koukios/drastic_view. The views start from DraStic's vertical mode.
    if [ -f "$K/bin/libkouki_drastic.so" ]; then
        export LD_PRELOAD="$K/bin/libkouki_drastic.so" KOUKI_DS_VIEW="$K/drastic_view"
        # a koukios/drastic_dump folder: the 300th frame is saved there once (DraStic's rows + the panel), to diagnose
        [ -d "$K/drastic_dump" ] && export KOUKI_DS_DUMP="$K/drastic_dump"
        sed -i 's/^screen_orientation = .*/screen_orientation = 0/' "$CFG" 2>/dev/null
        echo "ds.sh: DraStic with libkouki_drastic.so ($(tr '\n' ' ' 2>/dev/null <"$K/drastic_view"))${KOUKI_DS_DUMP:+, frame dump on}" >>"$LOG"
    fi
    echo "ds.sh: alignment: $( (cat /proc/cpu/alignment 2>/dev/null || echo n/a) | tr '\n' ' ')" >>"$LOG"
    echo "run: $DRASTIC/drastic \"$ROM\"" >>"$LOG"
    cd "$DRASTIC" || exit 1
    DEST=$OUT
    [ "$LEVEL" = 2 ] && DEST=$LOG # Complete: its output straight to the card
    if [ -x ./drastic ]; then ./drastic "$ROM" >>"$DEST" 2>&1; else /lib/ld-linux-armhf.so.3 ./drastic "$ROM" >>"$DEST" 2>&1; fi
    rc=$?
    [ "$rc" != 0 ] && [ "$LEVEL" = 1 ] && { echo "--- drastic output (last 40 lines):"; tail -n 40 "$OUT"; } >>"$LOG"
elif [ -n "$DSP" ]; then
    # FN is DSperate's hotkey modifier (padhotkeys.modifier = guide): goodluckOS's mapping (/etc/profile.d/sdl_controller.sh)
    # gives guide to SELECT (b8) and FN (b10) to nothing, so DSperate gets the same mapping with guide on FN
    export SDL_GAMECONTROLLERCONFIG="1900c621474133362d4d422047616d00,GA36-MB Gamepad,dpleft:b15,rightx:a2,dpright:b16,rightshoulder:b5,dpdown:b14,righty:a3,leftshoulder:b4,y:b3,x:b2,b:b0,a:b1,dpup:b13,back:b8,leftstick:b11,start:b9,lefty:a1,guide:b10,lefttrigger:b6,righttrigger:b7,rightstick:b12,leftx:a0,platform:Linux"
    if [ "$LEVEL" = 2 ]; then
        {
            ls -l "$DSP" 2>&1
            [ -x /lib/ld-linux-armhf.so.3 ] && /lib/ld-linux-armhf.so.3 --list "$DSP" 2>&1 | grep -i "not found" # empty = all found
        } >>"$LOG"
        DEST=$LOG # Complete: the emulator's output goes straight to the card
    else
        DEST=$OUT # Basic: kept in RAM, written only if it fails
    fi
    echo "run: $DSP $EXTRA \"$ROM\"" >>"$LOG"
    if [ -x "$DSP" ]; then "$DSP" $EXTRA "$ROM" >>"$DEST" 2>&1 &
    else /lib/ld-linux-armhf.so.3 "$DSP" $EXTRA "$ROM" >>"$DEST" 2>&1 & fi # FAT without exec bit: through the loader
    PID=$!
    SPID=""
    if [ "$LEVEL" = 2 ]; then # every 2 s: the emulator's memory (RSS, peak RSS, peak virtual), free memory, temperature, clock
        while kill -0 "$PID" 2>/dev/null; do
            echo "sample $(( $(date +%s) - T0 ))s $(grep -E '^(VmRSS|VmHWM|VmPeak):' "/proc/$PID/status" 2>/dev/null | tr -s ' \t' ' ' | tr '\n' ' ')$(grep MemAvailable /proc/meminfo | tr -s ' ') temp $(temp)cpu $(( $(cat /sys/devices/system/cpu/cpu0/cpufreq/scaling_cur_freq 2>/dev/null || echo 0) / 1000 ))MHz" >>"$LOG"
            sleep 2
        done &
        SPID=$!
    fi
    wait "$PID"
    rc=$?
    while kill -0 "$PID" 2>/dev/null; do wait "$PID"; rc=$?; done # woken by the stop: the emulator is still saving
    [ -n "$SPID" ] && kill "$SPID" 2>/dev/null
    if [ "$LEVEL" = 1 ] && [ "$rc" != 0 ]; then
        echo "--- dsperate output (last 40 lines):" >>"$LOG"
        tail -n 40 "$OUT" >>"$LOG"
    fi
else
    echo "run: retroarch -L \"$CORE\" \"$ROM\"" >>"$LOG"
    if [ "$LEVEL" = 2 ]; then retroarch --verbose -L "$CORE" "$ROM" >>"$LOG" 2>&1; else retroarch -L "$CORE" "$ROM" >/dev/null 2>&1; fi
    rc=$?
fi
sig=""
if [ "$rc" -gt 128 ]; then
    sig=$(kill -l $((rc - 128)) 2>/dev/null)
    case "$sig" in "") case $((rc - 128)) in 6) sig=ABRT ;; 7) sig=BUS ;; 9) sig=KILL ;; 11) sig=SEGV ;; 15) sig=TERM ;; esac ;; esac
    sig=" = signal $((rc - 128)) SIG$sig"
fi
if [ "$LEVEL" = 2 ]; then
    {
        echo "after: $(mem)"
        echo "after: temp $(temp)"
        dmesg 2>/dev/null | grep -iE "oom|killed process|alignment|bus error|segfault" | tail -n 5
    } >>"$LOG"
fi
echo "DS exited: $rc$sig after $(( $(date +%s) - T0 )) s" >>"$LOG"
rm -f "$OUT"
sync
exit $rc
