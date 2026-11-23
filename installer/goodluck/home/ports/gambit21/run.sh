#!/bin/sh
# GAMBIT 21 launcher (goodluckOS / GA36). Uses its own LOVE runtime if present,
# otherwise borrows the runtime of another LOVE port in ports/ (runuts, balatro...).
here=$(dirname "$(readlink -f "$0")")
log="$here/run.log"
bin=""; libs=""
for d in "$here" "$here"/../*/; do
  d=${d%/}
  for n in love-11.5 love; do
    [ -f "$d/$n" ] && [ -z "$bin" ] && bin="$d/$n"
  done
  [ -d "$d/lib" ] && [ -z "$libs" ] && ls "$d"/lib/libluajit* >/dev/null 2>&1 && libs="$d/lib"
done
if [ -z "$bin" ]; then
  bin=$(find "$here/.." /usr/bin /usr/local/bin /opt -maxdepth 3 -type f \( -name love-11.5 -o -name love \) 2>/dev/null | head -1)
fi
if [ -z "$bin" ] || [ -z "$libs" ]; then
  { echo "run.sh v3: no LOVE runtime found. binary='$bin' libs='$libs'"
    find "$here/.." -maxdepth 2 -name 'love*' 2>/dev/null
    for d in "$here"/../*/; do echo "== $d"; ls "$d" 2>&1 | head -20; done; } > "$log"
  exit 1
fi
# make the port self-contained: copy the borrowed runtime into our own folder once
if [ "$(dirname "$bin")" != "$here" ] && [ ! -f "$here/love-11.5" ]; then
  if cp "$bin" "$here/love-11.5" 2>/dev/null && cp -r "$libs" "$here/lib" 2>/dev/null; then
    chmod +x "$here/love-11.5" 2>/dev/null
    bin="$here/love-11.5"; libs="$here/lib"
  else
    rm -rf "$here/love-11.5" "$here/lib"
  fi
fi
rt=$(dirname "$bin")
export LD_LIBRARY_PATH="$libs${LD_LIBRARY_PATH:+:$LD_LIBRARY_PATH}"
export SDL_VIDEODRIVER=kmsdrm
export LOVE_GRAPHICS_USE_OPENGLES=1
export SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS=1
echo "runtime: $rt" > "$log"
[ -x "$bin" ] || chmod +x "$bin" >> "$log" 2>&1
"$bin" "$here/gambit21.love" "$@" >> "$log" 2>&1
rc=$?
if [ $rc -eq 126 ] || [ $rc -eq 127 ]; then
  # exec not allowed on this mount: run through the dynamic loader, or from a temp copy
  ldr=$(ls /lib/ld-linux-armhf.so.3 /lib/ld-linux*.so.* 2>/dev/null | head -1)
  echo "direct exec failed (rc=$rc), trying loader: $ldr" >> "$log"
  if [ -n "$ldr" ]; then
    "$ldr" "$bin" "$here/gambit21.love" "$@" >> "$log" 2>&1
    rc=$?
  fi
  if [ $rc -eq 126 ] || [ $rc -eq 127 ]; then
    tmp=/tmp/gambit21-love
    mkdir -p "$tmp" && cp "$bin" "$tmp/love" && chmod +x "$tmp/love"
    echo "trying temp copy" >> "$log"
    "$tmp/love" "$here/gambit21.love" "$@" >> "$log" 2>&1
    rc=$?
  fi
fi
echo "exit code: $rc" >> "$log"
exit $rc
