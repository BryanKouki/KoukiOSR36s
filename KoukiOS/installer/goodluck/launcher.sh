#!/bin/sh
# KoukiOS launcher. appd (/usr/local/bin/appctl) runs this file as user player and reopens it when a game ends.
# Opens the classic menu (Puppy) when the user asks for it (START, Apps, B held at power-on: the carousel exits
# with 0), with the DISABLED file (or the older DESLIGAR), without the carousel, or after 3 failures in a row.
# The log lives on the KOUKIOS partition (the PC reads it). Do not use /dev/shm/application: that folder belongs to
# root (755) and player cannot create files there; a failing redirect makes sh skip the whole command.
K=/home/player/koukios
LOG=$K/koukios.log
( : >>"$LOG" ) 2>/dev/null || LOG=/dev/null
MSG=$LOG # the launcher's own lines; the carousel filters its output itself (Settings > Log, applies immediately)
grep -q "^log 0" "$K/config.txt" 2>/dev/null && MSG=/dev/null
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
exec /usr/bin/puppy
