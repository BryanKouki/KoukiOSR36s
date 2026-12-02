# Provenance and context

What KoukiOS was built from and tested on: every image, archive, source and tool, with dates (local time, UTC-3),
sizes and SHA-256 where we had the file. Licenses are in `THIRD_PARTY_NOTICES.md`; this file is about **which
exact inputs** were used, so the work can be checked or redone. Nothing listed as "not redistributed" is in this
repository or in the release files.

> **Project status (2026-12-02): the author's R36S was sold.** There is no device left to test on, so there will
> be no further testing or changes. v0.2.2 is the last version. See the end of this file.

## The device

| Item | Value |
|------|-------|
| Handheld | R36S clone, board **GA36-MB V1.2 20260416**, screen **panel 2** |
| SoC | Allwinner **A33** (sun8i): 4x Cortex-A7 ~1.2 GHz, ARMv7 32-bit hard-float. Not an RK3326, whatever the factory system says |
| GPU | Mali-400 MP2 (Utgard): fragment shaders `mediump` only, fill-rate bound |
| Power chip | AXP223; its register 00h after a power-on by the charger read `c5` (bit 0 = started by ACIN/VBUS, bit 7 = ACIN present) |
| Screen | 640x480 (4:3) |
| Cards used | the factory 16 GB card; a 32 GB card for KoukiOS complete (written with v0.2.2 on 2026-12-01) |

## System images (not redistributed)

| File | Size | Date | SHA-256 | What it is / use |
|------|------|------|---------|------------------|
| `goodluckOS-GA36-MB-A33-Rhododendron.img` | 1,073,741,824 B (1 GiB) | 2026-11-16 11:41 | `657b250cabce57f3cb62755fd1aa33e852c32fb79e6691c3d815eaa1acd693a5` | goodluckOS for the GA36-MB A33, panel 2, from goodluckOS's Firmware Builder ([codezombie.github.io/goodluckOS](https://codezombie.github.io/goodluckOS/download.html)). Its `/etc/os-release` says `goodluckOS 0.0.1`; kernel 7.2.9 armhf, BusyBox 1.38.0, RetroArch 1.22.2 (KMS/GL, Mesa lima). **The base of "KoukiOS complete"**: `system/brand/brand.bin` is computed against this exact image (each patched chunk is checked by SHA-256 before writing; another image is refused) |
| `r36s.img` (factory card backup) | 15,634,268,160 B | 2026-11-13 16:51 | `55328f21d53fcd8f56359a2337d418df5774d906a98c9383b284004d22a41324` | The device's own factory system `GA36-UDT-ARKOS-TF-R-20260825` (EmuELEC 4.7-Nexus_devel_20260825, "ArkOS 2.0" on screen, glibc 2.36, SDL2 2.0.9, RetroArch 1.17.0). Used for the "Factory" and "Factory + KoukiOS" cards, for the device analysis (`docs/device.md`) and as the only source of DraStic (copied by the Manager from the user's own image, never shipped) |

The vendor U-Boot is the same in both images; its `sys_config` has `power_start = 0` (script at image offset
`0x1366000`), and the kernel command line never carries a "charge mode": that is why the charger fix of 0.2.2 reads
the power chip instead.

## Sources built into KoukiOS

