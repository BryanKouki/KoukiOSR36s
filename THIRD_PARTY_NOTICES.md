# Third-party notices

KoukiOS (the carousel, its tools and KoukiOS Studio) is free software under the GNU GPL version 3
(`licenses/GPL-3.0.txt`). It includes or ships the works below, each under its own license; the full texts are in
`licenses/` (on the card: `koukios/licenses/`).

| License | Text |
|---|---|
| GPL-3.0 | `licenses/GPL-3.0.txt` (KoukiOS, Cartouche-derived meshes and layout, DSperate) |
| GPL-2.0 | `licenses/GPL-2.0.txt` (desmume2015 core, goodluckOS base) |
| SIL OFL 1.1 | `licenses/OFL-1.1-DepartureMono.txt` (interface font) |
| Public domain / MIT-0 | `licenses/dr_mp3-PublicDomain-MIT0.txt` (MP3 decoder) |
| zlib | `licenses/zlib-SDL2.txt` (SDL2 headers used to build) |

DraStic is proprietary and is never shipped with KoukiOS: KoukiOS Studio can copy it only from the user's own
factory image to the user's own card.

## Details

| What | From | License |
|------|------|---------|
| GB, GBA, NES, Famicom, SNES US/PAL and N64 meshes (`frontend/assets/meshes`) | Cartouche, `app/carousel/media/*`: converted from Godot's format and simplified by `frontend/tools/gen_meshes.py` (QEM); logo decals left out | GPL-3.0 |
| Mega Drive, Master System, DS card, PS1 and Dreamcast meshes | built by `frontend/tools/cartouche_shapes.py`, a port of Cartouche's `shape_geometry.gd`, `box_cart_geometry.gd`, `disc_geometry.gd` and `*_shape.tres` measures (DS card: our own measures in `frontend/tools/media/`) | GPL-3.0 |
| Carousel layout, spring, showcase pose, sway and rest | Cartouche: `carousel_layout.gd`, `shelf_row.gd`, `motion.gd`, `resting.gd`, `appearance.json`, `media_poses.json` | GPL-3.0 |
| System → media map (`frontend/assets/systems.txt`) | adapted from Cartouche's `data/platforms/profiles.json` | GPL-3.0 |
| Cartridge/disc scan indexes (`windows/app/resources/art/*.tsv`) and the label crop measures | Cartouche (`app/data/art`, built from the public LaunchBox Games Database dump; `profiles.json`); the images are downloaded on demand and never stored here | GPL-3.0 (LaunchBox name data; images belong to their owners) |
| MP3 decoder (`frontend/src/third_party/dr_mp3.h`, v0.7.5) | [mackron/dr_libs](https://github.com/mackron/dr_libs), based on minimp3 | public domain or MIT-0 (license text at the end of the file) |
| Interface font (bitmap atlases in `frontend/assets`) | Departure Mono | SIL OFL 1.1 |
| GLES2/Khronos headers | SDL2 | zlib / MIT (Khronos) |
| Nintendo DS core (`desmume2015_libretro.so` in KoukiOS's HOME zip) | [libretro/desmume2015](https://github.com/libretro/desmume2015), commit `422b688`, code unchanged; built by `system/ds/build_desmume.py` | GPL-2.0 (source at the link and commit above) |
| Nintendo DS emulator (`koukios/bin/dsperate` in KoukiOS's HOME zip) | [beebono/DSperate](https://github.com/beebono/DSperate), commit `0688b41`; built by `system/ds/build_dsperate.py`, which lists the clang build fix it applies (a const cast in `render3d.cpp`); two builds: `dsperate` with GCC 14.2 (NEON + JIT, the default) and `dsperate-safe` with clang, without NEON kernels and auto-vectorization (ARMv7 alignment); both with KoukiOS's crash report `system/ds/dsperate_crashlog.c` and KoukiOS's 13 extra layouts (Advanced Drastic's screen positions, `KOUKI_PATCHES` in `build_dsperate.py`: `layout.h`, `layout.cpp`, `settings.cpp`); no other change. KoukiOS ships `installer/goodluck/dsperate.ini` (SELECT as hotkey modifier) | GPL-3.0 (source at the link and commit above) |
| DraStic screen views (`koukios/bin/libkouki_drastic.so`, ours: `system/ds/kouki_drastic.c`) | Screen positions of the 15 views taken from [trngaje/drastic_layout](https://github.com/trngaje/drastic_layout) `bg/640x480/layout.json` (Advanced Drastic), as numbers only; its background images are not used (KoukiOS draws its own) | GPL-3.0 (KoukiOS) |
| LÖVE 11.5 runtime of GAMBIT 21 (`ports/gambit21/love-11.5`, `lib/`) | LÖVE (patched, from the GA36-MB Balatro port: github.com/rincewindcz/ga36-ports, PortMaster) and Debian trixie armhf libraries (LuaJIT, OpenAL, mpg123, modplug, Ogg, Vorbis, Theora); versions and sources in `lib/licenses/SOURCES.txt` | zlib (LÖVE), MIT, LGPL-2.1+, BSD, public domain: texts in `ports/gambit21/lib/licenses` |
| KoukiOS system base (kernel, Buildroot, RetroArch, Puppy, `appctl`) | [goodluckOS](https://github.com/CodeZombie/goodluckOS): its image is turned into KoukiOS by the patch `system/brand/brand.bin` (name, logos and texts only; the source code is goodluckOS's); the image is not redistributed here | GPL-2.0 |
| Boot screen cat (`system/boot`) | drawing provided by the project's author, redrawn as a white outline | by the author |

The rest of the code is original to this project (GPL-3.0). The interface is in the style of the Socket launcher,
with our own code, icons, colours and sounds; nothing of Socket is included.

Not included (and not redistributable): the device's factory firmware, libraries extracted from it, ROMs, BIOS,
game images. Every user uses their own.
