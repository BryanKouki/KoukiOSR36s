#!/bin/bash
# KoukiOS: volume keys with a real zero.
# The firmware's udt_events.sh computes scaled = (vol*43+50)/100 + 20: at volume 0 the amplifier stays at level 20
# and a faint sound still comes out. Here we run a copy in /tmp with only that formula changed (0 -> 0).
# The vendor script is not copied: it is read from the system on every boot. If the pattern does not exist
# (another firmware), the copy is identical to the original.
. /etc/profile
ORIG=/usr/bin/udt_events.sh
COPY=/tmp/koukios_udt_events.sh
sed 's|scaled=$(( (STEPVOL \* 43 + 50) / 100 + 20 ))|if [ "$STEPVOL" -le 0 ]; then scaled=0; else scaled=$(( (STEPVOL * 43 + 50) / 100 + 20 )); fi|' "$ORIG" > "$COPY" || exec "$ORIG"
# boot starts with the saved volume: if it is 0, mute now
[ "$(get_ee_setting audio.volume)" = "0" ] && amixer -q cset name='speaker volume control' 0
exec /bin/bash "$COPY"
