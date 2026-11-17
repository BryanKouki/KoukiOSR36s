"""Downloads the build toolchain into <root>/ferramentas (Windows): zig (builds for PC and device) and SDL2 MinGW.

Usage: python frontend/tools/fetch_tools.py [root]   (default: the folder above frontend/)
"""
import hashlib
import os
import sys
import urllib.request
import zipfile

ZIG = ("https://ziglang.org/download/0.17.1/zig-x86_64-windows-0.17.1.zip",
       "b03f477a1943673e02aca0f570e8030dffd536ce1f45cbc4d3326ec31159562e")
SDL = ("https://github.com/libsdl-org/SDL/releases/download/release-2.32.10/SDL2-devel-2.32.10-mingw.zip", None)

if __name__ == "__main__":
    root = sys.argv[1] if len(sys.argv) > 1 else os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
    dest = os.path.join(root, "ferramentas")
    os.makedirs(dest, exist_ok=True)
    for url, sha in (ZIG, SDL):
        fname = os.path.join(dest, url.rsplit("/", 1)[1])
        print("baixando", url)
        urllib.request.urlretrieve(url, fname)
        if sha:
            h = hashlib.sha256(open(fname, "rb").read()).hexdigest()
            if h != sha:
                os.remove(fname)
                sys.exit(f"SHA-256 does not match for {fname}")
        zipfile.ZipFile(fname).extractall(dest)
        os.remove(fname)
    print("tools in", dest)
