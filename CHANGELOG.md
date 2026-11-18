# Changelog

## v0.1.0 preview 2 — 2026-11-18

### New: KoukiOS Manager (replaces KoukiOS Studio)

`KoukiOS-Manager.exe`: a new Windows program in a dark, sidebar layout. It is one portable file with nothing to
install, and it opens in about 0.5 s using about 41 MB of RAM. It speaks English, Portuguese and Spanish, switched live.
Administrator is asked for only while a card is being written, by a separate helper process.

- **Installation:** three card types (Original, Original + KoukiOS, KoukiOS complete), each saying which image it needs
  and checking that the chosen image matches. Before erasing, a summary is shown and you type the card's name.
  Install, update, turn on/off and uninstall KoukiOS on the plugged-in card, and update a written card's system
  (volume keys, clock) without erasing it.
- **Status bar:** the connected card (drive, name, size, free space), updated by itself when you plug or remove a card.
- **ROMs:** filter by console, drag and drop (each file goes to its console's folder by extension; a .zip asks which
  console), send to the Recycle Bin. Smooth with thousands of files.
- **Covers:** the covers as the carousel shows them. Fetch all automatically, or change one: fuzzy search with
  Portuguese/Spanish names ("Esmeralda" finds "Emerald"), identify by the ROM's header and CRC32 (No-Intro), preview,
  or an image from the PC with the crop you choose. The choice is remembered and only that console is redone.
- **Saves:** PC and card side by side, send/bring (always copies), convert `.srm` ↔ `.sav` ↔ `.dsv`
  (DraStic/DeSmuME), full backup and restore. A save replaced on the card goes to its trash.
- **Settings:**
  - Your device (recorded by KoukiOS on the card) and each emulator classed LIGHT / MEDIUM / HEAVY for it.
  - Smooth / Balanced / Quality profiles write real core options and RetroArch overrides, with an automatic backup
    and an exact restore (KoukiOS complete).
  - DS emulator, start with KoukiOS/Puppy, and copying DraStic from your own factory image.
- **Diagnostics:** reads the card's logs and explains failures in plain words (missing BIOS, damaged emulator, DS
  crash, out of memory, damaged covers...) with a one-click fix where one exists.

### Carousel (KoukiOS)

- **Settings > System:**
  - start with KoukiOS or Puppy;
  - DS emulator (DSperate fast, DSperate safe, DraStic);
  - date and time, time zone.
- **Apps (B)** lists Puppy's applications; Puppy itself moved to the power menu.
- **About** trimmed to name, description and author; license texts in `koukios/licenses`.
- **Our own game card** for consoles without a 3D model: cut corner, large inset cover, soft shadow.
- **Labels are never stretched:** a cover is cropped only when at least 70% of it stays, otherwise it is fitted whole
  (Mega Drive, Master System, Game Gear).
- A damaged covers file is ignored and logged instead of being read past its end.
- **FPS line:** shows `fps/Hz`. The panel runs at 56 Hz, so ~55 FPS is the ceiling; green now means the screen's own rate.
- The carousel records the device's hardware in `koukios/device.txt` for the Manager.
- **Public build:** Log Basic and no FPS line by default; the language comes from Windows on the first install.
  A separate debug build exists.

### Full KoukiOS (goodluckOS base)

- **Nintendo DS:**
  - DSperate fast, built with GCC 14.2 (NEON + JIT), is the default;
  - a safe build (no NEON kernels) for games that crash on the fast one;
  - DraStic from your own factory image (never distributed). Choosing DraStic when it is not on the card is now
    refused with a clear message, instead of silently running DSperate.
  - Hotkeys: SELECT+START quits, SELECT+X opens DSperate's menu, R2 changes the layout, L2 swaps the screens.
  - Crash reports (signal, faulting instruction, memory) go to `koukios/game.log`.
- **Volume:**
  - 0% is real silence: the amplifier is turned off too, so no hiss.
  - The level is kept across power-offs (50% after installing); headphones mode is respected.
- **Clock:** saved and restored at power-on (the board does not keep it), set in Settings, synced by itself with a network.
- **Power button:** a short tap opens the power menu and another tap closes it. Before, the 2nd or 3rd tap restarted
  the launcher.

### Fixes

- The launch script contains the game command again with the log on (every game returned to the carousel at once).
- DS saves next to the ROM (DSperate) and DraStic's saves now show in the saves lists.
- Manager: no more crash after "Fetch all covers" when some games have no cover.
- Manager: opens at once even with a large image remembered (the image is checked in the background).
- Manager: English by default; the language you pick is remembered.
- Manager: no more crash when Windows briefly refuses access to the card (being removed, written or checked).
- Manager, Change cover: the real cartridge label scans (GB, GBC, GBA, NES, SNES, N64, PS1) come first, the game's
  own region first, already cut to the label; box covers follow.

### Notes

- Cards written with an older version: in the Manager, use **Installation > Update KoukiOS** and, for KoukiOS
  complete, **Update the card's system** (needs administrator, erases nothing).
- Not verified on the device yet: DS speed per game, the hiss at 0% volume, the clock across power-offs, and writing a
  card through the new Manager. See `docs/TESTING.md`.

**Files:** `KoukiOS-Manager.exe` (Windows), `KoukiOS-card.zip` (manual install on the factory system, ROMS partition),
`KoukiOS-home.zip` (manual install on the full KoukiOS, HOME partition).
