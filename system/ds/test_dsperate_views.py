"""PC test of KoukiOS's DSperate views (build_dsperate.py KOUKI_PATCHES): applies the patches to copies, compiles the
patched layout.cpp for the PC with a small main and checks where place() puts the screens.

Usage: python KoukiOS/system/ds/test_dsperate_views.py <DSperate clone folder>
"""
import os
import re
import subprocess
import sys
import tempfile

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_dsperate as b  # noqa: E402

MAIN = r"""
#include "frontend/video/layout.h"
#include <cstdio>
using namespace ds::frontend;
static int fails;
static void check(bool c, const char* m) { std::printf("%s %s\n", c ? "PASS" : "FAIL", m); fails += !c; }
static bool is(const View& v, int s, int x, int y, int w, int h, bool direct, bool shown) {
  return v.screen == s && v.rect.x == x && v.rect.y == y && v.rect.w == w && v.rect.h == h && v.direct == direct && v.shown == shown;
}
int main() {
  Layout l; View o[SCREENS]; Mode m;
  check(parse_mode("vh_c1", m) && std::string(mode_name(m)) == "vh_c1", "names: vh_c1 parses and prints back");
  check(parse_mode("dominant_h", m) && m == Mode::DominantH, "DSperate's own names unchanged");
  l.mode = Mode::Kouki_v1; place(l, 640, 480, o);
  check(is(o[0], 0, 160, 0, 320, 240, true, true) && is(o[1], 1, 160, 240, 320, 240, true, true), "v1 at 640x480: top 160,0 320x240, bottom 160,240");
  l.primary = 1; place(l, 640, 480, o);
  check(o[0].screen == 1 && o[1].screen == 0, "swap: the bottom screen takes the first slot");
  l.primary = 0; l.mode = Mode::Kouki_vh_s0; place(l, 640, 480, o);
  check(is(o[0], 0, 0, 0, 480, 360, true, true) && is(o[1], 1, 480, 360, 160, 120, true, true), "vh_s0: large top, small bottom in the corner");
  l.mode = Mode::Kouki_vh_t0; place(l, 640, 480, o);
  check(is(o[0], 0, 0, 0, 640, 480, true, true) && is(o[1], 1, 0, 0, 160, 120, false, true), "vh_t0: top fills, bottom an inset over it (pip_alpha)");
  l.mode = Mode::Kouki_s0; place(l, 640, 480, o);
  check(is(o[0], 0, 64, 48, 512, 384, true, true) && !o[1].shown, "s0: top alone 2x, the other hidden");
  l.mode = Mode::Kouki_h1; place(l, 1280, 960, o);
  check(is(o[0], 0, 0, 240, 640, 480, true, true) && is(o[1], 1, 640, 240, 640, 480, true, true), "h1 at 1280x960: scaled 2x");
  l.mode = Mode::Kouki_v0; place(l, 854, 480, o);
  check(is(o[0], 0, 299, 48, 256, 192, true, true), "v0 at 854x480: centred, 4:3 kept");
  int w, h; natural_size(l, 1.0, w, h);
  check(w == 640 && h == 480, "natural size at scale 1: 640x480");
  l.mode = Mode::Vertical; place(l, 640, 480, o);
  check(is(o[0], 0, 160, 0, 320, 240, true, true), "DSperate's vertical unchanged");
  std::printf(fails ? "FAILED: %d\n" : "ALL PASS\n", fails);
  return fails != 0;
}
"""


def main():
    src = os.path.join(os.path.abspath(sys.argv[1]), "src")
    tmp = tempfile.mkdtemp()
    for rel, subs in b.KOUKI_PATCHES.items():
        t = open(os.path.join(src, rel), encoding="utf-8").read()
        for a, r in subs:
            t, n = re.subn(a, r, t)
            assert n == 1, f"{rel}: {a} -> {n} matches"
        os.makedirs(os.path.dirname(os.path.join(tmp, rel)), exist_ok=True)
        open(os.path.join(tmp, rel), "w", encoding="utf-8", newline="\n").write(t)
    open(os.path.join(tmp, "main.cpp"), "w").write(MAIN)
    exe = os.path.join(tmp, "views.exe")
    subprocess.run([b.ZIG, "c++", "-std=c++17", "-O1", "-I", tmp, "-I", src, "-o", exe, os.path.join(tmp, "main.cpp"),
                    os.path.join(tmp, "frontend", "video", "layout.cpp")], check=True)
    sys.exit(subprocess.run([exe]).returncode)


if __name__ == "__main__":
    main()
