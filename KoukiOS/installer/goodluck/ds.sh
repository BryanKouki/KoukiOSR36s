#!/bin/sh
# Nintendo DS for KoukiOS and Puppy ([ARCHIVE] block of apps.puppy), logged in koukios/game.log (KOUKIOS partition).
# Settings > Display > Log:  Off = nothing.  Basic = what ran and how it ended (+ the emulator's last lines if it failed).
# Complete = everything AS IT HAPPENS (the emulator's output, memory/temperature every 2 s): a run cut short by a crash,
# a kill or a power-off still leaves what happened up to that moment. Order:
# Settings > System > DS emulator (config.txt "ds_emu"):
#   0 DSperate fast: koukios/bin/dsperate (beebono/DSperate GPL-3.0, GCC + NEON + JIT, system/ds/build_dsperate.py --gcc)
#   1 DSperate safe: koukios/bin/dsperate-safe (no NEON kernels, no auto-vectorization: if the fast one crashes)
#   2 DraStic: koukios/drastic/drastic, copied by KoukiOS Studio from YOUR factory image (proprietary: never shipped by us)
#   DSperate: SELECT+START quits, SELECT+X opens its menu, R2 next layout, L2 swaps the screens (~/.config/dsperate/dsperate.ini)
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
trap 'echo "ds.sh: stopped by a signal after $(( $(date +%s) - T0 )) s (emulator pid ${PID:-none})" >>"$LOG"; [ -n "$PID" ] && kill "$PID" 2>/dev/null; sync; exit 143' TERM HUP INT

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
    echo "run: $DRASTIC/drastic \"$ROM\"" >>"$LOG"
    cd "$DRASTIC" || exit 1
    DEST=$OUT
    [ "$LEVEL" = 2 ] && DEST=$LOG # Complete: its output straight to the card
    if [ -x ./drastic ]; then ./drastic "$ROM" >>"$DEST" 2>&1; else /lib/ld-linux-armhf.so.3 ./drastic "$ROM" >>"$DEST" 2>&1; fi
    rc=$?
    [ "$rc" != 0 ] && [ "$LEVEL" = 1 ] && { echo "--- drastic output (last 40 lines):"; tail -n 40 "$OUT"; } >>"$LOG"
elif [ -n "$DSP" ]; then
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
