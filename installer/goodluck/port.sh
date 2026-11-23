#!/bin/sh
# Runs a port from KoukiOS's Ports platform: $1 is its Puppy entry (.local/share/applications/<port>.puppy), whose
# COMMAND= line is what Puppy runs. Logged in koukios/game.log by the launch script.
cmd=$(sed -n 's/^COMMAND=//p' "$1" | head -n 1 | tr -d '\r')
[ -n "$cmd" ] || { echo "port.sh: no COMMAND= in $1"; exit 1; }
echo "port.sh: $cmd"
exec sh -c "$cmd"
