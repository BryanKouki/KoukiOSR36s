#!/bin/bash
# KoukiOS: runs before EmulationStation (drop-in emustation.service.d/koukios.conf).
# ALWAYS exits 0: ES opens normally after it. Holding B at start = straight to ES.
# Turn off without uninstalling: create a DISABLED file in this folder (from the PC). DESLIGAR (older name) also works.
D=/storage/roms/koukios
LOG="$D/koukios.log"
[ -f "$D/DISABLED" ] || [ -f "$D/DESLIGAR" ] && exit 0
[ -f "$D/kouki" ] || exit 0

# FAT32 keeps no execute permission: run from /tmp
cp "$D/kouki" /tmp/kouki && chmod +x /tmp/kouki || exit 0
export SDL_VIDEODRIVER=mali
export HOME=/storage

echo "=== $(date) boot" > "$LOG"
free -m >> "$LOG" 2>&1
while true; do
    rm -f /tmp/kouki_launch.sh
    /tmp/kouki --data "$D" >> "$LOG" 2>&1
    rc=$?
    echo "kouki exited: $rc" >> "$LOG"
    # 10 = launch the chosen game and come back to the carousel; anything else (0, error, crash) = ES
    if [ "$rc" != 10 ] || [ ! -f /tmp/kouki_launch.sh ]; then
        break
    fi
    cat /tmp/kouki_launch.sh >> "$LOG"
    bash /tmp/kouki_launch.sh > /tmp/kouki_game.log 2>&1
    echo "game exited: $?" >> "$LOG"
done
rm -f /tmp/kouki /tmp/kouki_launch.sh
sync
exit 0
