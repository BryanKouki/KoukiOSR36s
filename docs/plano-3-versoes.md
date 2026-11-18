# As três versões (decisão do usuário, 2026-11-16)

| # | Versão | Base | O que é | Estado |
|---|--------|------|---------|--------|
| 1 | **Original** | imagem de fábrica (EmuELEC 4.7, kernel sunxi 3.4, blob libMali/fbdev) | o sistema de fábrica num cartão novo, com as suas ROMs | pronto: KoukiOS Studio aba 1 (sem marcar "Instalar o KoukiOS") + aba 4 |
| 2 | **Original + KoukiOS** | a mesma, com o carrossel antes do ES | o frontend em cima do sistema de fábrica | quase pronto; falta validar no aparelho e a animação com console |
| 3 | **KoukiOS** (sistema próprio) | derivado do **goodluckOS** (GPL-2.0, Buildroot, kernel mainline 7.2, feito para a GA36-MB / A33) | sistema otimizado com o carrossel como launcher, PSP e DS adicionados, gato no boot | carrossel rodando sobre a imagem (`build.sh goodluck`, `instalador/cartao_goodluck`); DS (desmume2015 com JIT ARM), Studio (grava, instala na HOME, gato no boot) e testes no PC prontos; falta teste no aparelho |

## Versão 2: o que falta para terminar

1. Teste no aparelho do pacote atual: B segurado, voltar do jogo, bateria, volume 0, tempos no `koukios.log`.
2. Animação de lançamento com console (como Socket/Cartouche): portar os modelos de console do Cartouche
   (CC-BY-4.0, decimados) e o `insertion.gd`; o cartucho entra no console do sistema e a íris fecha.

## Versão 3: goodluckOS como base

- **Por que:** boot de ~10 s (o de fábrica leva ~50 s), kernel mainline, sistema enxuto em Buildroot; suporta todas as
  variantes da GA36-MB e os dois painéis (o do usuário é o **panel 2**).
- **Vídeo:** kernel mainline usa o driver aberto **Lima** (Mesa) com **KMS/DRM** + GLES 2.0, não o `libMali` fbdev.
  O carrossel é o mesmo código; muda o alvo do build (SDL2 com KMSDRM do goodluckOS) e o sysroot.
- **Launcher:** o KoukiOS substitui o "Puppy" (launcher padrão do goodluckOS) e lança pelo RetroArch dele.
- **PSP e DS (não vêm no goodluckOS), o mais otimizado que for open source e rodar em Cortex-A7 32 bits:**
  - PSP: **PPSSPP** (GPL-2.0), core libretro ou standalone, com GLES 2.0.
  - DS: **DeSmuME 2015** (core libretro, GPL-2.0), o mais leve open source em ARMv7. O melonDS só tem JIT para ARM64,
    o que o deixa lento demais aqui. O **DraStic** é bem mais rápido, mas é freeware fechado. Ele pode ser copiado do
    firmware de fábrica do próprio usuário, para uso pessoal, nunca para o repositório.
- **Boot:** `KoukiOS/sistema/boot/splash.png`, o gato em contorno branco sobre preto, 640x480.
- **Build:** o goodluckOS usa Buildroot em container (Docker/Podman). Neste Windows não há Docker nem WSL, então é
  preciso instalar um dos dois, ou partir da imagem pronta e montar o KoukiOS como overlay em cima dela.

## Versão 3: como o KoukiOS entra no goodluckOS (lido na imagem `goodluck_base_a33_panel2`)

- **Sem mexer na p1 (ext4):** tudo vai na p2 FAT "HOME" (setor 1048576, montada em `/home/player`), que o Windows enxerga.
- **Supervisor:** `S99appd` roda `/usr/local/bin/appctl`, que mantém vivo `LAUNCHER_CMD=/home/player/.local/launcher.sh`
  (original: `exec /usr/bin/puppy`). O nosso `launcher.sh` roda `koukios/kouki` e, quando ele sai, dá `exec /usr/bin/puppy`.
  Sem o binário, com `koukios/DESLIGAR`, segurando B ao ligar ou com START: Puppy. Nunca fica sem launcher.
- **Lançar jogo:** `appctl launch-application 'sh /tmp/kouki_lancar.sh'` mata o grupo do launcher, roda o jogo e reabre o launcher.
- **Sistemas:** blocos `[ARCHIVE]` de `/usr/share/puppy/apps.puppy` e `/home/player/apps.puppy`
  (`ENTRY_DIRECTORIES` com `;`, `ENTRY_EXTENSIONS` sem ponto, `COMMAND=retroarch -L <core> %s`). O KoukiOS lê os mesmos;
  nosso `apps.puppy` acrescenta a entrada "KoukiOS" no Puppy (volta ao carrossel) e o sistema DS.
- **Cores de fábrica:** fceumm, gambatte, genesis_plus_gx, mgba, pcsx_rearmed, **ppsspp** (PSP já vem), quicknes, snes9x2005.
  Falta só o DS.
- **Vídeo:** SDL2 2.32.10 + Mesa 26.1.8 (Lima, KMSDRM). Binário `kouki-glos` linkado contra as libs da própria rootfs.
- **Boot:** U-Boot mostra `bootlogo.bmp` (640x480, 24 bits, 921654 B) da FAT16 "Volumn" no setor 73728. O Studio troca
  esse arquivo pelo `KoukiOS/sistema/boot/bootlogo.bmp` (gato em contorno branco sobre preto), guardando o original.

## Marca: o sistema se chama KoukiOS (pedido do usuário, 2026-11-16)

- `sistema/tools/marca_koukios.py` lê a ext4 da imagem do goodluckOS e gera `sistema/marca/marca.bin`: trocas do
  mesmo tamanho nos blocos de dados de `os-release`, `hostname`, `hosts`, `issue`, nome USB (`S30usb-gadget`) e MTP
  (`umtprd.conf`), descrição do guia no Puppy, título do `glos-setup` ("KoukiOS Setup") e os logos `glos-logo*.png`
  (gato em contorno). Nenhum metadado da ext4 muda. Os créditos do goodluckOS no Puppy ficam (GPL-2.0).
- O Studio aplica o remendo ao gravar, só se o SHA-256 de cada trecho original conferir; a partição HOME vira `KOUKIOS`.

## Referências

- goodluckOS: https://github.com/CodeZombie/goodluckOS (GPL-2.0)
- `referencias/open-source/projeto_soquete_reconstrucao_parcial`: APK do Socket extraído (proprietário, criptografado).
  Serve só de referência de UX; o "igual ao Socket" vem do port do Cartouche.
