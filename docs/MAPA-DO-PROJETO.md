# Mapa do projeto

Onde fica cada coisa no IronGambit.

## Pastas

| Pasta | O que tem |
|---|---|
| `abrir` | Atalhos de dois cliques: **Jogar**, **Lab ao vivo** e **Atualizar executavel** |
| `docs` | [A ideia do jogo](LEIA.md) e este mapa |
| `docs/mecanicas` | As regras gerais: planeta, base, exploração, squad, progressão, atributos, classes e habilidades. Não citam raça nem unidade |
| `docs/conteudo` | O que existe no mundo: `racas`, `unidades`, `itens`, `mapas` e [lore](conteudo/LORE.md) |
| `docs/tecnicas` | Como fazemos: [estilo](tecnicas/ESTILO.md), [técnicas de mapa e modelo](tecnicas/TECNICAS.md), [guia da prancha](tecnicas/guia-da-prancha.md), [referência do Mechabellum](tecnicas/referencia-mechabellum.md) |
| `sim` | Regras e cálculos, sem nada de visual |
| `player` | O banco de dados de quem joga (SQLite) e o que fica guardado nele, sem nada de visual |
| `data` | Os números: vida, dano, mapas |
| `game` | O que o jogo mostra: batalha, mapas, bonecos, efeitos e peças de interface |
| `lab` | O IronGambit Lab, a ferramenta de ver e testar. Usa `game`; `game` nunca usa `lab` |
| `assets` | Modelos e texturas prontos |
| `tools` | Scripts que geram os modelos, o executável e o Lab ao vivo |
| `tests` | Testes das regras |
| `arquivo` | O que saiu do jogo: não compila e não vai no executável. Ver [LEIA](../arquivo/LEIA.md) |
| `build` | O executável gerado; não vai para o git |

O motor é o Godot 4.8, instalado fora do projeto. A configuração dele fica em `project.godot` e `export_presets.cfg`, na raiz.

## Como as partes conversam

```text
data (números) → sim (calcula a batalha) → game (desenha o que aconteceu) ← assets (modelos)
                                                                              ↑
                                                                     tools/blender (gera)
```

`player` guarda as escolhas do jogador em `%APPDATA%\Godot\app_userdata\IronGambit\jogador.db`; `game` e `lab` leem e mudam por `PlayerData.Profile`.

`lab` fica por cima de `game`: mostra os mesmos bonecos e batalhas em telas de teste. `game` nunca decide o resultado de uma luta; só mostra o que `sim` calculou.

## Regras e cálculos

| Assunto | Arquivo |
|---|---|
| Batalha: andar, mirar, atirar, voar, dano e morte | `sim/Battle.cs` |
| Teste de uma unidade contra outra em um mapa | `sim/Duel.cs` |
| Teste de ataque do Corredor contra o alvo escolhido | `sim/AttackDrill.cs`, `lab/testes/AttackScreen.cs` |
| Números das construções (alvos do teste de ataque) | `data/construcoes.json` |
| Território (Mapas › Território): base, caminhos, spawners, lugares, colmeia | `data/territorio.json` |
| Desenho do território visto de cima | `docs/conteudo/mapas/planta-territorio.svg`, `tools/planta.ps1`; no Lab: `lab/mapas/PlanScreen.cs` e `assets/plantas/` |
| O que barra a passagem no território e os caminhos do herói | `sim/Territory.cs`, `sim/PathFinder.cs` |
| Exploração, sem inimigos: o Corredor, névoa, colmeia sorteada; tela e minimapa | `sim/Explore.cs`, `game/telas/TerritoryScreen.cs`, `game/interface/TerritoryMap.cs` |
| Ficha de uma unidade e a conta do dano | `sim/UnitDef.cs` |
| Lista única dos atributos, com nome e formato (Lab, comparação e fichas) | `sim/UnitAttribute.cs` |
| Leitura de tudo o que está em `data` | `sim/GameData.cs`; o jogo usa por `game/dados/GameFiles.cs` |
| Cores da interface, dos times, das raças e do mapa | `game/interface/Palette.cs` |
| Regras padrão conferidas por teste | código: `tests/StandardsTests.cs`; documentos: `tests/DocsTests.cs` |
| O que é de quem joga: apelidos, cor do esquadrão e tecnologias escolhidas | `player/PlayerProfile.cs`; o jogo usa por `game/dados/PlayerData.cs` |
| Estrutura do banco do jogador e como ela muda sem perder dados | `player/PlayerDatabase.cs`, testado em `tests/PlayerTests.cs` |
| Cadastro dos bonecos (raça, papel, classe, se está no jogo) | `data/bonecos.json` |
| Classes, o que cada uma vence e quem a countera (só o Lab mostra) | `data/classes.json`, explicadas em `docs/mecanicas/classes.md` |
| Ações e habilidades de cada boneco e as animações que usam | `data/animacoes.json` |
| Processo de criar unidade | `.claude/skills/nova-unidade/SKILL.md` |
| Conferência dos bonecos e tabelas geradas das fichas | `tools/fichas.ps1`, `tests/UnitSheetTests.cs` |
| Impressão digital dos modelos, feita por `tools/publicar.ps1` e `tools/versionar.ps1` | `data/modelos.json` |
| Tecnologias dos bonecos (nenhuma por enquanto) | `sim/TechDef.cs`, `data/techs.json` |
| Caminho até o alvo, desviando de obstáculos | `sim/FlowField.cs` |
| Mapas em 2D: o território pintado no chão, e a bancada de teste | `game/mapa/FlatMap.cs` e `flat.gdshader` |
| Regras de controle da câmera, iguais em todas as telas | `game/interface/RtsCamera.cs`; mover e zoom, também da Planta: `game/interface/MapControls.cs` |
| Teclas do programa inteiro (F11) | `game/interface/AppKeys.cs` |
| Peças de interface: textos e botões, lugares e painéis, campos e escolhas | `game/interface/Ui.cs`, `Ui.Layout.cs`, `Ui.Inputs.cs` |
| Janela por cima da tela (ficha, imagens) | `game/interface/ModalWindow.cs` |
| Base das telas com batalha: relógio, câmera, efeitos, barras de vida | `game/telas/BattleScreen.cs` |
| Névoa em imagem, para o chão e os mapas | `game/mapa/FogTexture.cs` |

