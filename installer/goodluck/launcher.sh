#!/bin/sh
# KoukiOS launcher. appd (/usr/local/bin/appctl) runs this file as user player and reopens it when a game ends.
# Opens the classic menu (Puppy) when the user asks for it (START, Power > Classic menu, B held at power-on: the
# carousel exits with 0), with the DISABLED file (or the older DESLIGAR), without the carousel, or after 3 failures
# in a row. Settings > System > "Start with: Puppy" opens Puppy at power-on; Puppy's "KoukiOS" entry comes back.
# The log lives on the KOUKIOS partition (the PC reads it). Do not use /dev/shm/application: that folder belongs to
# root (755) and player cannot create files there; a failing redirect makes sh skip the whole command.
K=${KOUKI_DIR:-/home/player/koukios} # KOUKI_DIR: tests on the PC
PUPPY=${KOUKI_PUPPY:-/usr/bin/puppy}
RUN=${KOUKI_RUN:-/tmp} # RAM: emptied at every power-on
LOG=$K/koukios.log
( : >>"$LOG" ) 2>/dev/null || LOG=/dev/null
MSG=$LOG # the launcher's own lines; the carousel filters its output itself (Settings > Log, applies immediately)
grep -q "^log 0" "$K/config.txt" 2>/dev/null && MSG=/dev/null
TZ=$(sed -n 's/^tz \(.*\)/\1/p' "$K/config.txt" 2>/dev/null)
[ -n "$TZ" ] && export TZ # Settings > System > Time zone, for the carousel and the games

if [ ! -f "$RUN/kouki_booted" ]; then # once per power-on
    : >"$RUN/kouki_booted"
    # power-on by plugging the charger: the board's U-Boot (the factory one, also on goodluckOS) shows its battery
    # picture and starts the kernel with androidboot.mode=charger, for a system that would then only charge.
    # goodluckOS ignores it and started everything; KoukiOS powers off again (the battery keeps charging while off).
    # The power key starts it as usual. koukios/charge_boot (an empty file) keeps the old behaviour
    CMDLINE=$(cat "${KOUKI_CMDLINE:-/proc/cmdline}" 2>/dev/null)
    echo "=== $(date) boot: $CMDLINE" >>"$MSG"
    case " $CMDLINE " in *" androidboot.mode=charger "*)
        if [ ! -f "$K/charge_boot" ]; then
            echo "launcher: powered on by the charger: powering off again (it keeps charging)" >>"$MSG"
            sync
            ${KOUKI_POWEROFF:-doas /sbin/poweroff}
            exit 0
        fi ;;
    esac
    sh "$K/v.sh" restore 2>/dev/null # our volume (50% after install) over the system's asound.state
    # clock: no battery-backed clock is read at boot, so it starts in 1970. The time saved at the last power-off
    # (or set in Settings) comes back if it is later (fake-hwclock); doas date is allowed by the KoukiOS patch
    saved=$(cat "$K/clock" 2>/dev/null)
    case "$saved" in '' | *[!0-9]*) ;; *)
        [ "$saved" -gt "$(date +%s)" ] && doas date -u -s "$(date -u -d "@$saved" '+%Y-%m-%d %H:%M:%S')" >/dev/null 2>&1 ;;
    esac
    grep -q "^start_with 1" "$K/config.txt" 2>/dev/null && : >"$RUN/kouki_puppy"
fi
if [ -f "$RUN/kouki_puppy" ]; then # the user is in Puppy (its KoukiOS entry removes this file): a game ended there
    echo "=== $(date) launcher: Puppy session (Start with: Puppy, or the classic menu)" >>"$MSG"
    exec "$PUPPY"
fi
if [ -x "$K/kouki" ] && [ ! -f "$K/DISABLED" ] && [ ! -f "$K/DESLIGAR" ]; then
    [ -f "$LOG" ] && [ "$(wc -c <"$LOG")" -gt 262144 ] && mv -f "$LOG" "$LOG.old" # rotates at 256 KB
    for attempt in 1 2 3; do
        echo "=== $(date) launcher (user $(id -un), attempt $attempt)" >>"$MSG"
        "$K/kouki" --data "$K" >>"$LOG" 2>&1
        rc=$?
        echo "kouki exited: $rc" >>"$MSG"
        [ "$rc" = 0 ] && break # the user asked for the classic menu
        sleep 1                # error or hang (3 = watchdog): try again
    done
else
    echo "=== $(date) no executable $K/kouki or DISABLED present: classic menu" >>"$MSG"
fi
: >"$RUN/kouki_puppy" # games started from Puppy come back to Puppy
exec "$PUPPY"
