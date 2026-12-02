# Roteiro de teste no aparelho (rodada 3)

Antes, no KoukiOS Studio com o cartão no PC:
1. Aba 2 → **Instalar / Atualizar** (launcher, v.sh, DSperate rápido + seguro, licenças).
2. Aba 2 → **Atualizar o sistema do cartão** (pede administrador; não apaga nada): teclas de volume e relógio.
3. Opcional: aba 2 → **Importar DraStic da sua imagem de fábrica** (só se quiser comparar com o DraStic).
4. Para o teste de DS: aparelho → Y → Tela → Log / Debug: **Completo**.
Se algo cair, traga `koukios\game.log` e `koukios\koukios.log` (partição KOUKIOS).

| # | Teste | Deve acontecer |
|---|-------|----------------|
| 1 | Mario Kart DS (150cc → copa), New Super Mario Bros., Pokémon HeartGold, ~5 min cada | Não cai. SELECT+X abre o menu do DSperate (ligue o FPS dele e anote), SELECT+START volta, R2 troca layout (primeiro as 13 visões do Advanced Drastic, sem contorno, depois as do DSperate), L2 troca as telas |
| 1a | Pokémon (GBA): salvar no jogo, esperar 15 s, sair com **SELECT+START**, abrir de novo; repetir com um jogo de DS | O save novo está lá. `game.log` tem a linha `exited:` depois do jogo (antes, ela faltava) |
| 1f | Aparelho desligado: ligar o carregador | Pode acender por alguns segundos e desliga de novo sozinho (continua carregando). `koukios/boot_source` com bit 0 ligado (ex.: `f5`). Ligar pelo botão com o carregador ligado: abre normal, `boot_source` com bit 0 desligado |
| 1g | Y → Sistema → **Desligar ou reiniciar** | Abre o mesmo menu do botão de energia |
| 1h | Plataforma **Ports** no carrossel; abrir o GAMBIT 21 (com outro port LÖVE em `ports/`, ex.: Balatro/runuts) | O ícone como capa; o jogo abre; SELECT+START volta e o save dele fica |
| 1i | Manager → Ajustes → KoukiOS: marcar "salvar o save do jogo também a cada" 30 min; trocar para 5; desmarcar | `retroarch.cfg` do cartão: `autosave_interval = "1800"`, depois `"300"`, depois `"0"` |
| 1c | FN num jogo do RetroArch (ex.: NES) e num de DS | FN+START sai, FN+X abre o menu do emulador, FN+R1 salva e FN+L1 carrega o estado, FN+R2 acelera segurando, FN+L2 volta no tempo (NES/GB/Mega Drive). SELECT sozinho é só SELECT |
| 1d | Manager → Capas → Capas para: **Puppy**, Baixar: **Label** → Buscar todas; trocar para **Caixa** → Buscar todas; abrir o Puppy | Label do cartucho em `roms\<sistema>\icons`, 192x128, depois a caixa; as capas escolhidas à mão não mudam; o Puppy mostra as capas |
| 1e | Manager → Instalação → **Atualizar o sistema do cartão**, depois ligar o aparelho | O gato do KoukiOS (orelhas arredondadas) na tela de abertura; `koukios\original\bootlogo.bmp` guardou a imagem anterior |
| 1b | Menu de energia: um toque no botão de desligar, soltar | O menu fica aberto e anda com o direcional; outro toque fecha |
| 2 | Se cair: Y → Sistema → Emulador de DS: **DSperate (seguro)** e repetir; depois **DraStic** se importou | `game.log` mostra qual rodou (`run: ...`) e, se cair, o bloco `crash:` |
| 2b | Emulador de DS: **DraStic**, um jogo 3D (Mario Kart DS) | Cores certas logo de cara e sem faixas (sem mexer no "high resolution 3D"). R2 / SELECT+R2 trocam a visão (15), R3 troca qual tela é a grande, SELECT+R3 troca o fundo; sair e abrir outro jogo mantém a escolha. `game.log`: linha `ds.sh: DraStic with libkouki_drastic.so` |
| 3 | Volume: baixar até 0 | Sem chiado nenhum (amp desligado). Subir: volta sem estalo |
| 4 | Volume em 30% → desligar → ligar | Continua em 30% |
| 5 | Menu de energia aberto + toque no liga/desliga (1, 2 e 3 toques) | Abre / fecha / abre; o carrossel nunca reinicia |
| 6 | Y → Sistema → Data e hora: acertar → desligar → ligar | Hora mantida (a partir da hora salva) |
| 7 | Y → Sistema → Iniciar com: Puppy → reiniciar; no Puppy, entrada **KoukiOS** | Liga no Puppy; a entrada volta ao carrossel. Voltar para KoukiOS (padrão) |
| 8 | B (Apps) | Lista os apps do Puppy (System Settings, RetroArch...), sem o Puppy; Puppy fica em Energia → Menu clássico |
| 9 | Contador de FPS (Log Completo) | Mostra `55/56 fps` em verde: 56 Hz é o máximo da tela |
| 10 | Console sem modelo 3D (ex.: Game Gear) e um Mega Drive com capa baixada | Cartão próprio com entalhe no canto; capa inteira, nunca esticada |
| 11 | Se ainda aparecer a label de ruído | Foto + qual jogo + `koukios.log` com Log Completo (linha `labels: ...`) |

# Roteiro anterior (rodada 2)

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

## DS e PSP (KoukiOS completo)

1. Regrave o cartão (aba 1) para levar o `kouki` e o `ds.sh` novos. Ajustes > Tela > Log / Debug: **Completo**.
2. Abra um jogo de DS e um de PSP pelo carrossel; jogue ~10 s. Sair: DS = **SELECT+START** (SELECT+X abre o menu do
   DSperate, onde dá para ligar o contador de FPS); PSP = menu do RetroArch.
3. Confira se voltou ao carrossel. Repita com uma ROM no cartão de dentro e outra no TF-2.
4. Traga `koukios/game.log`. Para cada jogo ele mostra: `check: ... -> caminho` (o programa existe?), `ls -l` da ROM e do core,
   linhas `not found` (bibliotecas que faltam; vazio = tudo certo), a saída `--verbose` do RetroArch e
   `exited: N after S s`. Saiu em 0-1 s = não abriu: a causa está nas linhas logo acima.

## DS: o crash do Mario Kart (rodada 2)

1. Atualize o cartão (aba 2, Instalar/Atualizar) e deixe Log / Debug em **Completo**.
2. Mario Kart DS: 150cc -> escolha de copa -> uma corrida inteira (~10 min). Depois New Super Mario Bros. e Pokemon HeartGold
   (~5 min cada). Em cada um: SELECT+X abre o menu (dá para ligar o contador de FPS), SELECT+START volta ao carrossel.
3. Traga `koukios/game.log`. Se houver `crash:`, rode no PC: `python KoukiOS/system/ds/symbolize.py game.log`.
4. Se ainda cair, para comparar sem recompilar: crie `koukios/dsperate_args` com `--interp` (sem o JIT) e repita a cena.
