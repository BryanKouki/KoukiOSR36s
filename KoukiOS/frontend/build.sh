#!/bin/sh
# KoukiOS frontend build (no make on Windows). Usage: sh build.sh desktop|device|goodluck|check|installer|fixture|shot [args]
set -e
cd "$(dirname "$0")"
# Root with ferramentas/ (zig, SDL2) and original/extraido/p7-system (device libs, extracted from YOUR image).
# In the working project it is two levels up; in the repository, one. KOUKI_RAIZ forces another place.
RAIZ=${KOUKI_RAIZ:-..}
[ -z "$KOUKI_RAIZ" ] && [ -d ../../ferramentas ] && RAIZ=../..
ZIG=${ZIG:-"$RAIZ/ferramentas/zig-x86_64-windows-0.17.1/zig.exe"}
SDL=${SDL:-"$RAIZ/ferramentas/SDL2-2.32.10/x86_64-w64-mingw32"}
SYSROOT=${SYSROOT:-"$RAIZ/original/extraido/p7-system"}
SRC="src/main.c src/gl.c src/png.c src/library.c src/ui.c src/menu.c src/sound.c src/saves.c src/device.c src/lang.c src/view.c"
WARN="-std=c11 -Wall -Wextra -Werror -Wno-unused-parameter"
# public build by default (Log Basic, FPS hidden); KOUKI_DEBUG=1 sh build.sh installer = the test build (Log Complete, FPS on).
# The PC build is always the debug one (captures and benches read the log and the FPS line)
[ -n "$KOUKI_DEBUG" ] && WARN="$WARN -DKOUKI_DEBUG"
mkdir -p build

desktop() {
    "$ZIG" cc -target x86_64-windows-gnu -O2 $WARN -DKOUKI_DEBUG -DKOUKI_DESKTOP -DSDL_MAIN_HANDLED -I"$SDL/include/SDL2" $SRC \
        "$SDL/lib/libSDL2.dll.a" -o build/kouki.exe
    cp -u "$SDL/bin/SDL2.dll" build/
    echo "build/kouki.exe ok"
}

device() {
    # ARMv7 hard-float, the device's exact glibc 2.36; links against the real p7 libs (SDL 2.0.9, libMali).
    # An SDL/GL function missing on the device becomes a link error here.
    mkdir -p build/sysroot
    cp -u "$SYSROOT/usr/lib/libSDL2-2.0.so.0.9.0" build/sysroot/libSDL2.so
    cp -u "$SYSROOT/usr/lib/libMali.so" build/sysroot/libGLESv2.so
    "$ZIG" cc -target arm-linux-gnueabihf.2.36 -mcpu=cortex_a7 -O2 $WARN \
        -ffunction-sections -fdata-sections -Wl,--gc-sections -s \
        -Iinclude-linux -I"$SDL/include/SDL2" $SRC \
        -Lbuild/sysroot -lSDL2 -lGLESv2 -lm -o build/kouki
    echo "build/kouki ok ($(wc -c < build/kouki) bytes)"
}

goodluck() {
    # Full KoukiOS: goodluckOS base (Buildroot, glibc 2.44, SDL2 2.32 with KMSDRM, Mesa/Lima). Links against the libs of the
    # extracted image; their dependencies (drm, gbm, udev...) only exist on the device.
    GL_ROOT=${GL_ROOT:-"$RAIZ/goodluck_base_a33_panel2/extraido/rootfs"}
    mkdir -p build/sysroot-glos
    cp -u "$GL_ROOT/usr/lib/libSDL2-2.0.so.0.3200.10" build/sysroot-glos/libSDL2.so
    cp -u "$GL_ROOT/usr/lib/libGLESv2.so.2.0.0" build/sysroot-glos/libGLESv2.so
    "$ZIG" cc -target arm-linux-gnueabihf.2.36 -mcpu=cortex_a7 -O2 $WARN         -ffunction-sections -fdata-sections -Wl,--gc-sections -Wl,--allow-shlib-undefined -s         -I"$SDL/include/SDL2" $SRC -Lbuild/sysroot-glos -lSDL2 -lGLESv2 -lm -o build/kouki-glos
    echo "build/kouki-glos ok ($(wc -c < build/kouki-glos) bytes)"
}

check() { # size budgets (DECISIONS.md)
    device
    t=$(wc -c < build/kouki)
    [ "$t" -le 512000 ] || { echo "FAIL: binary $t > 500 KB"; exit 1; }
    total=0
    for m in assets/meshes/*.mesh assets/*.atlas; do
        [ -f "$m" ] || continue
        s=$(wc -c < "$m")
        case "$m" in *.mesh) [ "$s" -le 49152 ] || { echo "FAIL: $m $s > 48 KB (load_media buffer)"; exit 1; } ;; esac
        total=$((total + s))
    done
    [ "$total" -le 327680 ] || { echo "FAIL: base assets $total > 320 KB"; exit 1; } # meshes faithful to Cartouche (QEM 0.25 px) + 3 atlases
    echo "check ok: binary $t bytes, base assets $total bytes"
}

installer() { # builds KoukiOS/installer/card (factory system) and card_goodluck (full KoukiOS)
    check
    goodluck
    python -I tools/make_installer.py
}

fixture() { # fake /storage with the real configs + test games; runs the carousel on it
    desktop
    python -I tools/fixture.py
    python -I tools/pack_labels.py build/fixture/roms build/fixture/roms/koukios/labels
    ./build/kouki.exe --root build/fixture --data build/fixture/roms/koukios "$@"
}

shot() { # sh build.sh shot out.png N "keys"
    desktop
    ./build/kouki.exe --screenshot "${1:-build/saida.png}" --frame "${2:-30}" --keys "${3:-}"
}

"$@"
