#!/bin/sh
# Volume for KoukiOS (full system). triggerhappy runs it as root on the volume keys, in place of goodluckOS's
# volstep.sh (the KoukiOS patch changes /etc/triggerhappy/triggers.d/volume.conf when the card is written);
# launcher.sh runs it at boot and the carousel's Settings > Audio slider too.
#   v.sh up | down   5% steps        v.sh set N   N% (0-100)        v.sh restore   the saved level (50% if none)
# The amp is fed from the 'Headphone' output. At 0% the DAC is muted AND the amp ('Speaker Switch') is turned off:
# a muted DAC alone still lets the amp hiss. Coming back, the amp goes on first and the DAC unmutes after it (no pop).
# The level is kept in koukios/volume: S40alsa restores the system's own asound.state at boot, then this puts ours back.
K=${KOUKI_DIR:-/home/player/koukios} # KOUKI_DIR: tests on the PC
F=$K/volume
cur=$(amixer -c 0 sget Headphone 2>/dev/null | grep -m1 -oE '[0-9]+%' | tr -d %)
amixer -c 0 sget Headphone 2>/dev/null | grep -q '\[off\]' && cur=0
[ -z "$cur" ] && cur=50
case "$1" in
    up) new=$((cur + 5)) ;;
    down) new=$((cur - 5)) ;;
    set) new=$2 ;;
    restore) new=$(cat "$F" 2>/dev/null); [ -z "$new" ] && new=50 ;;
    *) echo "usage: v.sh up|down|set N|restore" >&2; exit 1 ;;
esac
case "$new" in '' | *[!0-9-]*) new=50 ;; esac
[ "$new" -gt 100 ] && new=100
[ "$new" -lt 0 ] && new=0
S=$K/.speaker # amp state before muting, so "headphones" mode (amp off) survives; on the card: root and player both write it
if [ "$new" -eq 0 ]; then
    amixer -q -c 0 sset Headphone 0% mute
    [ -f "$S" ] || amixer -c 0 cget name='Speaker Switch' 2>/dev/null | grep -o ': values=[a-z]*' | cut -d= -f2 >"$S"
    amixer -q -c 0 cset name='Speaker Switch' off 2>/dev/null # always: at boot asound.state may have turned it on
else
    if [ -f "$S" ]; then
        [ "$(cat "$S")" = off ] || { amixer -q -c 0 cset name='Speaker Switch' on 2>/dev/null; sleep 0.05; }
        rm -f "$S"
    fi
    amixer -q -c 0 sset Headphone "${new}%" unmute
fi
[ "$1" = restore ] || { [ "$(cat "$F" 2>/dev/null)" = "$new" ] || echo "$new" >"$F"; } # written only when it changes
