# KoukiOS — audit (2026-11-17)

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

## Needs the device (and how to prove it)

| Item | Proof on the card (`KOUKIOS` partition) |
|---|---|
| 60 FPS on the Mali-400 | `koukios.log`, every 5 s with Log = Complete: `fps .. | 3D .. bg .. comp .. covers .. UI .. ms` |
| Games open (`doas /usr/local/bin/appctl`) and return to the carousel, every console | `koukios.log`: `appctl launch-application: 0`; `game.log`: command, RetroArch `--verbose` output, `exited: N` |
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
