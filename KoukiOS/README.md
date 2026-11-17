# KoukiOS

A lightweight frontend for the **R36S clone GA36-MB V1.2** that shows every game as a **3D cartridge or disc** in a
carousel instead of a list. It launches games through the system's own mechanism and gives the whole machine back to
the emulator while you play.

![3D carousel (left) and 2D mode (right)](docs/img/carrossel.png)

> **Tested on:** R36S clone, board **GA36-MB V1.2 20260416**, screen **panel 2**, factory image
> `GA36-UDT-ARKOS-TF-R-20260825` (EmuELEC 4.7, shown as "ArkOS 2.0").
> Status: **preview (v0.1)**. Everything below is checked on the PC with automated 640x480 captures (63 screens in
> 3 languages); the full device test list is in [docs/TESTING.md](docs/TESTING.md) and what still needs the device is
> in [docs/AUDIT.md](docs/AUDIT.md).

### Three ways to use it

| Version | Base | What it is |
|---------|------|------------|
| **Factory** | your card's factory image | the factory system on a new card of any size, with your ROMs |
| **Factory + KoukiOS** | the same | the carousel opens before EmulationStation |
| **KoukiOS** | its own system, derived from [goodluckOS](https://github.com/CodeZombie/goodluckOS) (mainline kernel, fast boot) | the carousel is the launcher, **Nintendo DS** added (PSP already there), KoukiOS name, logos and boot cat |

## What it does

- **"Pixel-3D" carousel:** the cartridge shell is drawn at 1/3 resolution and upscaled without filtering, with an
  outline and banded light; the **game label stays sharp** at 640x480. Anti-aliasing levels: Pixel 4x/3x/2x, Sharp 1x,
  Smooth 2x. Spring, showcase pose, sway and rest come from [Cartouche](CREDITS.md) (GPL-3.0).
- **2D mode:** only the front cover, large and flat.
- **12 media:** GB/GBC, GBA, NES, Famicom, SNES (US and PAL), N64, Mega Drive, Master System, DS card, PS1 and
  Dreamcast discs. Consoles without a model show the cover on a rounded card with the console's box proportion.
- **Socket-style settings:** Platforms (hide, reorder), Appearance (9 palettes, dark mode, dots / crosses / lava lamp
  background), Display (anti-aliasing, 2D/3D, max FPS, log level, language), Carousel (sort, fill with duplicates,
  open to Favorites, L2/R2 fast skip or jump by letter), Games (playtime, hidden games, save backups and trash),
  Audio (Master / Music / Effects, background music, random mode, track list, mute all), Controls.
- **Inspect (X):** material and colour of the media, **Favorite** (its own platform) and **Hide game**, playtime and
  the game's description from `gamelist.xml`.
- **Background music:** MP3/WAV files in `koukios/background-menu`, played in order and looped (off by default).
- **Languages:** English, Português (Brasil), Español, switched live (`frontend/assets/lang/*.json`).
- **Reads what ES already uses:** `es_systems.cfg`, `gamelist.xml` and `emuelec.conf` (including the per-game core),
  or `apps.puppy` on the full KoukiOS.
- **Light:** ~190 KB binary, no engine, renders only when something moves; a per-stage frame budget is in
  [docs/DECISIONS.md](docs/DECISIONS.md).

## The device

The GA36-MB V1.2 **is not an RK3326**, despite what the system says. It is an **Allwinner A33**: 4x 32-bit Cortex-A7,
**Mali-400 MP2** GPU, SDL2 2.0.9 on fbdev and glibc 2.36. Details and evidence in [docs/device.md](docs/device.md).

## Install from the factory image

You need the factory image of **your** card (`.img`). This repository does **not** distribute firmware or ROMs.

### With KoukiOS Studio (recommended)

Download `KoukiOS.exe` from *Releases*: a single program, no installation, runs on any Windows 10/11 and carries
KoukiOS inside. (The Studio's interface is still in Portuguese.)

1. **Tab 1 — Create card:** pick the factory image and the card (**any size**). It writes the system, checks it by
   SHA-256, creates the ROMS partition (FAT32, up to 32 GB), puts the factory structure back (folders, themes, BIOS,
   gamelists; factory ROMs are optional) and installs KoukiOS. It asks for administrator only here and requires typing
   `GRAVAR <n>` before erasing the card.
2. **Tab 4 — ROMs:** drop ROMs or mixed folders; each file goes to its console's folder by extension.
3. **Tab 3 — Labels:** downloads covers from libretro-thumbnails and builds the cartridge images.
4. Eject the card. On the device: power on, wait for EmulationStation, power off and on again.

**Tab 2** shows whether KoukiOS is active, turns it on/off, updates, uninstalls and opens the device log.
**Tab 5** manages saves (backup to the PC, trash, restore).

### KoukiOS (full system, goodluckOS base)

1. Download the goodluckOS image for the GA36-MB / A33 from its project page (it is not redistributed here).
2. In KoukiOS Studio, **tab 1**: pick that image. The Studio turns it into KoukiOS while writing: name, logos, first
   setup screen, USB/MTP name and boot screen (same-size files only, each checked by SHA-256; with another goodluckOS
   version the brand is not applied and it warns). Then it grows the HOME partition to the card's size (up to 32 GB),
   copies its content and installs KoukiOS there. Nothing in the system partition is changed.
3. ROMs go to `roms\<console>` (tab 4 already uses goodluckOS names: `genesis`, `sms`, `gg`...); DS in `roms\nds`.
4. Power on: KoukiOS opens directly. **START** opens Puppy (the original launcher), whose **KoukiOS** entry goes back
   to the carousel. Uninstalling in tab 2 restores the original `launcher.sh` and `apps.puppy` at once.

DS uses the **desmume2015** core (GPL-2.0), the only open source DS core with a recompiler (JIT) for 32-bit ARM, built
by `system/ds/build_desmume.py`. Its options (frameskip 1, simple timing) live in
`.config/retroarch/config/DeSmuME 2015/` and are not overwritten once you change them.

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
| B | Apps (classic menu) |
| SELECT | random game |
| START | EmulationStation (on the full KoukiOS, Puppy) |
| left stick / right stick | zoom / rotate the media (comes back when released) |
| short tap on power | power menu (power off, restart, classic menu) |
| hold **B** at power-on | skip KoukiOS and open ES (or Puppy) |

## Build (Windows)

```
python frontend/tools/fetch_tools.py
python system/extract_original.py <your_image.img> original/extraido
sh frontend/build.sh desktop      # PC version (GLES 2.0)
sh frontend/build.sh installer    # ARM binaries + installer/card/ and installer/card_goodluck/
git clone https://github.com/libretro/desmume2015   # DS core (tested at commit 422b688)
python system/ds/build_desmume.py desmume2015       # system/ds/build/desmume2015_libretro.so (before the installer)
python windows/app/build_exe.py   # KoukiOS.exe (needs the .NET SDK; builds against Windows' own .NET Framework)
```

- `extract_original.py` needs `PySquashfsImage`, `lzallright` and `ext4` (`pip install`). It only reads the image.
  The device build links against the libraries extracted from it (SDL 2.0.9, libMali), which cannot be redistributed.
- `sh frontend/build.sh fixture` runs the carousel on the PC with a fake `/storage` (real configs + test games).
- `python -I frontend/tools/captures.py --lang en` captures every screen at 640x480 and checks them;
  `frontend/tools/bench.py` prints the time per render stage; `frontend/tools/check_lang.py` checks the translations.
- `frontend/tools/gen_meshes.py` rebuilds the meshes from Cartouche's source code.

## Layout

| Folder | Content |
|--------|---------|
| `frontend/src` | the carousel (C11, SDL2, GLES2): render, game library and views, settings, sound, saves, translations |
| `frontend/tools` | PC tools: meshes, fonts, icons, labels, installer, fixture, captures, bench |
| `frontend/assets` | `.mesh` media, font and icon atlases, the system → media map, `lang/*.json` |
| `installer` | `koukios.sh` (carousel → game → carousel loop), `goodluck/` (launcher, `power.sh`, `apps.puppy`) and notes |
| `system` | factory image extraction (read-only), DS core build, KoukiOS brand patch, boot cat |
| `windows` | KoukiOS Studio (`app/`, C# .NET Framework 4.8) and the scripts that write the card and copy the factory structure |
| `docs` | device, design, Cartouche port, decisions and frame budget, audit, device test list |

## Credits

See [CREDITS.md](CREDITS.md). The 3D media and the carousel's rhythm are ported from **Cartouche** (GPL-3.0), so
KoukiOS is distributed under the **GPL-3.0** ([LICENSE](LICENSE)).

A personal project, not affiliated with the device makers or the console brands.