| What | Where from | Version | Date |
|------|-----------|---------|------|
| goodluckOS repository (reference for the system, `appctl`, Puppy, ports) | [github.com/CodeZombie/goodluckOS](https://github.com/CodeZombie/goodluckOS), source zip of `main` | README says latest release 0.1.0 (2026-10-10) | downloaded 2026-11-19 |
| Cartouche (3D meshes, carousel layout, cover indexes) | Cartouche, the GPL-3.0 Android launcher: source zip `cartouche-main.zip` (47,998,252 B) and the official `cartouche-0.4.1.apk` (reference only) | 0.4.1 | 2026-11-13; zip SHA-256 `9a0502c275e364fc313d46d70f7c4b71f1a2ca731f8951fdc0682576b8f53946` |
| DSperate (DS emulator, built twice: GCC and clang) | [github.com/beebono/DSperate](https://github.com/beebono/DSperate) | commit `0688b41` (2026-11-09) | cloned 2026-11-18 |
| desmume2015 (libretro DS core) | [github.com/libretro/desmume2015](https://github.com/libretro/desmume2015) | commit `422b688` (2026-08-23) | cloned 2026-11 |
| DraStic screen positions (numbers only) | [github.com/trngaje/drastic_layout](https://github.com/trngaje/drastic_layout) `bg/640x480/layout.json` (Advanced Drastic) | — | 2026-11 |
| GAMBIT 21 (bundled port) | `gambit21-r36s.zip`, 24,636 B | — | 2026-11-23 07:15; SHA-256 `4ed437fd3aa146fbf89c53ff36329982bccbe9ded64973dffba22d9edbb2a11e` |
| LÖVE 11.5 runtime for GAMBIT 21 (runtime only, not the game) | `balatro-2026.11.1.zip` (the GA36-MB Balatro port, github.com/rincewindcz/ga36-ports), 3,085,880 B | 2026.11.1 | 2026-11-23 08:48; SHA-256 `544d49472c092dc90737b5751619f4a5715049e1c427d12d96acac3266d70625` |
| Departure Mono (interface font) | `DepartureMono-Regular.otf` | file of 2025-05-17 | 2026-11-17 |
| dr_mp3 (MP3 decoder) | [mackron/dr_libs](https://github.com/mackron/dr_libs) | 0.7.5 | — |
| Boot screen cat | drawing by the project's author, redrawn as an outline | — | 2026-11 |

## Tools used to build

| Tool | Version | Use |
|------|---------|-----|
| zig | 0.17.1 (`fetch_tools.py` checks its SHA-256) | the carousel for the device (`arm-linux-gnueabihf.2.36`, `-mcpu=cortex_a7`) and for Windows; `dsperate-safe` |
| Arm GNU Toolchain | 14.2.rel1 (arm-none-linux-gnueabihf, Windows host) | `dsperate` (GCC, NEON + JIT) |
| SDL2 | 2.32.10 MinGW (PC build); the device uses the system's | carousel on Windows (preview, captures) |
| .NET SDK | 10.0.100, target .NET Framework 4.8 | KoukiOS Manager (`windows/`) |
| Python | 3.12.10 with Pillow 13.0.0 | every tool in `frontend/tools` and `system/` |
| Windows | 10 Home 22H2 (19045) | where all of it was built and the cards written |

## Data fetched at run time (never stored in the repository)

- Box art and cartridge labels: [libretro-thumbnails](https://github.com/libretro-thumbnails) on GitHub
  (`thumbnails.libretro.com` answered 404 for everything on 2026-11-23, so the Manager reads the GitHub repositories,
  list cached 7 days on the PC), and the LaunchBox scans indexed by Cartouche. Images belong to their owners.

## What was checked on the real device, and what was not

Checked on the R36S (GA36-MB V1.2, panel 2), KoukiOS complete:

- Carousel, covers, settings, power menu (short tap on the power key), FN shortcuts in RetroArch.
- RetroArch games open with picture (foreground launch, 0.2.1); SELECT+START keeps the save and returns to the
  carousel at once (Pokémon Emerald, mGBA, after 1:40 h of play).
- Charger plugged into the powered-off handheld: it switches itself off again and keeps charging (0.2.2,
  2026-12-01; `koukios/boot.txt` read `c5`, check present). Power key with the charger in: starts normally.
- Moving everything to a 32 GB card: backup of the 16 GB card (1,327 files, 9.39 GB, verified), KoukiOS complete
  0.2.2 written, games/covers/saves/play time/settings restored and read back (1,253 files, 2026-12-01).

Checked only on the PC (automated tests and stand-ins, never on the device):

- SELECT+START saves for DSperate (safe and fast), DraStic and desmume2015, and for the GAMBIT 21 port.
- GAMBIT 21 running with its bundled LÖVE runtime.
- The KoukiOS cat on the boot screen of a KoukiOS complete card.
- The Factory and Factory + KoukiOS card types after 0.2.0.

Known and left as it is: DraStic shows horizontal stripes on this board in some games (the author asked to stop
changing it); DSperate safe is the default DS emulator.

## End of the project

The author's R36S has been sold (noted 2026-12-02). With no device to run it on, nothing more can be tested or fixed, so the
project stops here at **v0.2.2**. Everything needed to rebuild it is in this repository and listed above; the two
system images are not (they are not ours to share), but their sizes and SHA-256 identify them exactly. Anyone with the
same board can pick it up: build with `frontend/build.sh` and `windows/app/build_exe.py`, and check against
`docs/TESTING.md` and `docs/AUDIT.md`.