## Bonecos

O que cada atributo faz, como se explora e como se countera: `docs/mecanicas/atributos.md`. As regras das habilidades especiais: `docs/mecanicas/habilidades.md`.

Números em `data/units.json`. O código e os shaders ficam em `game/unidades`.

| Boneco | Id nos números | Código | Modelo em `assets/personagens` | Gerado por (`tools/blender`) |
|---|---|---|---|---|
| Corredor (Nhar'ek) | `corredor` | `CorredorView.cs` | `corredor` | `corredor*.py`, da matriz em `assets-originais/corredor` |
- `tools/blender/animacoes/soldado.glb` emprestava animações aos geradores arquivados.
- As imagens de referência das unidades ficam em `docs/conteudo/unidades/imagens`, com o id do boneco no começo do nome; o Lab as mostra.
- Construções: `BuildingView.cs`.
- Versões guardadas: `assets/versoes/BONECO/vN` (modelo, números, ficha e, em `fonte`, os geradores e o código visual da época). Só `tools/versionar.ps1` mexe ali.
- `RawView.cs` toca as animações do arquivo sem o código do boneco.
- `UnitModels.cs` liga o id ao código, e "id@N" à versão N; `TeamLook.cs` cuida das cores do time.
- As texturas ficam ao lado do modelo porque o Godot as extrai ali a cada importação.
- Autores e licenças: `CREDITS.md`, na raiz.

## O que aparece na tela

| Pasta em `game` | O que tem |
|---|---|
| `telas` | `BattleScreen.cs` (base das telas com batalha), `BattleView.cs` (desenha a batalha), `Bars.cs` (barras de vida), `TerritoryScreen.cs` e `Automation.cs` (verificação automática) |
| `unidades` | Bonecos, seus shaders e as cores do time |
| `mapa` | Os mapas em 2D, o chão da bancada de teste, a luz e as construções das unidades |
| `efeitos` | Tiros, explosões, poeira, destroços e acabamento da luz |
| `interface` | Câmeras, teclas, peças de interface, janelas, retratos e a paleta de cores |
| `dados` | A leitura dos arquivos pelo Godot e as escolhas de quem joga |

| Pasta em `lab` | O que tem |
|---|---|
| (raiz) | `LabApp.cs` (módulos e barra de cima), `LiveReload.cs` e `LabState.cs` (Lab ao vivo) |
| `bonecos` | `Gallery.cs` (filtros), `Showroom.cs` e `Showroom.Panels.cs` (palco e painéis), `Stage.cs`, `StageActor.cs`, `SheetView.cs` e `Markdown.cs` (ficha), `Catalog.cs` (cadastro e versões) |
| `mapas` | `PlanScreen.cs` (a planta) |
| `testes` | `TestField.cs`, `AttackScreen.cs`, `AssetScreen.cs` |

## Cenário

| Assunto | Lugar |
|---|---|
| Rochas, plantas e postes (hoje só na tela Assets) | `assets/cenario/deserto`, reduzidos por `tools/deserto/simplificar.gd` |
| Texturas de chão, rocha, metal e o céu | `assets/texturas` |

## Onde pôr coisa nova

| O que é | Onde vai |
|---|---|
| Boneco | números em `data/units.json`; cadastro em `data/bonecos.json`; código e shader em `game/unidades`, ligados em `UnitModels.cs`; modelo em `assets/personagens/NOME`; gerador em `tools/blender`; ficha em `docs/conteudo/unidades/ID.md` |
| Mapa | posições em `data`; pintura 2D em `game/mapa/FlatMap.cs` |
| Tela com batalha | `game/telas`, ou `lab/testes` se for só para testar, herdando de `BattleScreen` |
| Ferramenta do Lab | `lab`, na pasta do módulo |
| Peça de interface | `game/interface/Ui.Layout.cs` (lugar) ou `Ui.Inputs.cs` (campo, escolha, medidor) |
| Técnica que funcionou | `docs/tecnicas/TECNICAS.md` |
| Decisão de regra geral | `docs/mecanicas` |
| Raça, unidade, item ou planeta | a pasta de mesmo nome em `docs/conteudo` |
| História | `docs/conteudo/LORE.md` |
