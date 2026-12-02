# KoukiOS

A lightweight frontend for the **R36S clone GA36-MB V1.2** that shows every game as a **3D cartridge, disc or game
case** in a carousel instead of a list. It launches games through the system's own mechanism and gives the whole machine back to
the emulator while you play.

![KoukiOS: GBA cartridge, DS and PSP game cases, the Ports platform, Settings and the power menu (made-up games and covers)](docs/img/carrossel.png)

> **Tested on:** R36S clone, board **GA36-MB V1.2 20260416**, screen **panel 2**, factory image
> `GA36-UDT-ARKOS-TF-R-20260825` (EmuELEC 4.7, shown as "ArkOS 2.0").
> Status: **v0.2.2** (preview). Everything below is checked on the PC with automated 640x480 captures (72 screens in
> each of 3 languages) and PASS/FAIL tests; the device test list is in [docs/TESTING.md](docs/TESTING.md) and what
> still needs the device is in [docs/AUDIT.md](docs/AUDIT.md).
>
> **Last version.** The author's R36S has been sold, so KoukiOS can no longer be tested or changed: **v0.2.2 is
> final**. What it was built from (images, sources, tools, with dates and SHA-256) and what was checked on the
> device is in [PROVENANCE.md](PROVENANCE.md).

### Three ways to use it

