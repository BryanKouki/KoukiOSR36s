# KoukiOS — decisions and frame budget

Target: 60 FPS on the Mali-400 MP2 (Allwinner A33, 640x480) = **16.6 ms per frame, everywhere**.
The Mali-400 is fill-rate bound: cost ≈ pixels shaded × work per pixel. So the rules are:
no full-screen SDF/blur/noise/loops per pixel; vertex gradients, baked textures, 9-slice, caches, atlases.

## Budget per stage (GPU, Pixel 3x)

| Stage (log name) | What it draws | Before (device, measured) | Budget | After (estimate) | How it got there |
|---|---|---|---|---|---|
| `3D` | shells into the low-res FBO (213x160) | 0.7 ms | 1.5 ms | 0.7 ms | unchanged; disc labels also drawn here (a few hundred px) so the disc rim outline is solid |
| `fundo` (background) | gradient + dots/crosses | **10.9 ms** | 1.0 ms | ~0.5–1.0 ms | full-screen SDF/noise shader → 2-triangle vertex gradient (no texture, 1 varying) + ~2,100 `GL_POINTS` |
| `compor` (outline + upscale) | outline at low res, upscale to screen | 3.4 ms | 1.0 ms | ~0.3–0.6 ms | outline moved to the low-res FBO (34k px × 9 taps) + 1-tap upscale only inside the media bounding box (`glScissor`) |
| `capas` (labels / flat cards) | full-res labels, 2D cards | 6–9 ms | 2.0 ms | ~0.5–1.5 ms | 1 texture tap + linear edge fade; flat cards = rounded-rect triangle fan (no SDF); shadow/border = same mesh scaled, solid colour |
| `UI` carousel | top bar, name pill, footer | 4 ms | 2.0 ms | ~0.5–1.0 ms | 9-slice: SDF only on the corner quads, solid centre/edges; batched by program (3 programs) |
| `UI` Settings | full panel | **17.9 ms** | 4.0 ms | ~1.5–3 ms | same 9-slice; the carousel is not drawn while Settings is fully open (`so_menu`) |
| total, carousel 3D | | ~21 ms (47 fps) | ≤ 16.6 ms | ~3–5 ms | |

"After (estimate)" = pixels shaded × taps against the device's measured "before"; the PC GPU cannot measure the
Mali. The real numbers come from the device: Settings > Display > Log / Debug = **Complete** writes, every 5 s,
`fps .. cpu .. | 3D .. bg .. comp .. covers .. UI .. ms` to `koukios/koukios.log` (glFinish per stage, only in
that level; Basic/Off do not pay for it).

PC run of the same counters (`python -I tools/bench.py`, relative only, ~0.3 ms floor per stage from glFinish):

| case | 3D | bg | comp | covers | UI | sum |
|---|---|---|---|---|---|---|
| 3D Pixel 4x | 0.5 | 0.5 | 0.3 | 0.2 | 1.2 | 2.7 |
| 3D Pixel 3x | 0.9 | 0.4 | 0.5 | 0.2 | 0.7 | 2.7 |
| 3D Pixel 2x | 0.8 | 0.3 | 0.5 | 0.3 | 0.6 | 2.5 |
| 3D Sharp 1x | 0.7 | 0.5 | 1.0 | 0.4 | 0.9 | 3.5 |
| 3D Smooth SSAA | 0.8 | 0.4 | 2.3 | 0.3 | 0.6 | 4.4 |
| 2D | 0.2 | 0.4 | 0.0 | 0.2 | 0.7 | 1.5 |
| 3D disc (PSX) | 0.5 | 0.3 | 0.3 | 0.2 | 0.4 | 1.7 |
| Settings open | 0.3 | 0.2 | 0.0 | 0.0 | 0.6 | 1.1 |

Ratios that matter on the device: SSAA's composition is ~4.6× Pixel 3x (it upsamples a 2× FBO) — it is the
"quality" option, not the default. Default stays Pixel 3x.

## Decisions

- **Render on demand.** No frame is drawn when nothing moves (the idle sway can be paused: Carousel > pause after 5 s).
- **Outline in the low-res FBO, 8 neighbours.** 4 neighbours left holes where a thin edge becomes isolated pixels.
- **Disc face in the low-res pass.** The disc mesh is a thin rim + hub; the label is the face. Drawing the label
  also into the low-res pass gives a full-disc silhouette → solid outline. The sharp label is drawn on top, inset 1.5%
  around its centre so it never covers the outline.
- **Flat cards (consoles without a 3D model, and 2D mode)**: the cover in a rounded rectangle mesh with the console's
  box proportion (`plano:<w/h>` in `assets/sistemas.txt`): PSP 0.58 (UMD case), Game Gear 0.72, default 0.75.
  Discs in 2D are a ring mesh. No SDF, no stretch: the label packer centre-crops to that proportion
  (shortcut: a few % of crop when a scan's proportion differs from the console's box; per-game proportion would need
  a field per entry in the KLBL pack).
