# Port do Cartouche → KoukiOS

Fonte: `referencias/open-source/cartouche-main` (GPL-3.0). Mídias (cartuchos/discos) são trabalho do próprio
projeto (GPL-3.0). Consoles são CC-BY-4.0 (atribuição em `ASSETS.md` se usarmos). O KoukiOS fica GPL-3.0.
Godot/GDScript → C11 + GLES2 (runtime) e Python (ferramentas de PC).

## O que portar e para onde

| Cartouche | O que é | Vira no KoukiOS |
|-----------|---------|-----------------|
| `carousel/models/shape_geometry.gd`, `mesh_builder.gd` | biblioteca de geometria: caixa arredondada, chanfro, recesso, furos | `KoukiOS/frontend/tools/gen_meshes.py` (PC) |
| `models/box_cart_shape.gd` + `box_cart_geometry.gd` | cartucho caixa: largura/altura/espessura, cantos, bevel, label em recesso, ranhuras | idem; dimensões dos `*_shape.tres` (Mega Drive, Master System, Switch) |
| `models/disc_shape.gd` + `disc_geometry.gd` | disco: anel, label, espelho, área gravada | idem (PS1, PS2, Dreamcast, GC, Wii, Xbox) |
| `media/*/<medium>_<parte>.res` | malhas assadas (ArrayMesh binário RSRC) de GBA, GB, NES, N64, SNES/SFC, Famicom, já com UV da label | leitor RSRC em Python → `.mesh` quantizado; decimar do orçamento de 5000 tri do Cartouche para ~600 |
| `media/*/medium.tres`, `data/media_poses.json` | tipo de mídia e **pose de vitrine de cada mídia** (posta à mão) | tabela de poses no C |
| `data/platforms/profiles.json` | sistema → mídia (qual cartucho/disco cada plataforma usa) | mapa `es_systems` → mídia |
| `carousel/carousel_layout.gd` | layout: `CENTRE_GAP 1.5`, `SIDE_GAP 0.9`, `SIDE_SCALE 0.6`, `SIDE_FADE 0.35`, `STEP_S 0.16`, repetição ao segurar (0,35 s → ×0,82 → mín. 0,048 s), flutuação `BOB 0.05`, `SWAY 7°` | `carousel.c` (substitui os números à mão do spike) |
| `carousel/resting.gd` | descanso: lento após 2 s, para após 5 s em 1,2 s, só redesenha o que muda | mesma regra no loop (hoje o spike usa 15 s) |
| `launch/insertion.gd`, `game_launch.gd`, `blackout.gdshader` | lançamento: mídia entra no console + blackout | animação de lançamento + shader de íris/blackout em GLSL ES `mediump` |
| `models/label.gdshader`, `solid`, `clear_plastic`, `disc_mirror` | materiais | shaders GLSL ES 1.00 simplificados (toon/matcap; casca pixel-3D, label nítida) |
| `carousel/game_art.gd`, `image_reader.gd` | recorte da label a partir do scan | `tools/pack_labels.py` (PC) |

## Não portar

- Consoles 3D (glb Sketchfab, pesados) na fase 3: a inserção vai para uma silhueta de slot simples. Talvez depois.
- Kotlin/Android (plugin, scraping on-device, RetroAchievements), touch, busca.

## Modo 2D (opção de bateria)

A mesma mídia vira um cartão plano (frente + verso) renderizado da malha portada no PC, com uma tira de borda
para dar espessura. Mesmo layout, mola, balanço e lançamento: só a malha muda (4 triângulos).

## Estado (2026-11-16)

- Feito: malhas assadas (GB, GBA, NES, Famicom, SNES US/PAL, N64) via `godot_res.py`; formas procedurais
  (Mega Drive, Master System, PS1, Dreamcast) via `cartouche_shapes.py`; layout, mola, pose, balanço, descanso.
- Falta: demais discos (PS2, GC, Wii, Xbox, não rodam no A33), switch_card, mapa sistema→mídia do `profiles.json`,
  lançamento (`insertion.gd` + `blackout.gdshader`), GamesLayout por console (hoje: encaixe pela caixa).
