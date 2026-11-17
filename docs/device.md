# Aparelho (fase 0): resultado da análise da imagem de fábrica

Fonte: `original/r36s.img`, extraída com `KoukiOS/sistema/tools/extrair_original.py`
em `original/extraido/` (p7 = sistema, p8 = /storage). Complementa `docs/conhecimento-aparelho.md`.

**Aparelho do usuário:** R36S clone, placa **GA36-MB V1.2 20260416**, tela **panel 2**; imagem de fábrica `GA36-UDT-ARKOS-TF-R-20260825`.

## Decisões

| Pergunta | Resposta | Evidência |
|----------|----------|-----------|
| Qual GPU? | **Mali-400 MP (Utgard)**, não o Mali-G31 do RK3326 | log do RetroArch: `Vendor: ARM, Renderer: Mali-400 MP`, `fbdev_mali` |
| GLES2 viável? | **Sim**: OpenGL ES 2.0 + EGL 1.4 sobre **fbdev** (não KMSDRM) | mesmo log: `GLES version = 2`, `EGL version: 1.4` |
| Chip / arquitetura | **Allwinner A33** (sun8i, 4x Cortex-A7 ~1,2 GHz, Mali-400 MP2), userland **ARMv7 32 bits** (hard-float). **Não é RK3326**: a conclusão das seções 8/12 do `conhecimento-aparelho.md` estava errada | `ee_arch`=`A33`; todos os ELF (`retroarch`, `emulationstation`, `libc`, `PPSSPPSDL`) são 32-bit ARM; módulos `gpio-sunxi.ko`, `disp.ko`, `lcd.ko`, `mali.ko`, `udt_joystick.ko`; build em `build.EmuELEC-A33.arm-4` |
| glibc alvo | **2.36** | `usr/lib/libc.so.6` |
| SDL2 | **2.0.9** (antiga), drivers de vídeo `mali` ("Mali EGL Video Driver") + dummy; áudio alsa/pulseaudio | `usr/lib/libSDL2-2.0.so.0.9.0` |
| EGL/GLES | `libEGL`, `libGLESv1_CM` e `libGLESv2` são links para `libMali.so` (blob Utgard fbdev) | `_links.txt` da p7 |
| RAM | **a confirmar** (A33 costuma ter 512 MB) | só com `free -m` no aparelho |
| Como o sistema lança jogo | `emuelecRunEmu.sh %ROM% -P%SYSTEM% --core=%CORE% --emulator=%EMULATOR% --controllers=...` | `es_systems.cfg` (105 sistemas, todos assim) |
| Como entrar antes do ES | drop-in `/storage/.config/system.d/emustation.service.d/*.conf` (o systemd 252 deste build lê `/storage/.config/system.d`); instalado pelo restore de `ROMS/backup/ee_backup_config.tar.gz`. O `custom_start.sh` está **comentado** no `emuelec_autostart.sh` | `libsystemd-shared-252.so`, `emuelec_autostart.sh`, `emuelec-utils` |

## Consequências para o KoukiOS

1. **Rodar todos os emuladores:** o frontend não emula nada. Ele lê o `es_systems.cfg` e os `gamelist.xml`
   e chama `emuelecRunEmu.sh` com os mesmos argumentos que o ES usaria, mantendo inclusive o core e
   o emulador escolhidos por sistema/jogo. Assim roda tudo o que o original rodava, por definição.
2. **GPU Mali-400 MP2 é bem mais fraca que a G31:**
   - Fragment shader **só tem `mediump`** (sem `highp` no fragment). UV e cores cabem; cálculo de posição no fragment não.
   - Cada textura dependente custa caro. Matcap e label já são 1 leitura cada: ok.
   - Overdraw é o gargalo. Fundo de pontos em um quad, itens opacos antes do blend, nada de tela cheia com blend em camadas.
   - 640x480 a 60 fps com ~5 objetos de 500 triângulos é folgado para essa GPU. O risco está no fill, não nos vértices.
   - O RetroArch perdeu 1015 de 11537 quadros (9%) no CPS1 com vídeo em thread. O CPU é fraco: o frontend
     precisa ficar ~0% parado e liberar tudo ao lançar o jogo (sair do processo ou dormir sem contexto GL).
3. **Vídeo por fbdev**, não KMSDRM: SDL2 2.0.9 com `SDL_VIDEODRIVER=mali`. Usar só a API do SDL 2.0.9
   (nada de `SDL_GetTicks64` nem de outras funções 2.0.18+).
4. **Cross-compile:** alvo `arm-linux-gnueabihf`, glibc <= 2.36, `-mcpu=cortex-a7 -mfpu=neon-vfpv4 -mfloat-abi=hard`.
   Linkar contra a `libSDL2` e a `libMali` da p7 (sysroot = `original/extraido/p7-system`).
5. **Melhor que o original, de verdade:** o chip não muda. O ganho vem de um frontend leve no lugar do
   EmulationStation (boot mais rápido, mais RAM livre para o emulador) e de configs de emulador ajustadas
   (já mapeadas no `conhecimento-aparelho.md`, seção 7). Com Cortex-A7 e Mali-400, PSP/N64/DC/Saturn continuam pesados.

## Sistema (EmuELEC 4.7-Nexus_devel_20260825, "ArkOS 2.0" na tela)

- `boardType=g80`, `system.version=GA36-UDT-ARKOS-TF-R-20260825`, SSH ligado, `global.maxperf=1`.
- RetroArch 1.17.0: `video_driver=gl`, `video_threaded=true`, vsync, 3 swapchain images, áudio sdl2 64 ms.
- Controle: `micro_gamepad`, GUID `190000006d6963726f5f67616d657000`.
- Backlight: `/sys/class/backlight/backlight/` **não existe** (erro no `odroidgoa_utils.sh`): o script de brilho é de outra placa.
- Logs: `/storage/.config/emuelec/logs/` (`emuelec.log`, `es_log.txt`).
