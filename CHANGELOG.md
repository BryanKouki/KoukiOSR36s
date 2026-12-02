# Changelog

## v0.2.2 — 2026-12-01

### Fixed

- **Still powered on by itself when the charger was plugged in** (full KoukiOS). 0.2.0's fix looked for a "charge
  mode" in the kernel's command line, which this board never sends (seen in `koukios.log` on the device), so it never
  acted. The power chip (AXP223) itself says why it started: KoukiOS's system patch now reads its register 00h as root
  early in the boot (`/etc/init.d/S90backlight`, the brightness kept as before) and, when the power-on came from the
  charger and a charger is plugged in, powers off again (the battery keeps charging while off). The power key starts
  it as usual, charger or not. What was read goes to `koukios/boot_source` and the boot line of `koukios/koukios.log`;
  an empty `koukios/charge_boot` file turns the check off. It powers off at once (a plain `poweroff` that early waited
  for the whole boot, carousel included). Checked on the device: plugged in while off, it powers off again by itself.
- **Update the card's system** accepts a card already patched by an earlier KoukiOS (the patch names the version in
  `/etc/os-release`): before, an update after a new version could refuse the card as "not goodluckOS".
- `koukios/boot.txt`, rewritten at every power-on whatever the log level: the boot line, whether the charger check
  is in the system, what the power chip said and the power supplies (for a bug report).

### Notes

- Update with **Installation > Update KoukiOS** and then **Installation > Update the card's system**
  (administrator) for the charger fix. Everything else is as in 0.2.1.
- `PROVENANCE.md`: every image, source and tool KoukiOS was built from (dates, sizes, SHA-256) and what was checked
  on the device.
- **Last version.** The author's R36S has been sold: KoukiOS can no longer be tested or changed, so 0.2.2 is the
  final release.

## v0.2.1 — 2026-11-23

### Changed

- **RetroArch's periodic save is off again by default.** 0.2.0 turned it on by itself (the game's save written every
  10 s); now it is your choice in **Manager > Settings > KoukiOS: "RetroArch: also save the game's save every N
  minutes"**, 30 when you tick it, any number of minutes you type. Off, the save is written when the game is closed
  (SELECT+START keeps it since 0.2.0). Updating a card from 0.2.0 takes back that 10 s; a value you chose is kept.

### Fixed

- **Games stuck on the console screen (the cat in text) on opening**, back to the carousel only with SELECT+START:
  0.2.0 started the emulator in the background of the launch script (to wait for its save), and on the device
  RetroArch then never showed its picture. The game runs in the foreground again, as before 0.2.0; the script still
  waits for its save when SELECT+START is pressed (the shell runs its handler only after the game has exited).
- **SELECT+START now goes back to the carousel as soon as the game has saved.** Since 0.2.0 the launch script waits for
  the emulator to write its save, but it then also waited for every other process of the game (meant for ports): on
  the device about 30 s more on that console screen with the cat in text, while pressing SELECT+START again did
  nothing. Now only a port gets that wait (5 s at most, what is left logged by name); an emulator's game ends as soon
  as it has saved, and the carousel is no longer held back by a `sync`. `koukios/game.log` notes each stop
  (`stop: SELECT+START, ...`). Checked on the PC for RetroArch, DSperate safe and fast, DraStic, desmume2015 and a
  LÖVE port: back about 1 s after the save.
- **GAMBIT 21 runs on its own:** it now comes with its LÖVE 11.5 runtime (`love-11.5` and `lib/`, armhf, taken from
  the GA36-MB Balatro port's build of Debian packages, licenses and sources in `lib/licenses`), instead of needing
  another LÖVE port in `ports/`.
### Notes

- Update with **Installation > Update KoukiOS**. Everything else is as in 0.2.0.

## v0.2.0 — 2026-11-19

### Fixed: saves lost when quitting with SELECT+START (full KoukiOS)

A game saved in-game and then quit with **SELECT+START** came back with the old save (a user lost 1 h 40 min of
Pokémon Emerald). SELECT+START is goodluckOS's stop: it sends every process of the game the signal to quit, and kills
what is left as soon as the game's main process ends. With KoukiOS that main process was the launch script, which
ended at once, so the emulator was killed while it was still writing the save (RetroArch writes the `.srm` while it
quits). Now the launch script and `ds.sh` wait for the emulator to finish saving and exit. Checked on the PC for every
way a game runs: RetroArch (GBA, SNES, PSP... ), DSperate safe and fast, DraStic and the desmume2015 fallback.

- RetroArch also writes the game's save every 10 s while it changes (`autosave_interval`), so a power-off, an empty
  battery or a crash loses at most those seconds. Applied by **Installation > Update KoukiOS**. (Off again in 0.2.1:
  a choice in the Manager.)
- Ports too: a port's own script dies at once on SELECT+START while its game (a LÖVE runtime...) is still saving; after
  a stop, the launch script waits for every process of the game, 15 s at most.

### Fixed

- **Powered on by itself when the charger was plugged in** (full KoukiOS). The board's U-Boot (the factory one, also on
  goodluckOS) starts the system in "charge mode" (`androidboot.mode=charger`) for a system that would then only
  charge; goodluckOS ignored it. KoukiOS now powers off again at once (it keeps charging while off); the power key
  starts it as usual. The boot line is logged in `koukios/koukios.log`; an empty `koukios/charge_boot` file keeps the
  old behaviour.
