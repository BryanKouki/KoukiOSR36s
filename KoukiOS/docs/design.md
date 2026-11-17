# Design — o que vamos reproduzir (a partir dos vídeos do Socket)

Fonte: 4 vídeos de demonstração (60 fps). Quadros em `docs/ref/ref_*.png` (fora do Git).
A referência é só para **comportamento e sensação**. Código, malhas, texturas, fontes e sons são nossos ou de licença livre.
Medidas em % da tela, para converter do vídeo 16:9 para os 640x480 (4:3) do R36S.

## Tela principal (carrossel)

**Fundo:** gradiente vertical cinza-claro (topo ~#dcdcdc → base ~#a8a8a8) com grade de pontos brancos
(passo ~8 px, raio ~1 px) rolando devagar na diagonal. Fica no fragment shader de um quad de tela cheia, ou num tile 8x8.

**Item central:**
- Grande, centrado em x=50%, y≈35% da altura.
- Pose 3D de "exposição": yaw ≈ −12°, pitch ≈ +15° (vemos o topo), roll ≈ −4°.
- **Balanço ocioso:** a rotação oscila devagar (±3–4°, período ~3–4 s). Visível em `ref_balanco_idle.png`.
- Sombra suave embaixo.

**Vizinhos ±1:**
- ~60% do tamanho, de frente (sem inclinação), em x≈15% e x≈85%, mesmo y.
- Esmaecidos: dessaturação leve + **fade horizontal para a borda da tela** (alpha → 0 no lado de fora).
- ±2 ficam invisíveis, fora da tela.

**Troca de item (esquerda/direita), ~0,25 s, mola criticamente amortecida:**
- O central encolhe, perde a inclinação e desliza para a posição do vizinho.
- O vizinho cresce, ganha a inclinação e vai para o centro.
- Um novo vizinho entra pela borda com fade. O título troca no meio do caminho.

**Título:** pílula branca arredondada abaixo do item central (y≈62%), com "(A) Nome do jogo" em fonte monoespaçada.

**Barra superior:**
- Esquerda: pílula preta com o relógio.
- Centro: abas de sistema, `[L] … GBC **GBA** ★FAV … [R]`, com o atual em negrito e as abas rolando com L/R.
- Direita: pílula preta com a bateria (sem Wi-Fi no R36S).

**Rodapé:** pílulas cinza com ícone de botão: "(Y) Settings" à esquerda; "(X) Apps" e "(?) Inspect" à direita.

## Animação de lançamento (A), ~1,2 s (`ref_lancamento.png`)

1. **0–0,15 s:** o título some (fade) e o item faz um flip em X (mostra o verso) enquanto sobe para o topo.
2. **0,15–0,45 s:** completa o giro e fica de frente para a câmera, plano, centralizado no alto.
3. **0,45–0,75 s:** desce reto até a base da tela, como se encaixasse num slot. Fica só a borda visível.
4. **0,75–1,2 s:** **íris** preta fechando num círculo centrado na base (no item). No final sobra um círculo
   pequeno com o topo do cartucho e o título. Depois tela preta e o jogo abre.

Barato: a íris é um uniform de raio no shader do quad final (sem stencil).

## Inspecionar / Customizar (`ref_customizar.png`)

- O item vai para a esquerda e gira livre. Painel à direita: "Customize".
- **Material:** dropdown com Default / Opaque / Translucent / Clear / Glitter / Metallic.
- **Cor:** grade de 18 amostras.
- Botão vermelho "(B) Close".
- **Cursor de foco:** um retângulo arredondado que *anda e muda de tamanho* (mola) entre os controles,
  inclusive quando abre o modal. Esse é o detalhe que mais vende a fluidez.
- Modal de lista: título, itens, botão "Close" vermelho, fundo escurecido.

## Configurações (`ref_config.png`)

- Abas à esquerda: Plataformas, Ajustes, Sobre. Sem Feedback, Discord ou Support.
- Lista à direita de linhas "ícone + rótulo pequeno + valor + (v)": Região da label, Estilo de controle,
  Fonte, Paleta, Escala da UI (slider com régua). No R36S não há "Orientação".
- **Paletas:** Default, Pastel e Sepia. Trocar a paleta re-tinge a UI inteira (ver o quadro Sepia).
- Para nós entram ainda o **Modo de render: 3D / 2D** (economia de bateria) e o volume dos sons.

## Estilo das mídias físicas: "pixel-3D" (decisão do usuário, 2026-11-16)

Referência: cena "Fighter jet" no Forge (jato 3D que parece pixel art). Só as **mídias** (cartuchos e discos) usam
esse estilo; a UI (pílulas, texto, painéis) continua nítida em 640x480.

- Os itens são renderizados num **FBO de baixa resolução** (alvo 213x160, ou seja, 1/3 da tela; testar 1/2)
  e ampliados para 640x480 com `GL_NEAREST`. Pixels grandes e nítidos, sem blur.
- **Sombreamento em faixas:** luz quantizada em 3–4 tons por material (toon), em vez de gradiente suave.
  O matcap 32x32 já vem posterizado.
- **Contorno escuro de 1 pixel** (na resolução baixa) em volta da silhueta: passe de borda no shader de
  composição, usando o alpha do FBO, ou a malha invertida levemente inflada.
- **A label (imagem do jogo) NÃO é pixelada** (pedido do usuário): fica nítida em 640x480.
  Passe 1: casca no FBO baixo → ampliação nearest + contorno. Passe 2: a label como um quad 3D com a mesma
  matriz do cartucho, um pouco à frente da face, desenhada em resolução cheia, com culling de face traseira.
- **Sem anti-aliasing** e sem mipmap. A rotação/balanço muda os pixels de forma viva, que é justamente o charme.
- Bônus de desempenho: a Mali-400 pinta ~9x menos fragmentos nos itens. Isso resolve o risco de fill-rate.
- O modo 2D (sprites pré-renderizados) usa o mesmo visual: os sprites são capturas desse FBO.

## Modos de render

- **3D:** malhas reais, luz assada em cor de vértice + matcap 32x32, label em sub-região de 128x128.
- **2D (bateria), implementado:** no início, o próprio renderer desenha frente e verso de cada mídia num
  atlas de 576x216 (72 px por face, mesmo toon e grão do pixel-3D). Cada mídia vira um cartão plano com
  as mesmas matrizes do 3D (mola, pose, balanço), uma camada escura atrás dando espessura, contorno no
  shader e label nítida achatada na frente. Sem FBO por quadro e sem composição de tela cheia.
  SELECT (ou M no PC, `--2d`, `KOUKI_2D=1`) alterna.
- Os dois modos usam render sob demanda: nada muda, nada é redesenhado.

## Paleta default (aproximada dos vídeos)

| Uso | Cor |
|-----|-----|
| Fundo topo / base | #dcdcdc / #a8a8a8 |
| Pílula clara | #f2f2f2, texto #1a1a1a |
| Pílula escura (relógio/bateria) | #111111, texto #ffffff |
| Pílula do rodapé | #cfcfcf |
| Fechar / perigo | #e04848 |
| Destaque | #2bc48a |

## Fontes (OFL, baixar das fontes oficiais)

- Departure Mono (monoespaçada, padrão)
- Space Grotesk (alternativa)
