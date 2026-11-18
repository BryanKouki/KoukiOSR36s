"""Generates KoukiOS/windows/KoukiOS.exe: builds the card package, embeds it in the exe and compiles (.NET Framework 4.8).

Usage: python KoukiOS/windows/app/build_exe.py   (needs the .NET SDK; the resulting exe runs on any Windows 10/11)
"""
import os
import shutil
import subprocess
import zipfile

APP = os.path.dirname(os.path.abspath(__file__))
KOUKI = os.path.dirname(os.path.dirname(APP))
FRONT = os.path.join(KOUKI, "frontend")

if __name__ == "__main__":
    subprocess.run(["sh", "build.sh", "installer"], cwd=FRONT, check=True)
    # KoukiOS brand over goodluckOS: rebuilt from the reference image when it exists (carries the version in os-release)
    ref = os.path.join(os.path.dirname(KOUKI), "goodluck_base_a33_panel2", "goodluckOS-GA36-MB-A33-Rhododendron.img")
    if os.path.exists(ref):
        subprocess.run(["python", os.path.join(KOUKI, "system", "tools", "brand_koukios.py"), ref], check=True)
    card = os.path.join(KOUKI, "installer", "card")
    z = os.path.join(APP, "resources", "card.zip")
    with zipfile.ZipFile(z, "w", zipfile.ZIP_DEFLATED) as zf:
        for r, _d, fs in os.walk(card):
            for f in fs:
                c = os.path.join(r, f)
                zf.write(c, os.path.relpath(c, card).replace(os.sep, "/"))
        # full KoukiOS (goodluckOS): goes to the HOME partition; in the zip it is under goodluck/
        gl = os.path.join(KOUKI, "installer", "card_goodluck")
        for r, _d, fs in os.walk(gl):
            for f in fs:
                c = os.path.join(r, f)
                zf.write(c, "goodluck/" + os.path.relpath(c, gl).replace(os.sep, "/"))
    # cat of the boot screen (U-Boot)
    shutil.copy(os.path.join(KOUKI, "system", "boot", "bootlogo.bmp"), os.path.join(APP, "resources", "bootlogo.bmp"))
    subprocess.run(["dotnet", "build", "-c", "Release", "-nologo", "-v", "q"], cwd=APP, check=True)
    exe = os.path.join(APP, "bin", "Release", "net48", "KoukiOS.exe")
    shutil.copy(exe, os.path.join(KOUKI, "windows", "KoukiOS.exe"))
    print("KoukiOS.exe:", os.path.getsize(exe) // 1024, "KB")
    # KoukiOS Manager (the new window; same card logic, compiled in from this folder)
    man = os.path.join(os.path.dirname(APP), "manager")
    subprocess.run(["dotnet", "build", "-c", "Release", "-nologo", "-v", "q"], cwd=man, check=True)
    mexe = os.path.join(man, "bin", "Release", "net48", "KoukiOS-Manager.exe")
    shutil.copy(mexe, os.path.join(KOUKI, "windows", "KoukiOS-Manager.exe"))
    print("KoukiOS-Manager.exe:", os.path.getsize(mexe) // 1024, "KB")
