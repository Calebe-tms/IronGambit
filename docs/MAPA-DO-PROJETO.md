# Mapa do projeto

Onde fica cada coisa no IronGambit.

## Pastas

| Pasta | O que tem |
|---|---|
| `abrir` | Atalhos de dois cliques: **Jogar**, **Lab ao vivo** e **Atualizar executavel** |
| `docs/jogo` | O jogo: [a ideia](jogo/LEIA.md), [primeiro teste](jogo/primeiro-teste.md), `funcionamento`, `racas`, `unidades`, `itens`, `mapas` e [lore](jogo/LORE.md) |
| `docs/tecnicas` | Como fazemos: [estilo](tecnicas/ESTILO.md), [técnicas de mapa e modelo](tecnicas/TECNICAS.md), [guia da prancha](tecnicas/guia-da-prancha.md) |
| `sim` | Regras e cálculos, sem nada de visual |
| `data` | Os números: vida, dano, mapas |
| `game` | Tudo o que aparece na tela |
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

`game` nunca decide o resultado de uma luta; só mostra o que `sim` calculou.

## Regras e cálculos

| Assunto | Arquivo |
|---|---|
| Batalha: andar, mirar, atirar, ajoelhar, voar, dano e morte | `sim/Battle.cs` |
| Teste de uma unidade contra outra em um mapa | `sim/Duel.cs` |
| Partida de teste: ondas, ninhos, economia, squad e ordens | `sim/Match.cs`, `sim/MatchRules.cs`, `data/partida.json` |
| Vale grande da partida | `data/vale.json` (desenhado por `game/mapa/DesertMap.cs`) |
| Território (aba Mapa): base, caminhos, spawners, lugares, colmeia | `data/territorio.json` |
| Visual do território, com a receita da amostra; marcos e miúdos | `game/mapa/SampleGround.cs`, `SampleGround.Territory.cs`, `SampleGround.Landmarks.cs`, `SampleGround.Details.cs` |
| Desenho do território visto de cima | `docs/jogo/mapas/planta-territorio.svg`, `tools/planta.ps1`; no Lab: `game/telas/PlanScreen.cs` e `assets/plantas/` |
| O que barra a passagem no território e os caminhos do herói | `sim/Territory.cs`, `sim/PathFinder.cs` |
| Exploração, sem inimigos: herói, névoa, colmeia sorteada; tela e minimapa | `sim/Explore.cs`, `game/telas/TerritoryScreen.cs`, `game/interface/TerritoryMap.cs` |
| Ficha de uma unidade e a conta do dano | `sim/UnitDef.cs` |
| Tecnologias do hangar (nenhuma por enquanto) | `sim/TechDef.cs`, `data/techs.json` |
| Caminho até o alvo, desviando de obstáculos | `sim/FlowField.cs` |
| Mapa do deserto: o que barra a passagem | `sim/DesertLayout.cs`, `data/deserto.json` |
| Mapa da base: o que há no chão | `sim/SampleMap.cs`, `data/amostra.json` |

## Bonecos

O que cada atributo faz e os valores de hoje: `docs/jogo/unidades/atributos.md`.

Números em `data/units.json` (Lab) e `data/partida.json` (partida de teste). O código e os shaders ficam em `game/unidades`.

| Boneco | Id nos números | Código | Modelo em `assets/personagens` | Gerado por (`tools/blender`) |
|---|---|---|---|---|
| Rifleman (Vorrak) | `rifleman` | `RiflemanView.cs` | `rifleman` | `rifleman*.py` |
| Stingwing (Nhar'ek) | `stingwing` | `StingwingView.cs` | `stingwing` | `stingwing*.py` |

- `tools/blender/animacoes/soldado.glb` empresta animações aos dois geradores: não apague.
- Bonecos provisórios da partida: `SimpleView.cs` (formas simples) e `BuildingView.cs` (construções).
- `UnitModels.cs` liga o id ao código; `TeamLook.cs` cuida das cores do time.
- As texturas ficam ao lado do modelo porque o Godot as extrai ali a cada importação.
- Autores e licenças: `CREDITS.md`, na raiz.

## O que aparece na tela

| Pasta em `game` | O que tem |
|---|---|
| `telas` | Lab (`LabApp.cs`), partida de teste (`MatchScreen.cs`), território (`TerritoryScreen.cs`), planta (`PlanScreen.cs`), palco das unidades (`Showroom.cs`), campo de teste (`TestField.cs`, `FieldMap.cs`), Lab ao vivo, `BattleView.cs` (desenha a batalha) e barras de vida |
| `unidades` | Bonecos, seus shaders e as cores do time |
| `mapa` | Deserto, base e seus prédios de cenário, chão, céu e luz |
| `efeitos` | Tiros, explosões, poeira, destroços e acabamento da luz |
| `interface` | Câmeras, painéis e retratos |

## Cenário

| Assunto | Lugar |
|---|---|
| Rochas, plantas e postes | `assets/cenario/deserto`, reduzidos por `tools/deserto/simplificar.gd` |
| Texturas de chão, rocha, metal e o céu | `assets/texturas` |
| Relevo, rochas e ruínas do deserto | `game/mapa/DesertMap.cs`, `DesertProps.cs`, `DesertBuildings.cs` |
| Mapa da base | `game/mapa/SampleGround.cs`, `amostra_*` e os prédios de `StructureModels.cs` |

## Onde pôr coisa nova

| O que é | Onde vai |
|---|---|
| Boneco | números em `data/units.json`; código e shader em `game/unidades`, ligados em `UnitModels.cs`; modelo em `assets/personagens/NOME`; gerador em `tools/blender`; descrição em `docs/jogo/unidades` |
| Mapa | posições em `data`; visual em `game/mapa`, ligado em `game/telas/FieldMap.cs`; peças em `assets/cenario/NOME` |
| Técnica que funcionou | `docs/tecnicas/TECNICAS.md` |
| Decisão de regra | `docs/jogo/funcionamento` |
| Raça, unidade, item ou planeta | a pasta de mesmo nome em `docs/jogo` |
| História | `docs/jogo/LORE.md` |
