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
- **Boot cat**: the exact approved cat (`system/boot/cat_outline.bmp`, peeking from the right). The only change: its
  outline was open where the drawing touched its frame (right-ear tip, left-ear side); `system/tools/gen_bootlogo.py`
  closes both with 3 px strokes and asserts nothing else changed.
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
