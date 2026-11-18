# Instalar o KoukiOS no R36S (GA36, EmuELEC)

Nada de sistema, ROM, save ou BIOS é alterado. O KoukiOS roda **antes** do EmulationStation e, ao sair,
o ES abre como sempre. Tudo pelo cartão no Windows, sem SSH.

## Como funciona

- No boot, o EmuELEC restaura `ROMS/backup/ee_backup_config.tar.gz` se existir (mecanismo oficial de
  backup: `emuelec_autostart.sh` → `emuelec-utils ee_backup restore`) e depois o renomeia para `restored_...`.
- O nosso tar só **cria** `/storage/.config/system.d/emustation.service.d/koukios.conf`, um drop-in do systemd
  que roda `ROMS/koukios/koukios.sh` antes do ES. O `-` no `ExecStartPre` garante que o ES abre mesmo se o KoukiOS falhar.
- `koukios.sh` roda o carrossel em loop. **A** grava o comando do jogo e o carrossel sai (libera toda a RAM e a
  GPU para o emulador), o jogo roda pelo mesmo `emuelecRunEmu.sh` do ES, e o carrossel volta no mesmo jogo.
  **START** sai para o ES. Sair do ES (Quit) volta ao KoukiOS, porque o serviço do ES reinicia sozinho.

## Instalar

1. Monte o pacote no PC: `sh KoukiOS/frontend/build.sh instalador`.
2. Copie o conteúdo de `KoukiOS/instalador/cartao/` (as pastas `koukios/` e `backup/`) para a **raiz** da partição ROMS.
3. (Opcional) Gere as labels a partir do seu scrape, com o cartão no PC (ex.: `E:`):
   `python KoukiOS/frontend/tools/pack_labels.py E:\ E:\koukios\labels`
   Imagens próprias têm prioridade: `E:\koukios\labels_manuais\<sistema>\<nome do arquivo sem extensão>.png`.
4. Ligue o aparelho e espere o ES abrir: nessa primeira vez o drop-in só é instalado.
5. Desligue e ligue de novo: a partir daí o KoukiOS abre antes do ES.

## Controles (por enquanto)

| Botão | Ação |
|-------|------|
| esquerda/direita | troca de jogo (segurar acelera) |
| L / R | troca de sistema |
| A | joga |
| SELECT | 3D ↔ 2D |
| START | vai para o EmulationStation |
| segurar **B** ligando | pula o KoukiOS e abre o ES |

## Desligar ou desinstalar

- **Desligar na hora:** crie um arquivo vazio `DESLIGAR` dentro de `ROMS/koukios/`. O ES abre direto.
- **Desinstalar:** copie `ROMS/koukios/desinstalar/ee_backup_config.tar.gz` para `ROMS/backup/`, ligue uma vez
  (o drop-in vira um arquivo vazio, sem efeito) e depois apague a pasta `ROMS/koukios/`.

## Se algo der errado

O log fica em `ROMS/koukios/koukios.log`, e o do último jogo em `/tmp/kouki_jogo.log`. Traga o `koukios.log` para o PC.
