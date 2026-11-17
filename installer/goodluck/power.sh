#!/bin/sh
# Short tap on the power button. Called as root by triggerhappy (/etc/triggerhappy/triggers.d/power.conf,
# replaced by the KoukiOS patch when the card is written). With the carousel open it shows the power menu;
# during a game it keeps the original behaviour (screen off/on). Holding the button still powers off in hardware.
P=$(pidof kouki)
if [ -n "$P" ]; then
    kill -USR1 $P
else
    exec /usr/local/bin/toggle-screen.sh
fi