- **Boot cat**: the approved cat (`system/boot/cat_outline.bmp`, peeking from the right). Changes only at the ears
  (`system/tools/gen_bootlogo.py`, which asserts nothing else changed): the right ear's open tip is closed with a round
  arch that continues both sides, and the left ear's square corner (a straight side meeting the top) is redrawn as one
  curve, as the user asked ("não uma reta"). Written on every card type with KoukiOS, the full one included, and by
  **Update the card's system** on a card already written (the original picture is saved in `koukios/original`).
- **English code**: identifiers, comments, logs, file/folder names and config keys are English. Old config keys
  (`paleta`, `escuro`, ...), the old `DESLIGAR` file, `--dados/--raiz` and the old save/cover folders are still
  accepted or migrated once, so existing cards keep working.
- **Log levels**: Off = nothing written, nothing on screen; Basic = errors and important events; Complete = everything
  incl. buttons and ms per stage. Test builds default to Complete, the final build to Basic. Applies immediately.
- **Games launch through `doas /usr/local/bin/appctl`** (as Puppy does): as user `player`, `appctl` alone fails with
  "appd: daemon is not running" (kill -0 on root's pid → EPERM). The SIGUSR1 handler is installed on the first
  lines of `main` (exit 138 before).
- **Captures are automated**: `python -I tools/captures.py` builds a fake /storage (fixture + `roms_falsas`),
  shoots every console in 3D and 2D, every Settings tab, modals, Apps, Power, Customize, and fails on a non-zero
  exit, a missing PNG or bright UI pixels in the outer 8 px.

- **One view list per platform** (`src/view.c`): every carousel lookup goes through it, so sorting, hidden games,
  the Favorites platform (made of favorites from every platform, each item keeps its own media) and the platform
  order share one mechanism. Per-game data lives in `koukios/games.txt`.
- **Playtime**: `playing.txt` is written right before a launch; the next start adds the time since then (capped at
  6 h, in case the device was powered off during the game).
- **Lava lamp**: 6 triangle fans whose alpha fades from centre to rim per vertex (no per-pixel math); ~250k px
  blended, budget 0.8 ms.
- **Background music**: MP3/WAV in `koukios/background-menu`, name order (or Random mode, reshuffled each loop),
  loops; off by default. MP3 via `src/third_party/dr_mp3.h` (v0.7.5, public domain/MIT-0, no SIMD: +40 KB binary).
  Streamed from the card through SDL_AudioStream in the audio callback, mixed under the UI sounds; closed with the
  audio device before a game. Levels like a game: Master x Music, Master x Effects. Tracks turned off are saved as
  `track_off <file>` in config.txt.

- **DS = DSperate** (beebono/DSperate, GPL-3.0), what goodluckOS adopted on main (2026-11-13; no released image has it).
  Cross-built with zig by `system/ds/build_dsperate.py` (no cmake on Windows: it reads the CMakeLists source lists),
  ARMv7 + NEON + the A32 JIT, linked against the image's SDL2; Wayland, Vulkan, RetroAchievements and Wi-Fi off.
  Two GCC-only constructs are fixed in a copy at build time. SELECT is its hotkey modifier (the R36S has no Guide):
  SELECT+START quits. `ds.sh` order: koukios/bin/dsperate, the system's dsperate, RetroArch + desmume2015.
- **Launch script = header + body in two writes.** `cond ? "a" : "b" "c"` joins "b" and "c" before `?:`; with the log
  on, the script lost the game command and every launch returned at once. `tools/test_ds_psp.py` runs the exact
  script the device runs, with stand-in emulators, so this cannot come back silently.

- **DSperate "safe" build (default).** First device test: Mario Kart DS opened, then SIGBUS (exit 135) after 15-48 s at
  the 150cc -> cup transition. Upstream builds ARMv7 with GCC and tests on ARM64 only (no newer commit than 0688b41, no
  issue about ARMv7). With clang, kernels_neon.cpp had 92 and engine2d.cpp 128 NEON accesses with alignment hints
  (`[rN:64/128]`); a hinted access to a misaligned address is a SIGBUS on ARMv7 that the kernel cannot fix. Default build:
  no NEON kernels (DSperate's reference C++ kernels) and `-fno-vectorize -fno-slp-vectorize` (engine2d: 128 -> 5, all
  zero-fills of its own 16-byte-aligned arrays). `--fast` builds the first variant to compare.
- **Crash report inside DSperate** (`system/ds/dsperate_crashlog.c`): installed before main, so DSperate's JIT handler
  passes it every fault that is not its own; signal, si_code (misaligned vs. missing page), pc/lr, instruction, mapping.
  `system/ds/symbolize.py game.log` turns it into a function name with `build/dsperate.debug`.

## Round 3 (2026-11-18)

- **Screen rate.** The R36S panel runs at 56 Hz (DRM mode 640x480@56). With vsync the carousel cannot pass ~55 FPS: the
  "55.1" seen on the device is the ceiling, not a slowdown. The FPS line now reads `fps/Hz` from SDL's display mode and
  is green at >= 95% of the screen's own rate (30 with Max FPS 30). Max FPS "60" is now "Screen max".
- **DS emulator.** Three choices in Settings > System (config `ds_emu`), read by `ds.sh`: DSperate fast (GCC 14.2 Arm
  toolchain, NEON + JIT, `koukios/bin/dsperate`, the default), DSperate safe (clang, no NEON kernels/auto-vectorization,
  `bin/dsperate-safe`) and DraStic. The GCC build was chosen on code, not on FPS: it emits ~1500 NEON accesses with
  alignment hints (clang safe: ~200); if the SIGBUS comes back, the crash report names the instruction and the safe build
  is one setting away. FPS per game must be measured on the device (Log Complete: DSperate's own FPS counter via SELECT+X).
  CPU governor and process priority need root (not available to player); frameskip goes in `koukios/dsperate_args`.
- **DraStic.** Proprietary: never in the repository, the installer or the release. The Studio copies it only from the
  user's own factory image (ext4 `/storage`, read-only) to the user's card, after a warning; an existing `config/` is kept.
- **Volume.** `koukios/v.sh` replaces goodluckOS's `volstep.sh` (system patch: `volume.conf`, same length). At 0% the DAC
  is muted AND the amp (`Speaker Switch`) is turned off, which is what removes the hiss; going up, the amp comes back
  first (no pop) and the user's headphones mode (amp off) is restored as it was. The level lives in `koukios/volume`
  (50 at install, never overwritten by a reinstall) and `launcher.sh` applies it once per power-on, after S40alsa.
- **Clock.** No battery-backed clock is read at boot (logs showed 1970). fake-hwclock style: `koukios/clock` is written at
  start (if the clock is after 2020), before a game, at power-off and every 30 min; the launcher puts it back if later.
  Setting the time needs root: the system patch turns the duplicate `doas` rule `cmd /usr/bin/evsieve` (Puppy and
  apps.puppy call plain `evsieve`, still allowed) into `cmd date`. With a network, the time comes from the `Date:` header
  of a plain-HTTP captive-portal page (busybox has no ntpd and no TLS). Time zone = `TZ` for the carousel and the games.
- **Start with.** `start_with 1` opens Puppy at power-on. Session marks in `/tmp` (RAM): `kouki_booted` (once per boot),
  `kouki_puppy` (the user is in Puppy: a game started there returns there). Puppy's "KoukiOS" entry removes the mark.
  B held at power-on and `koukios/DISABLED` keep working. Puppy left the Apps panel (it stays in the power menu); Apps now
  lists Puppy's own applications (without Reboot/Power off, which are in the power menu).
- **Labels.** Crop only when at least 70% of the picture stays; otherwise the whole cover is fitted on its border colour,
  never stretched (a portrait Genesis/Master System box on a wide label kept only a strip before). Same rule in the Studio
  and `pack_labels.py`. Packs are checked on load: a pack cut short is ignored and logged (the photo of a DS card full of
  colour noise could not be reproduced with the card's packs on the PC; this rules out reading past a damaged file).
- **Game card.** Consoles without a 3D model use our own card: light body in the media colour, the top-right corner cut,
  a deeper lip at the bottom, the cover large and inset in a recessed frame, a 3-layer soft shadow. No Nintendo artwork.
- **Public vs test build.** `sh build.sh installer` = public: Log Basic, no FPS line, language from Windows (Studio, first
  install) or `LANG`. `KOUKI_DEBUG=1 sh build.sh installer` = test build (Log Complete, FPS line, version `-debug`).
- **SD writes (public build, measured on the PC).** Browsing, opening and closing Settings and Inspect: 3 files, 429 B
  (`clock` 12 B, `config.txt` 402 B, `state.txt` 15 B) + the launcher's 2 log lines; nothing per frame. A game adds
  `games.txt`/`playing.txt` (playtime) and `game.log` (Basic: 2 lines, the emulator's output only on failure).

## Round 4 — KoukiOS Manager (2026-11-18)

**Stack, chosen by measurement** (same window: dark background, 6 buttons; open = process start to first paint,
median of 5; memory 1.5 s after opening; this PC: Windows 10, 1366x768):

| Stack | Open | Working set | Exe | Needs installing |
|---|---|---|---|---|
| Win32 in C (zig) | 73 ms | 8.6 MB | 216 KB | nothing |
| **WinForms, .NET Framework 4.8, owner-drawn** | **150 ms** | **25.6 MB** | 6 KB (+ payload) | **nothing (part of Windows 10/11)** |
| WinForms, .NET 10 | 424 ms | 39 MB | 158 KB + runtime | the .NET 10 Desktop Runtime |

Rust (Slint/egui) is not installed here, so it was not measured. .NET Native AOT does not support WinForms or WPF.
Chosen: **.NET Framework 4.8 WinForms, every control drawn by us (GDI+)**. It meets every target with room to spare,
needs nothing installed, and compiles in the card logic already tested in the Studio (`windows/app`: writing, ext4,
patches, labels, saves, DraStic). C would be lighter but means rewriting all of that, plus HTTPS, zip, images and WMI.
Electron/WebView: not used.

**The real Manager** (`windows/manager/tests`, 5 runs, median): opens in **~500 ms**, **~41 MB** working set
(~28 MB private), exe **11 MB**. Almost all of the exe is the embedded KoukiOS package that it installs. The window
code is about 3,000 lines. With **5000 ROMs** on the card, listing takes ~1.1 s on a background thread: the window
stays responsive, and only the visible items are drawn (virtualized grid).

- **Administrator only to write a disk.** The window runs as a normal user. Writing a card, or patching a written
  card's system, starts the same exe elevated as a separate helper (`--helper <pipe> --write|--system`); the helper
  does only that job and reports progress, log and result through a named pipe. If the elevation is refused, nothing
  is written.
- **Languages:** each text is written in the three languages at the place it is used, `L.S(en, pt-BR, es)`, so a
  missing translation does not compile. Switching language is just a repaint. Messages that come from the card logic
  shared with the Studio (`windows/app`) are still in Portuguese; they only show in the status bar.
- **Fonts and layout are in pixels**, so the proportions hold at any Windows scaling. The window starts at the size
  that fits the screen (1366x768 laptops included).
- **Hardware for the estimates:** the carousel writes `koukios/device.txt` (model, SoC, cores, max MHz, RAM, GPU, screen
  with Hz, system) only when it changes. Without that file, the Manager uses the R36S clone values and says so.
- **Estimate:** each emulator has a cost in MHz of one Cortex-A7 core for full speed, and a factor when it uses a second
  thread or the GPU (PSP on a Mali-400 counts x1.5). load = cost / what the device gives. Up to 0.6 is LIGHT, up to 0.95
  MEDIUM, above that HEAVY. On the A33 (4x1.2 GHz): NES/GB/SNES/Mega Drive/PS1 are light, GBA medium, DS (DSperate
  1.01, DeSmuME 1.54) and PSP (2.5) heavy. These are honest estimates, not FPS measurements. A HEAVY emulator always
  gets the closest possible profile (Smooth), and the screen says it will probably stay below full speed.
- **Profiles** write the core options (`.config/retroarch/config/<core>/<core>.opt`) and a per-core RetroArch override
  (`<core>.cfg`); DSperate gets its `[emu]/[video]/[audio]` sections. Every key and value written exists in that core's
  binary on goodluckOS, or in DSperate's documented ini (checked by the tests). **vsync stays off in every profile:**
  the panel runs at 56 Hz, and vsync would hold 60 FPS games at ~55 (8% slower). Smooth = frameskip auto,
  threaded video, more audio buffer. Balanced = frameskip only when behind. Quality = no frameskip, interframe blending
  (GBA), integer scaling (cartridge consoles), audio low-pass, no sprite limit, lower latency. The first change of an
  emulator copies the card's own files to `koukios/manager_backup/<id>/`; Restore puts them back byte for byte, or
  removes ours when there was none. Profiles work on the KoukiOS complete card only: on the factory system these files
  live in the ext4 `/storage` partition, which Windows cannot open, and the Settings tab says so.
- **Saves:** `.srm` and `.sav` hold the same bytes for cartridge saves. `.dsv` = raw + the 122-byte DeSmuME footer.
  "Send to the card" finds the game by name and writes the save in the format and place that card uses:
  `saves/<core>/x.srm` on RetroArch, `roms/nds/x.sav` on DSperate, `drastic/backup/x.dsv` on DraStic. A different save
  already there goes to `koukios/saves_trash` first. Both directions copy and never delete.
- **Diagnostics** reads `game.log` (one block per run) and `koukios.log`. Rules: missing or damaged core (fix:
  reinstall), missing BIOS named (fix: open the BIOS folder; BIOS files cannot be downloaded legally), DS crash
  SIGBUS/SIGSEGV (fix: DSperate safe), out of memory, ROM refused, program not found, carousel frozen, damaged covers
  (fix: rebuild), clock without the system update (fix: update), KoukiOS off (fix: turn on).
- **The old Studio window** (`windows/app/Janela.cs`) is no longer released; its card logic and its tests stay in
  `windows/app`.
