# Roteiro de teste no aparelho (rodada 2)

Antes: **grave o cartão de novo pela aba 1** (o menu de energia e o gato novo moram na partição do sistema).
Depois: aba 4 → **Lista para testar no aparelho** (gera `koukios\ROMS_TESTE.csv`/`.md`) e aba 3 → **Gerar labels**.
Ao terminar, traga do cartão (partição KOUKIOS): `koukios\koukios.log`, `koukios\game.log` e a lista marcada.

| # | Teste | O que deve acontecer | Onde fica a prova |
|---|-------|----------------------|-------------------|
| 13 | Ligar | O gato aprovado, igual, com as pontas das orelhas fechadas | foto |
| 9 | Abrir um jogo de cada console | O jogo abre; ao sair, volta ao KoukiOS (não ao menu clássico) | `game.log` (comando + saída do RetroArch em `--verbose`), `koukios.log` (`appctl launch-application: 0`) |
| 1 | Y → Tela → Log / Debug: Completo; testar Pixel 4x, 3x, 2x, Nítido, Suave | Contador de FPS + tempo de cada etapa (3D, fundo, compor, capas, UI) | `koukios.log` a cada 5 s: `fps ... | 3D ... bg ... comp ...` |
| 1 | Abrir as Configurações | Não deve cair para ~18 FPS (o carrossel atrás não é mais desenhado) | linha de FPS no log |
| 2 | Deixar parado 10 min | O cartucho continua balançando (loop). Para pausar: Y → Carrossel → Pausar animação parada | olhar a tela |
| 3 | Teclas de volume (no carrossel e num jogo) | Indicador de volume no alto; 0% = mudo de verdade | `koukios.log`: `volume key +/- (mixer N%)` e, se o sistema não reagir, `step applied by KoukiOS` |
| 3 | Y → Áudio → Volume do sistema | Muda o volume real (mixer Headphone) | `system volume: N%` |
| 5/10/11 | Toque curto no liga/desliga (no carrossel) | Menu Energia: Desligar / Reiniciar / Menu clássico / Cancelar; Desligar e Reiniciar pedem "Tem certeza?" (padrão Cancelar) | `koukios.log`: `power: short tap`, `power: doas /sbin/poweroff` |
| 5 | Toque curto durante um jogo | Apaga/acende a tela, como antes (o menu ainda não aparece dentro do jogo) | — |
| 12 | Analógico esquerdo / direito no carrossel | Esquerdo: zoom; direito: gira; soltando, volta sozinho em 0,5 s. Ajuste em Y → Controles | `koukios.log`: `axis N raw V (controller/joystick)` (confere o mapeamento da placa) |
| 4 | Sistema DS | Cartão de DS cinza-escuro (não cartucho de GBA); capa sem esticar | foto |
| 6 | Y → Tela → Modo de render: 2D | Só a capa de frente, grande, plana, sem giro | foto |
| 8 | Console sem modelo 3D (ex.: PSP, Game Gear) | Capa num retângulo de cantos arredondados, proporção do console | foto |
| 14 | Y → Tela → Idioma: English, Español, Português | Toda a interface troca na hora, sem texto cortado | foto |
| 15 | Y → Tela → Log / Debug: Desligado; abrir e sair de um jogo | `koukios.log` e `game.log` não crescem | tamanho dos arquivos |
| 16 | Disco (PS1, Sega CD) | Contorno do disco inteiro, sem falhas na borda | foto |
| — | Travou? | Em até 8 s o carrossel fecha sozinho e o launcher tenta de novo (3 vezes) | `koukios.log`: `HUNG: ... in phase ...` |

O que ainda não existe (ver o fim da conversa/`KoukiOS-completo.md`): menu de energia dentro dos jogos, teste automático
que abre cada ROM sozinho, overlays de DS.