- **Boot screen still the R36S picture with "KoukiOS cat" ticked:** writing now says in the log whether the cat went in
  (and why not, when the image has no boot picture of the expected size), and **Installation > Update the card's
  system** also puts the cat on an "Original + KoukiOS" card already written (on those it changes only that).
- Manager, covers: thumbnails.libretro.com answers 404 for every box art at times (seen 2026-11-23); the box list and
  images then come from the same libretro-thumbnails repositories on GitHub (list cached 7 days on the PC).

### New

- **Ports:** a **Ports** platform in the carousel (full KoukiOS) with Puppy's ports (`.local/share/applications`,
  `CATEGORY=Ports`), each with its own icon as the cover; and a **Ports** tab in the Manager: add a port by dropping its
  `.zip` (only `ports/` and its menu entry and icon are taken, nothing outside the card), remove one (Recycle Bin).
  **GAMBIT 21** (pocket blackjack) comes with KoukiOS; it is a LÖVE game and borrows the LÖVE runtime of another LÖVE
  port in `ports/` (goodluckOS has none of its own): without one, the Ports tab says so.
- **Settings > System > Power off or restart:** the power button's menu, from the Settings too.
- **A 3D game case for consoles without a model of their own** (PSP, Game Gear, SG-1000, Ports...): a rounded case
  with thickness, the cover set into its front, turning like the cartridges. It replaces the flat card with the cut
  corner (`tools/gen_case.py`).
- **DS: a case close around its box art** (a small border, the whole art showing, as large as the cartridges) instead
  of the small cartridge with a thick frame.
- **KoukiOS Preview** (`frontend/tools/make_preview.py`): the carousel on Windows over a sample KoukiOS complete card
  (sample games of 11 consoles with their covers, GAMBIT 21), to look at KoukiOS without the handheld. Built on your
  PC; it is not in the release because the covers are third-party art.
- **FN is the hotkey in games** (full KoukiOS), in RetroArch and in DSperate: **FN+START** quits, **FN+X** opens the
  emulator's menu, **FN+R1** / **FN+L1** save / load the state, **FN+R2** fast forward (held), **FN+L2** rewind (NES,
  Game Boy and Mega Drive: on the A33 it is too heavy for the others). SELECT is the game's SELECT again. The system's
  own FN combos stay: FN+volume brightness, FN+up the HUD, FN+down the audio output. goodluckOS gives SDL's "guide" to
  SELECT and no name to FN, so DS games get a mapping with guide on FN.
