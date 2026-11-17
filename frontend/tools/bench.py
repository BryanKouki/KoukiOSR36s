"""Per-stage frame time on the PC (relative numbers only: the PC GPU is ~50x the Mali-400).

Usage (after tools/captures.py prepared build/fixture): python -I tools/bench.py
Runs the carousel ~7 s per case with log level 2 (glFinish after each stage) and prints the stage line
the program writes to its log every 5 s: "fps .. cpu .. | 3D .. bg .. comp .. covers .. UI .. ms".
On the device the same line lands in koukios/koukios.log (Settings > Display > Log / Debug: Complete).
"""
import os
import re
import subprocess

HERE = os.path.dirname(os.path.abspath(__file__))
FRONT = os.path.dirname(HERE)
FIX = os.path.join(FRONT, "build", "fixture")
DATA = os.path.join(FIX, "roms", "koukios")
EXE = os.path.join(FRONT, "build", "kouki.exe")
OUT = os.path.join(FRONT, "build", "captures")

CASES = [  # name, config lines, keys, env
    ("3D Pixel 4x", "aa 0", "", {}),
    ("3D Pixel 3x", "aa 1", "", {}),
    ("3D Pixel 2x", "aa 2", "", {}),
    ("3D Sharp 1x", "aa 3", "", {}),
    ("3D Smooth SSAA", "aa 4", "", {}),
    ("2D", "aa 1", "", {"KOUKI_2D": "1"}),
    ("3D disc (PSX)", "aa 1", ",".join(f"{10 + 8 * i}:S" for i in range(9)), {}),
    ("Settings open", "aa 1", "10:Y,60:D,110:U,160:D,210:U,260:D,310:U,360:D", {}),
]

if __name__ == "__main__":
    cfg = os.path.join(DATA, "config.txt")
    rows = []
    for name, conf, keys, env in CASES:
        open(cfg, "w").write(f"log 2\n{conf}\n")
        st = os.path.join(DATA, "state.txt")
        if os.path.exists(st):
            os.remove(st)
        r = subprocess.run([EXE, "--root", FIX, "--data", DATA, "--screenshot", os.path.join(OUT, "bench.png"),
                            "--frame", "420", "--keys", keys], env=dict(os.environ, **env), capture_output=True,
                           text=True, encoding="utf-8", errors="replace", timeout=90)
        lines = [l for l in r.stderr.splitlines() if l.startswith("fps ")]
        m = re.search(r"\| 3D ([\d.]+) bg ([\d.]+) comp ([\d.]+) covers ([\d.]+) UI ([\d.]+)", lines[-1]) if lines else None
        rows.append((name, m.groups() if m else ("-",) * 5, r.returncode))
    os.remove(cfg)
    print(f"{'case':16} {'3D':>5} {'bg':>5} {'comp':>5} {'covers':>6} {'UI':>5} {'sum':>6}  rc")
    for name, g, rc in rows:
        tot = sum(float(x) for x in g) if g[0] != "-" else 0
        print(f"{name:16} {g[0]:>5} {g[1]:>5} {g[2]:>5} {g[3]:>6} {g[4]:>5} {tot:6.2f}  {rc}")
