# Plano KoukiOS (substitui as fases 1+ do PLANO.md onde houver conflito)

Base: o EmuELEC de fábrica continua por baixo (kernel, drivers, RetroArch, cores, PPSSPP, DraStic, scripts).
O KoukiOS troca **o frontend** (EmulationStation → carrossel 3D estilo Socket) e **ajusta** o sistema em volta.
Ganho real vem de: frontend leve (menos RAM e CPU que o ES), boot mais rápido, configs de emulador
afinadas para o A33. Ver `docs/aparelho.md`.

## Ferramentas (PC, Windows, sem instalar nada no sistema)

- **zig** (`zig cc`): compila C para os dois alvos.
  - desktop: `x86_64-windows-gnu`
  - aparelho: `arm-linux-gnueabihf.2.36 -mcpu=cortex_a7`, que fixa a glibc exatamente na versão do aparelho
- **SDL2 devel MinGW**: headers (inclui os de GLES2) + `SDL2.dll` para o build desktop.
  No aparelho linka contra a `libSDL2` 2.0.9 da p7: função nova que não exista lá = erro de link (proteção automática).
- **Blender** (depois): decimar e assar luz nos modelos.

## Fases

| # | Entrega | Pronto quando |
|---|---------|---------------|
| 1 | Toolchain + spike: 1 cartucho girando, fundo de pontos, `--screenshot` no desktop; binário armhf | screenshot ok; binário linka contra a p7; < 300 KB |
| 2 | Integração: lê `es_systems.cfg` + `gamelist.xml`; lança por `emuelecRunEmu.sh`; volta ao frontend | lançar e voltar de GBA/SNES/PSX/PSP/NDS no aparelho |
| 3 | Visual do Cartouche (GPL) portado para GLSL ES 1.00 `mediump`: label, plástico transparente, disco espelhado, blackout do lançamento | screenshots batem com `docs/ref/`; 60 fps no aparelho |
| 4 | Telas: Inspecionar/Customizar, Configurações, paletas, cursor de foco com mola, sons | navegação completa só por controle |
| 5 | "Melhor": configs de emulador (seção 7 do conhecimento), boot direto no KoukiOS, RAM livre medida vs. ES | medições em `docs/medicoes.md` |
| 6 | Instalador/desinstalador com backup; segurar B = ES | instalar, usar, remover e voltar ao estado de fábrica |

## Como testar no aparelho sem Wi-Fi

O SSH está ligado, mas o aparelho não tem rede. Caminho de teste: copiar o binário e um `KoukiOS.sh` para
`roms/ports/` pelo cartão (FAT32, visível no Windows). Ele aparece como item no ES, roda, grava log em
`/storage/roms/koukios.log`, e ao sair volta para o ES. Sem tocar no sistema até a fase 6.

## Riscos

| Risco | Mitigação |
|-------|-----------|
| Mali-400: fill-rate e `mediump` | shaders curtos, sem overdraw em tela cheia, modo 2D de sprites como fallback |
| SDL 2.0.9 antiga | linkar contra a lib real da p7 detecta qualquer API nova |
| RAM provável de 512 MB | orçamento de 30 MB RSS; frontend sai do processo ao lançar o jogo |
| Driver `mali` fbdev sem vsync confiável | medir; se rasgar, usar `eglSwapInterval(1)` + timer fixo |
