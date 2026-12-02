# KoukiOS — audit (2026-11-18)

PASS = verified here with the evidence named. DEVICE = only the R36S can prove it; the log line that proves it is named.
NOT DONE = asked for, not delivered yet.

Re-run everything: in `KoukiOS/frontend`: `sh build.sh check`, `python -I tools/captures.py --lang pt-BR|en|es`,
`python -I tools/check_lang.py`, `python -I tools/bench.py`; Windows tool: `dotnet run` in `windows/app/testes`.

## Verified on the PC

| # | Item | Result | Evidence |
|---|---|---|---|
| 1 | Every console (11 in the fixture) in 3D and 2D: renders, exits 0 | PASS | `frontend/build/captures/sys_*.png`, `run.log` |
| 2 | Settings: 8 tabs, their items, modals Anti-aliasing / Log / Language | PASS | `captures/settings_*.png` |
| 3 | Power menu, "Are you sure?", Apps, Customize (material + colors) | PASS | `captures/power*.png`, `apps.png`, `customize*.png` |
| 4 | Safe area: no UI pixel in the outer 8 px top/bottom rows | PASS | `captures.py` check, 46/46 per language |
| 5 | Three languages, live switch, no text overflow | PASS | `captures/en/`, `captures/es/`, `captures/` (pt-BR); `check_lang.py`: 103 keys, specifiers match |
| 6 | Disc outline (PS1, Sega CD) solid | PASS (was FAIL: rim broke into dashes) | `captures/sys_08.png`, `sys_09.png` |
| 7 | Flat cards with the console's box proportion (PSP 0.58, Game Gear 0.72) | PASS | `captures/sys_10.png` (PSP) |
| 8 | Boot cat: the exact approved cat, ear tips closed (110 px added, nothing else changed) | PASS | `frontend/build/bootlogo_ab.png` (before × after + zooms); asserts in `system/tools/gen_bootlogo.py` |
| 9 | Log Off writes nothing; Basic = errors/events; Complete = all incl. buttons and ms | PASS (was FAIL: 4 startup lines with Off) | 0 / 14 / 17 lines in `captures/log0.txt` / `log1.txt` / `log2.txt` |
| 10 | Size budgets: binary ≤ 500 KB, base assets ≤ 320 KB | PASS | `build.sh check`: 130 KB, 277 KB |
| 11 | Windows tool (install, saves, labels, ROM list, factory bootlogo) | PASS | `Testes.cs`: TODOS OK |
| 12 | Per-stage timing exists and is logged | PASS | `tools/bench.py` table in `DECISIONS.md` |
| 13 | Socket features: Favorites platform, hide/unhide games, sort (title, most/recently played, recently added), playtime under the title, L2/R2 fast skip and jump by letter, fill with duplicates, platform reorder (L/R), Open to Favorites, Max FPS 30/60, palettes Forest/Grape/Mono/Ocean/Sunset, lava lamp, music on/off + volume + shuffle + mute all, game description in Inspect | PASS (screens) | `captures/settings_*`, `customize_*`, `favorites_platform`, `lava_lamp*`, `fast_skip_r2`; 63/63 in pt-BR, en, es |
| 14 | Background music: MP3 (dr_mp3, public domain/MIT-0) and WAV in `koukios/background-menu`, name order, loops back to the first; off by default; Audio tab = Master / Music / Effects, Random mode, per-track on/off | PASS on the PC (15 s run: MP3 → WAV → MP3, `music: playing ...`; capture `settings_audio_tracks`) | sound on the device not verified |
| 15 | Dot grid shader linked (u_size precision mismatch made it fail on GLES) | PASS (was FAIL: dots missing) | captures now show the dots |
| 16 | Flat-card proportions after the rename (`card:` prefix length) | PASS (was FAIL: every flat card fell back to 0.75) | `captures/sys_10.png` |
| 17 | Launch script contains the game command | PASS (was FAIL since the Log levels: with the log on, `/tmp/kouki_launch.sh` had only the header, so EVERY game returned to the carousel at once) | `tools/test_ds_psp.py`: "script runs the command" |
| 18 | DS and PSP from KoukiOS on goodluckOS 0.0.1, main (broken `dseperate` block) and main + `dsperate` | PASS on the PC, 39/39 (real carousel, A, the device's exact script, stand-in emulators) | `tools/test_ds_psp.py`, sample `game.log` in the report |
| 19 | ROMs on both cards (`/home/player/roms/x` and `/media/external/roms/x`) | PASS (was FAIL: only the first folder was read) | test: nds = 2 games, one per card |
| 20 | A broken system DS block is replaced by KoukiOS's | PASS | log line `apps.puppy: nds replaced` |
| 21 | DSperate built for the R36S (armhf, NEON, A32 JIT, the image's SDL2); needs only SDL2/libc/libm, glibc <= 2.34 | PASS (static check against the goodluckOS image) | `system/ds/build_dsperate.py`, `elfdeps` |
| 22 | DS uses koukios/bin/dsperate first; SELECT+START quits (dsperate.ini, never overwritten) | PASS on the PC (4 scenarios, 46/46) | `tools/test_ds_psp.py` |
| 23 | Fake ROMs: 2 per console, every console (102 factory, 13 full KoukiOS) | PASS: carousel lists 102 / 13 | `tools/make_fake_roms.py`, captures |
| 24 | Device test 1 (old build): Mario Kart DS opens, SIGBUS (exit 135) at 15 s / 48 s, 150cc -> cup | FAIL on the device | card `koukios/game.log` |
| 25 | "Safe" DSperate: no NEON kernels, no auto-vectorization (220 hinted NEON accesses -> 16 zero-fills of own aligned arrays), crash report linked in | built; device result pending | `system/ds/build_dsperate.py`, asm counts in DECISIONS.md |
| 26 | ds.sh logs exit code + signal name, memory/temperature before/every 2 s/after, swap/zram, alignment trap, last 80 lines, dmesg OOM lines; `dsperate_args` for A/B | PASS on the PC (SIGBUS reproduced with a stand-in, 52/52) | `tools/test_ds_psp.py` |
| 27 | dsperate.ini: SELECT modifier without conflicts; R2 layout, L2 swap; reinstall refreshes only [padhotkeys] | PASS (Studio test) | `Testes.cs` |
| 28 | Power tap with the power menu open closes it; 1/2/3 taps = open/closed/open, the launcher never restarts (one-shot `signal()` killed it with exit 138) | PASS on the PC | `captures/power_1..3.png`, `sigaction` in main.c |
| 29 | DS emulator choice (DSperate fast/safe, DraStic, missing one falls back and is logged) | PASS on the PC, 62/62 | `tools/test_ds_psp.py` |
| 30 | DraStic copied from the user's factory image (ext4 reader in C#), user config kept on re-import | PASS | `Testes.cs` (real `original/r36s.img`) |
| 31 | Volume: 50% at install, 30% survives a reboot over asound.state, 0% = DAC mute + amp off, headphones mode kept | PASS on the PC (stub amixer, 6/6) | `installer/goodluck/v.sh` test in the report |
| 32 | Launcher: Start with KoukiOS/Puppy, Puppy session after a game, Puppy > KoukiOS, B held, DISABLED, clock restore | PASS on the PC (stubs, 9/9) | `installer/goodluck/launcher.sh` test in the report |
| 33 | System patch: volume.conf -> v.sh, doas `date`; applied to a written card without erasing (14 chunks, 2nd run 0, factory image refused) | PASS on an image copy | `brand_koukios.py --apply`, `Testes.cs` |
| 34 | Settings > System (Start with, DS emulator, Date and time, Time zone), Apps = Puppy's applications, About = name/description/author | PASS (screens, 3 languages, 72/72 each) | `captures/settings_tab7*`, `settings_system_*` |
| 35 | Labels: no stretching (crop only if >= 70% stays, else fit), damaged pack ignored and logged | PASS | `Testes.cs`, `pack_labels.fit_label` self-check, truncated-pack run |
| 36 | Original game card for consoles without a 3D model (notch, inset cover, soft shadow) | PASS (screens) | `captures/sys_00.png`, `sys_00_2d.png` |
| 37 | Studio: card connected/none, auto-refresh, card actions off without a card; label finder (fuzzy + aliases, header, CRC/No-Intro, preview, PC image with crop, one pack redone) | PASS offline parts (37/37); online search/CRC download not run here | `Testes.cs`, `windows/app/LabelBusca.cs` |
| 38 | Licenses in `licenses/` + `THIRD_PARTY_NOTICES.md`, on the card (`koukios/licenses`) and in the repo folder | PASS | `installer/card*/koukios/licenses` |
| 39 | Public build: Log Basic, FPS hidden, language from Windows; debug build separate; SD writes 429 B per session | PASS | `DECISIONS.md` |
| 40 | KoukiOS Manager: stack chosen by measurement (C 73 ms/8.6 MB, .NET 4.8 150 ms/25.6 MB, .NET 10 424 ms/39 MB + runtime) | PASS | `DECISIONS.md` round 4 |
| 41 | Manager opens < 1 s, < 60 MB, one portable exe, nothing to install | PASS: ~500 ms, ~41 MB working set, 11 MB exe, .NET 4.8 of Windows | `windows/manager/tests` (5 runs) |
| 42 | Every tab in en / pt-BR / es (21 screens), none blank; live language switch | PASS | `windows/manager/captures/`, tests |
| 43 | 5000 ROMs: listed on a background thread (~1.1 s), virtualized grid | PASS | tests |
| 44 | Saves: .sav/.srm/.dsv conversion (DeSmuME footer), right place per card type, replaced save to the trash | PASS (9 checks) | tests |
| 45 | Diagnostics: SIGBUS from the card's log, BIOS, core, ROM, memory, covers, clock, frozen carousel; normal run = nothing | PASS (7 checks) | tests |
| 46 | Emulator profiles: every key/value exists in the real goodluckOS cores and DSperate's ini; apply keeps user options; restore byte for byte after 2 changes | PASS | tests |
| 47 | LIGHT/MEDIUM/HEAVY from the device (A33: DS and PSP heavy; a 2.4 GHz device runs DS) | PASS | tests |
| 48 | Administrator only to write (separate elevated helper, named pipe) | built; writing a real card not run here | `windows/manager/Helper.cs` |
| 49 | Device hardware recorded by the carousel (`koukios/device.txt`, written only when it changes) | PASS on the PC; device values pending | `frontend/src/device.c` |

## Needs the device (and how to prove it)

| Item | Proof on the card (`KOUKIOS` partition) |
|---|---|
| 60 FPS on the Mali-400 | `koukios.log`, every 5 s with Log = Complete: `fps .. | 3D .. bg .. comp .. covers .. UI .. ms` |
| Games open (`doas /usr/local/bin/appctl`) and return to the carousel, every console (DS: DSperate runs and its FPS on the A33? PSP: PPSSPP) | `koukios.log`: `appctl launch-application: 0`; `game.log`: command, RetroArch `--verbose` output, `exited: N` |
| Volume keys, power tap → power menu, analog sticks | `koukios.log`: `volume key`, `power: short tap`, `axis N raw V` |
| Boot cat on the real screen | photo |

The PC cannot run `appctl`/`doas`/RetroArch for the goodluckOS build, so "game opens" is not verified here.

## Not done yet

| Item | State |
|---|---|
| Rename all code to English | DONE for the frontend (C), tools (Python), shell scripts, folders (`system/`, `installer/`), on-card file names and config keys (old names still read). NOT DONE: KoukiOS Studio (C#) and the two PowerShell scripts |
| KoukiOS Studio (Windows tool) translations | NOT DONE |
| Game info view | Description: DONE (Inspect, from gamelist `<desc>`). Logo and screenshots: NOT DONE (need packing on the PC, no image decoder on the device) |
| Cartridge/disc colors from gameverifying.com | NOT DONE (needs your OK to read the site) |
| Still missing from Socket's list | per-game display name (needs an on-screen keyboard), new-game reveal animation, foil labels, backup/restore setup, loading screen, UI scale; sort is global instead of per platform |
| Diagnostic report on the card (dmesg, evtest, versions) | NOT DONE (only koukios.log/game.log exist) |