- **Manager, Covers for Puppy** (goodluckOS's own menu): on a KoukiOS complete card, **Covers for: Puppy** shows the
  covers Puppy uses (`roms\<system>\icons\<game>.png`, 192x128). Fetch all, change one (search, identify by the ROM,
  or an image from the PC) or remove it, with the same console and cover filters. Never stretched: cropped to fill
  192x128 when 70% of the picture stays (the carousel's rule), else whole on a transparent background.
- **Manager, Covers: label or box, for each system.** **Download: Label / Box** chooses what Fetch all brings, separately
  for the KoukiOS carousel and for Puppy, kept on the card (`koukios\labels_manual\type.txt`, `koukios\puppy_type.txt`).
  Switching redoes the covers Fetch all made; the ones you picked by hand stay (`chosen.txt`), and nothing is deleted
  (labels and boxes are separate files: switching back brings them back). The Change cover window lists the chosen
  kind first.
- **The right game's art:** when a game is in the label index without a scan, a title that only contains its name no
  longer stands in for it ("A Link to the Past" got the label of the hack "Parallel Worlds"); in Label mode such a game
  gets its own box.
- **The KoukiOS cat at boot on the full KoukiOS:** the Manager only put it on "Original + KoukiOS" cards (the old
  Studio did both). Writing a KoukiOS complete card puts it again, and **Installation > Update the card's system**
  puts it on a card already written, saving the original picture in `koukios\original\bootlogo.bmp`.
- **The cat's ears are round:** the left ear's straight side and square corner are one curve now, and the right ear's
  tip is a round arch instead of a flat top.
- Manager, Import DraStic: asks for the factory image every time (it took the image chosen for writing cards), starting
  in the folder of the last one.

### Notes

- For the cat on a full KoukiOS card already written: **Installation > Update the card's system** (administrator).
- Update with **Installation > Update KoukiOS**: it writes the FN keys into RetroArch's settings and the gamepad's
  profile, and refreshes DSperate's hotkeys; your other settings are kept.
- Not verified on the device yet: the FN combos in RetroArch and DSperate, and Puppy showing the new covers.

## v0.1.0-preview2 — 2026-11-18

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
  - DSperate safe (no NEON kernels) is the default; DSperate fast, built with GCC 14.2 (NEON + JIT), can be chosen in
    Settings > System > DS emulator;
  - DraStic from your own factory image (never distributed). Choosing DraStic when it is not on the card is now
    refused with a clear message, instead of silently running DSperate.
  - Hotkeys: SELECT+START quits, SELECT+X opens DSperate's menu, R2 changes the layout, L2 swaps the screens.
  - DSperate layouts: the 13 screen positions of Advanced Drastic's flat views (stacked, side by side, large + small
    in several corners, small over large, single, full screen), with no border, before DSperate's own layouts in
    the R2 cycle. The small screen over the large one follows DSperate's `pip_alpha` (opacity).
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
- Manager, Fetch all covers: consoles with cartridge label scans always get the label, never the box. A name like
  "Pokemon LeafGreen" no longer loses its label to a hack of the same name that has no scan.
- Manager, ROMs: drop whole folders (subfolders too). A .zip/.iso/.bin takes the console its folder is named after
  ("snes", "Super Nintendo", "gba"...), otherwise it asks once per folder; images and texts are left out.
- DSperate on the full KoukiOS: the GPU zooms the DS screens (`[video] sink = renderer`) instead of the CPU scaling
  every line, and frames are skipped only while the game is behind (`frameskip = 2`, adaptive). Added to existing
  cards on reinstall only where the user has not set those keys.
- DraStic: `koukios/drastic_env` (VAR=value lines) is passed to DraStic, to try display fixes on the device.
- DraStic: A and B were swapped (in games and in its menu): its config came from the factory system, whose gamepad
  numbers the buttons the other way round. Fixed once, the first time a DS game opens; a remapped file is left alone.
- Manager, Fetch all covers: when no cover matches well, the first result of the same search the Change cover window
  shows is used (a label first, else a box) and marked as approximate.
- Manager, Covers: a **Cover filter** with check boxes (**With cover**, **No cover**, **Approximate (check)**), separate
  from the console filter and combined with it, to find and fix those games quickly; choosing a cover
  by hand takes a game off the approximate list, and **It's right** confirms a guessed cover without changing it. The
  list lives on the card (`koukios/labels_manual/approx.txt`), so it can be checked any time, from any PC.
- **Play status:** total playtime, the game played last (with its date) and the most played games, in the carousel
  (Settings > Status) and in the Manager (Settings > Play status). Sessions from before the clock was set show
  "date unknown" instead of a 1970 date.
- DSperate hotkeys were lost on reinstall (SELECT+X menu, R2 layout, L2 swap): a comment in the new settings file
  mentioned the section's name and the merge took it for the section. Fixed; a card missing them gets them back on
  **Update KoukiOS**.
- **DraStic on the full KoukiOS:** wrong colours and the picture cut into stripes are fixed. DraStic created its two
  screens before choosing their colour format, so this system's SDL gave them a 32-bit format for 16-bit pictures
  (turning "high resolution 3D" on recreated them, which is why it fixed the colours). A small library of ours,
  loaded into your own DraStic, makes both screens 32-bit and converts DraStic's 16-bit picture itself (this system's
  SDL has no 16-bit textures), and redraws the whole panel every frame (no leftovers at the edges). A
  `koukios/drastic_dump` folder makes it save one frame there (DraStic's picture and the panel) to diagnose the display.
- **DraStic screen views:** the 15 screen positions of Advanced Drastic at 640x480 (stacked, side by side, large +
  small in several corners, see-through, single, full screen, sideways book), on KoukiOS's own backgrounds (6 styles).
  In game: **R2** next view, **SELECT+R2** previous, **R3** swaps which screen is the large one, **SELECT+R3** next
  background. The choice stays for the next game (`koukios/drastic_view`).
- **Power menu closed as soon as the button was let go** (it could only be used while holding the button): the
  full KoukiOS got the same press twice, from the system on release and from SDL on press, and the second one
  closed the menu. Only the system's counts now; a tap opens it, another tap closes it.
- Importing DraStic no longer switches the DS emulator to it; choose it in Settings > System > DS emulator.
- Manager, Settings: **Sync the time with this PC** writes the PC's time and time zone to the card; the full KoukiOS
  takes them at the next power-on (no internet needed).

### Notes

- Cards written with an older version: in the Manager, use **Installation > Update KoukiOS** and, for KoukiOS
  complete, **Update the card's system** (needs administrator, erases nothing).
- Not verified on the device yet: DS speed per game, the hiss at 0% volume, the clock across power-offs, and writing a
  card through the new Manager. See `docs/TESTING.md`.

**Files:** `KoukiOS-Manager.exe` (Windows), `KoukiOS-card.zip` (manual install on the factory system, ROMS partition),
`KoukiOS-home.zip` (manual install on the full KoukiOS, HOME partition).
