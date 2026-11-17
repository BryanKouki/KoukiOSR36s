#!/bin/sh
# Nintendo DS through Puppy ([ARCHIVE] block of apps.puppy): RetroArch with KoukiOS's desmume2015 core,
# output in koukios/game.log (KOUKIOS partition, the PC reads it) to find the reason if it does not open.
K=/home/player/koukios
LOG=$K/game.log
( : >>"$LOG" ) 2>/dev/null || LOG=/dev/null
grep -q "^log 0" "$K/config.txt" 2>/dev/null && LOG=/dev/null # Settings > Log: Off
echo "=== $(date) DS (Puppy): $*" >>"$LOG"
retroarch --verbose -L "$K/cores/desmume2015_libretro.so" "$@" >>"$LOG" 2>&1
echo "retroarch exited: $?" >>"$LOG"
