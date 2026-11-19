"""Builds libkouki_drastic.so (kouki_drastic.c: DraStic's colours fix and screen views) for the R36S, after its PC test.

Usage: python KoukiOS/system/ds/build_kouki_drastic.py   ->  KoukiOS/system/ds/build/libkouki_drastic.so
"""
import os
import subprocess
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(HERE)))
ZIG = os.environ.get("ZIG") or os.path.join(ROOT, "ferramentas", "zig-x86_64-windows-0.17.1", "zig.exe")


def main():
    tmp = tempfile.mkdtemp()
    test = os.path.join(tmp, "kouki_drastic_test.exe")
    subprocess.run([ZIG, "cc", "-O1", "-Wall", "-Wextra", "-Werror", "-o", test, os.path.join(HERE, "kouki_drastic_test.c")], check=True)
    if subprocess.run([test], cwd=tmp).returncode:
        sys.exit("kouki_drastic_test failed: the library was not built")
    out = os.path.join(HERE, "build", "libkouki_drastic.so")
    os.makedirs(os.path.dirname(out), exist_ok=True)
    # glibc 2.36 symbols: what goodluckOS has (DSperate needs 2.38 and runs); SDL is DraStic's own, found with dlsym
    subprocess.run([ZIG, "cc", "-target", "arm-linux-gnueabihf.2.36", "-mcpu=cortex_a7", "-O2", "-shared", "-fPIC", "-s",
                    "-Wall", "-Werror", "-o", out, os.path.join(HERE, "kouki_drastic.c"), "-ldl"], check=True)
    print(f"{out} ({os.path.getsize(out) // 1024} KB)")


if __name__ == "__main__":
    main()
