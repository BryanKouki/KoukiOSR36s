# Análise das ferramentas em `PROG/` (as que funcionam)

PowerShell + WinForms, rodando no Windows com o cartão no leitor. Feitas antes do KoukiOS; aqui o que cada uma
faz e onde encaixa no caminho "imagem de fábrica → KoukiOS".

| Ferramenta | O que faz | Qualidade | Papel no KoukiOS |
|------------|-----------|-----------|------------------|
| `gravar-fabrica-8gb.ps1/.bat` | Grava tudo antes da partição de ROMs (1,61 GiB: boot, kernel, sistema, /storage) num cartão de qualquer tamanho; ajusta o MBR ao cartão (inclusive a estendida); confere por SHA-256; troca a assinatura C35A → 55AA; formata só a partição de ROMs | Muito boa: confere a assinatura e o layout antes, pede confirmação digitada (`GRAVAR n`), recusa se a imagem estiver no próprio cartão de destino, e nunca altera o `.img` | **Passo 1** da instalação. Cópia mantida em `KoukiOS/windows/gravar-fabrica.ps1`: serve para cartão de qualquer tamanho e limita a partição de ROMs a 32 GB (limite do FAT32 no `Format-Volume`) |
| `abrir-imagem-fabrica.ps1/.bat` | Recorta o sistema de uma cópia da imagem, extrai com 7-Zip e gera relatórios (arquivos, mapa de emuladores, configs) | Boa; precisa do 7-Zip e de ~6 GB | Substituída por `extrair_original.py` (Python, sem 7-Zip, lê o squashfs LZO e o ext4 direto) |
| `copiar-config-original.ps1/.bat` | Lê a FAT32 de ROMs **dentro** da imagem e copia para o cartão novo a estrutura (pastas, temas, gamelists, BIOS, ícones), sem ROMs, sem sobrescrever nada | Boa e segura | **Passo 2 opcional**: deixa o cartão novo com as pastas e gamelists de fábrica |
| `R36S-Studio.ps1` (2373 linhas, 7 abas) | Backup, decompilar, criar SD (+ correção das 100 ROMs de NES no squashfs), gerenciar ROMs com auto-organização, capas via libretro-thumbnails, temas, otimizar emuladores (escrita em ext4 via C# embutido) | Grande, mas organizada; os pontos de risco (escrita em disco físico, squashfs, ext4) têm verificação | Ferramenta do dia a dia ao lado do KoukiOS; não é necessária para instalar |
| `aplicar-ds-psp-semwsl.ps1`, `aplicar-ds-psp.ps1`, `otimizar_ds_psp.sh` | Ajustes de DraStic e PPSSPP (o `.sh` roda no próprio aparelho) | Superadas pela aba 7 do Studio | Base para a fase "melhor que o original" (configs de emulador) |
| `Backup_Config_DS_PSP_originais/` | Cópia dos originais de `drastic*.cfg`, `ppsspp.ini`, `emuelec.conf`, `retroarch*.cfg` | — | Referência para restaurar |

## Pontos que importam para o KoukiOS

1. **Labels:** a aba 5 do Studio baixa a **caixa** (`Named_Boxarts`) e o **print** (`Named_Snaps`) da libretro-thumbnails,
   compõe a imagem 640x480 do ES e **descarta a caixa** (fica em pasta temporária). Essa caixa é justamente o que o
   KoukiOS quer como label. Mudança pequena no Studio: salvar também a caixa em
   `ROMS/koukios/labels_manuais/<sistema>/<rom sem extensão>.png`. O `pack_labels.py` já dá prioridade a essa pasta.
2. **Instalação sem administrador:** o KoukiOS não precisa da escrita em ext4 do Studio, porque usa o restore
   oficial do EmuELEC (`ROMS/backup/ee_backup_config.tar.gz`). Basta copiar arquivos para a partição FAT32.
3. **Assinatura 55AA:** o `gravar-fabrica-8gb.ps1` deixa o MBR com 55AA para o Windows enxergar a partição de ROMs.
   O próprio script avisa para testar; o aparelho do usuário liga com 55AA (`docs/conhecimento-aparelho.md`).
4. **Hardware:** o `conhecimento-aparelho.md` (seções 8 e 12) concluiu "RK3326"; a análise da p7 mostrou
   **Allwinner A33** (ver `docs/aparelho.md`). As otimizações da aba 7 devem ser revistas com esse limite.