| Version | Base | What it is |
|---------|------|------------|
| **Factory** | your card's factory image | the factory system on a new card of any size, with your ROMs |
| **Factory + KoukiOS** | the same | the carousel opens before EmulationStation |
| **KoukiOS** | its own system, derived from [goodluckOS](https://github.com/CodeZombie/goodluckOS) (mainline kernel, fast boot) | the carousel is the launcher, **Nintendo DS** added (PSP already there), **Ports**, FN hotkeys, KoukiOS name, logos and boot cat |

## What it does

- **"Pixel-3D" carousel:** the cartridge shell is drawn at 1/3 resolution and upscaled without filtering, with an
  outline and banded light; the **game label stays sharp** at 640x480. Anti-aliasing levels: Pixel 4x/3x/2x, Sharp 1x,
  Smooth 2x. Spring, showcase pose, sway and rest come from [Cartouche](CREDITS.md) (GPL-3.0).
- **2D mode:** only the front cover, large and flat.
- **3D media:** cartridges for GB/GBC, GBA, NES, Famicom, SNES (US and PAL), N64, Mega Drive and Master System, PS1 and
  Dreamcast discs. Consoles without a model of their own (PSP, Game Gear, Ports...) get KoukiOS's own **3D game case**,
  PSP-style: rounded, with thickness, the cover set into its front; the **DS** gets one close around its box art.
  Labels are never stretched: a cover is cropped only when at least 70% of it stays, otherwise it is fitted whole.
- **Socket-style settings:** Platforms (hide, reorder), Appearance (9 palettes, dark mode, dots / crosses / lava lamp
  background), Display (anti-aliasing, 2D/3D, max FPS, log level, language), Carousel (sort, fill with duplicates,
  open to Favorites, L2/R2 fast skip or jump by letter), Games (playtime, hidden games, save backups and trash),
  Audio (Master / Music / Effects, background music, random mode, track list, mute all), Controls, **System**
  (start with KoukiOS or Puppy, DS emulator, date and time, time zone, power off or restart), Stats (playtime, last and
  most played), About (name, author, where the licenses are).
- **Power menu** with a short tap on the power button, or from Settings > System: power off, restart, classic menu.
  Another tap closes it.
- **Inspect (X):** material and colour of the media, **Favorite** (its own platform) and **Hide game**, playtime and
  the game's description from `gamelist.xml`.
- **Ports** (full KoukiOS): Puppy's ports as a platform of their own, each with its icon as the cover. **GAMBIT 21**
  (pocket blackjack) comes with KoukiOS, with its own LÖVE runtime.
- **Your save is kept:** **SELECT+START** quits a game, waits for the emulator to write the save, and is back in the
  carousel about a second later.
- **Background music:** MP3/WAV files in `koukios/background-menu`, played in order and looped (off by default).
- **Languages:** English, Português (Brasil), Español, switched live (`frontend/assets/lang/*.json`).
- **Reads what ES already uses:** `es_systems.cfg`, `gamelist.xml` and `emuelec.conf` (including the per-game core),
  or `apps.puppy` on the full KoukiOS.
- **Light:** ~200 KB binary, no engine, renders only when something moves; a per-stage frame budget is in
  [docs/DECISIONS.md](docs/DECISIONS.md). The panel runs at 56 Hz, so ~55 FPS is the ceiling (the FPS line shows
  `fps/Hz`). A normal session writes about 430 bytes to the card.

## The device

The GA36-MB V1.2 **is not an RK3326**, despite what the system says. It is an **Allwinner A33**: 4x 32-bit Cortex-A7,
**Mali-400 MP2** GPU, SDL2 2.0.9 on fbdev and glibc 2.36. Details and evidence in [docs/device.md](docs/device.md).

## Install from the factory image

You need the factory image of **your** card (`.img`). This repository does **not** distribute firmware or ROMs.

### With KoukiOS Manager (recommended)

Download `KoukiOS-Manager.exe` from *Releases*: one portable program, nothing to install (it uses the .NET Framework
that comes with Windows 10/11), in English (default), Portuguese and Spanish, with KoukiOS inside. It asks for administrator
only at the moment of writing a card (a separate helper process); everything else runs as a normal user.

- **Installation:** three card types, each saying which image it uses: *Original* (your factory image), *Original +
  KoukiOS* (the same image, KoukiOS on the ROMS partition) and *KoukiOS complete* (the goodluckOS 0.0.1 Rhododendron
  image for the GA36-MB / A33, turned into KoukiOS while written: name, logos, USB name, volume keys and clock, each
  file checked by SHA-256). It writes the system, creates the ROMS/HOME partition (FAT32, up to 32 GB), puts the
  factory structure back and installs KoukiOS. Before erasing it shows a summary and you type the card's name.
  Below: KoukiOS on the card plugged in (install/update, on/off, update the card's system, uninstall, device log).
- **ROMs:** drop files (or click); each goes to its console's folder by extension (a .zip asks which console).
  Filter by console; right click sends to the Recycle Bin. Thousands of files stay smooth (virtualized list).
- **Covers:** every game's label as the carousel shows it; fetch all automatically (libretro-thumbnails), or change
  one: fuzzy search with Portuguese/Spanish names ("Esmeralda" finds "Emerald"), identify by the ROM itself (header and
  CRC32 against the No-Intro list), preview, or an image from the PC with the crop you choose. Never stretched.
  **Download: Label / Box** picks what is fetched (covers you chose by hand stay). On a KoukiOS complete card,
  **Covers for: Puppy** does the same for Puppy's own covers (192x128, in `roms\<system>\icons`), with its own
  label/box choice.
- **Ports:** the ports on a KoukiOS complete card (the carousel shows them as the Ports platform); add one by dropping
  its `.zip` (only `ports/` and its menu entry and icon are taken), remove one to the Recycle Bin.
- **Saves:** PC on one side, card on the other: send/bring (always a copy), convert `.srm` ↔ `.sav` ↔ `.dsv`
  (DraStic/DeSmuME footer), full backup and restore. A save replaced on the card goes to its trash.
- **Settings:** your device (recorded by KoukiOS on the card) and each emulator classed LIGHT / MEDIUM / HEAVY for it.
  Profiles *Smooth*, *Balanced*, *Quality* write real core options and RetroArch overrides (KoukiOS complete);
  the card's own files are backed up first and *Restore selected* puts them back exactly. Also: DS emulator, start
  with KoukiOS/Puppy, copying DraStic from your own factory image (never distributed), syncing the clock with the PC,
  and RetroArch's periodic save (off by default; every 30 minutes, or what you type, when ticked).
- **Diagnostics:** reads the card's logs and explains failures in plain words (missing BIOS, damaged emulator, DS
  crash, out of memory...) with a one-click fix where one exists.

![KoukiOS Manager](docs/img/manager/1_install_selected_en.png)

More screenshots, in the three languages: [docs/img/manager](docs/img/manager).

To see KoukiOS on Windows without the handheld, `python frontend/tools/make_preview.py` builds **KoukiOS Preview**:
the carousel over a sample KoukiOS complete card (sample games of 11 consoles with their covers fetched by the
Manager's own logic), opened with `Abrir KoukiOS.bat`. It stays on your PC (the covers are third-party art).

### KoukiOS (full system, goodluckOS base)

1. Download the goodluckOS image for the GA36-MB / A33 from its project page (it is not redistributed here).
2. In KoukiOS Manager, **Installation > KoukiOS complete**: pick that image and the card.
3. ROMs go to `roms\<console>` (the ROMs tab already uses goodluckOS names: `genesis`, `sms`, `gg`...); DS in `roms\nds`.
4. Power on: KoukiOS opens directly. **START** opens Puppy (the original launcher), whose **KoukiOS** entry goes back
   to the carousel. Uninstalling restores the original `launcher.sh` and `apps.puppy` at once.

On the full KoukiOS:

- **Volume:** 0% really mutes (the amplifier is turned off too: no hiss), and the level is kept across power-offs
  (50% after installing).
- **Clock:** the time is saved and comes back at power-on (the board does not keep it); set the date, time and time
  zone in Settings > System; with a network it syncs by itself.
- **Start with:** KoukiOS (default) or Puppy. Holding **B** at power-on always opens Puppy, and an empty
  `koukios/DISABLED` file turns KoukiOS off.
- **Apps (B):** Puppy's own applications (System Settings, RetroArch...). Puppy itself is in the power menu.
- **Charging:** plugging the charger into a powered-off handheld no longer starts the whole system: the board's U-Boot
  starts it in "charge mode" and KoukiOS powers off again at once (it keeps charging); the power key starts it as usual.
- **FN** is the hotkey in games (RetroArch and DSperate): **FN+START** quits, **FN+X** the emulator's menu,
  **FN+R1 / FN+L1** save / load the state, **FN+R2** fast forward, **FN+L2** rewind (NES, Game Boy, Mega Drive).
  goodluckOS's own FN combos stay (FN+volume brightness, FN+up the HUD, FN+down the audio output).
- Cards written before these changes get the system part (volume keys, clock, the boot cat) with **Installation >
  Update the card's system** in the Manager, without erasing anything.

**Nintendo DS**, chosen in Settings > System:

- **DSperate safe** (default): GPL-3.0, ARM → ARMv7 recompiler, no BIOS needed, built without NEON kernels.
- **DSperate fast:** built with GCC 14.2 (NEON + JIT) by `system/ds/build_dsperate.py --gcc`.
- **DraStic:** proprietary, never distributed here. The Manager can copy it from **your own** factory image to your
  card; until then the menu says it is not on the card.

**FN+START** quits a DS game, **FN+X** opens DSperate's menu, **FN+R1 / FN+L1** save / load, **FN+R2** fast
forward, **R2** changes the layout (first the 13 screen positions of Advanced Drastic, then DSperate's own), **L2**
swaps the screens (`.config/dsperate/dsperate.ini`). The same FN keys work in RetroArch games (FN+L2 rewinds NES,
Game Boy and Mega Drive). Without DSperate, KoukiOS falls back to RetroArch with the **desmume2015**
core (GPL-2.0), built by `system/ds/build_desmume.py`.

### Manually

1. Write the system with `windows/gravar-fabrica.bat` (any card size) and, if you want, put the factory structure back
   with `windows/copiar-config-original.bat`.
2. Extract `KoukiOS-card.zip` (*Releases*) at the **root** of the ROMS partition: you get `koukios/` and `backup/`.
3. Power on twice, as above. On the first boot EmuELEC restores `backup/ee_backup_config.tar.gz`, which only
   **creates** a systemd configuration file.

How it works, how to turn it off and how to uninstall: [installer/LEIAME.md](installer/LEIAME.md).
To turn KoukiOS off without uninstalling, create an empty `koukios/DISABLED` file from the PC.

### Labels from the command line

With the card on the PC (e.g. `E:`): `python frontend/tools/pack_labels.py E:\ E:\koukios\labels`.
Your own images win: `koukios\labels_manual\<system>\<ROM file name without extension>.png`.

## Controls

| Button | Action |
|--------|--------|
| left / right | previous / next game (hold to speed up) |
| L / R | previous / next platform |
| L2 / R2 | jump N games, or to the previous / next letter (Settings > Carousel) |
| A | play |
| X | Inspect (material, colour, favorite, hide, game info) |
| Y | Settings |
| B | Apps (EmulationStation; on the full KoukiOS, Puppy's applications) |
| SELECT | random game |
| START | EmulationStation (on the full KoukiOS, Puppy) |
| left stick / right stick | zoom / rotate the media (comes back when released) |
| short tap on power | power menu (power off, restart, classic menu); another tap closes it |
| hold **B** at power-on | skip KoukiOS and open ES (or Puppy) |
| volume keys | volume; 0% is real silence and the level is kept (full KoukiOS) |
| **SELECT+START** in a game | quit, keeping the save (full KoukiOS) |
| **FN** + buttons in a game | hotkeys: see above (full KoukiOS) |

## Build (Windows)

```
python frontend/tools/fetch_tools.py
python system/extract_original.py <your_image.img> original/extraido
sh frontend/build.sh desktop      # PC version (GLES 2.0)
sh frontend/build.sh installer    # ARM binaries + installer/card/ and installer/card_goodluck/
git clone https://github.com/libretro/desmume2015   # DS core (tested at commit 422b688)
python system/ds/build_desmume.py desmume2015       # system/ds/build/desmume2015_libretro.so (before the installer)
python system/ds/build_dsperate.py --gcc            # DSperate (fast); without --gcc: the safe build
python windows/app/build_exe.py   # KoukiOS-Manager.exe (needs the .NET SDK; builds against Windows' own .NET Framework)
```

- Public build by default (Log Basic, no FPS line); `KOUKI_DEBUG=1 sh frontend/build.sh installer` makes the test
  build (Log Complete, FPS line, version `-debug`).
- Manager tests: `dotnet run -c Release` in `windows/manager/tests` with a card folder, the extracted goodluckOS
  rootfs and the Manager exe; card logic tests in `windows/app/testes`; launch tests: `frontend/tools/test_ds_psp.py`.

- `extract_original.py` needs `PySquashfsImage`, `lzallright` and `ext4` (`pip install`). It only reads the image.
  The device build links against the libraries extracted from it (SDL 2.0.9, libMali), which cannot be redistributed.
- `sh frontend/build.sh fixture` runs the carousel on the PC with a fake `/storage` (real configs + test games).
- `python -I frontend/tools/captures.py --lang en` captures every screen at 640x480 and checks them;
  `frontend/tools/bench.py` prints the time per render stage; `frontend/tools/check_lang.py` checks the translations.
- `frontend/tools/gen_meshes.py` rebuilds the meshes from Cartouche's source code; `gen_case.py` makes the 3D game
  cases.
- `frontend/tools/make_preview.py` builds KoukiOS Preview (above); `make_readme_shots.py` makes this page's picture
  from a demo card with made-up games and covers.
- `system/ds/build_kouki_drastic.py` builds the library loaded into the user's own DraStic (colours, screen views).

## Layout

| Folder | Content |
|--------|---------|
| `frontend/src` | the carousel (C11, SDL2, GLES2): render, game library and views, settings, sound, saves, translations |
| `frontend/tools` | PC tools: meshes, fonts, icons, labels, installer, fixture, captures, bench |
| `frontend/assets` | `.mesh` media, font and icon atlases, the system → media map, `lang/*.json` |
| `installer` | `koukios.sh` (carousel → game → carousel loop), `goodluck/` (launcher, `power.sh`, `apps.puppy`) and notes |
| `system` | factory image extraction (read-only), DS core build, KoukiOS brand patch, boot cat |
| `windows` | KoukiOS Manager (`manager/`: the window; `app/`: the card logic it compiles in, C# .NET Framework 4.8) and the scripts that write the card |
| `docs` | device, design, Cartouche port, decisions and frame budget, audit, device test list |

## Credits

See [CREDITS.md](CREDITS.md) and [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md); the license texts are in
[licenses/](licenses) (and on the card, `koukios/licenses`). The 3D media and the carousel's rhythm are ported from
**Cartouche** (GPL-3.0), so KoukiOS is distributed under the **GPL-3.0** ([LICENSE](LICENSE)).

A personal project, not affiliated with the device makers or the console brands.

## Project status

The author's R36S has been sold (noted 2026-12-02). With no device to run it on, there will be no more
testing, fixes or versions: **v0.2.2 is the last one**. The code stays here under the GPL-3.0 for anyone with the
same board (GA36-MB V1.2, Allwinner A33) who wants to continue it; [PROVENANCE.md](PROVENANCE.md) lists the exact
inputs used and what was and was not checked on the real device.
