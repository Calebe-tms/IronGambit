# Mapa do projeto

Onde fica cada coisa no IronGambit.

## Pastas

| Pasta | O que tem |
|---|---|
| `abrir` | Atalhos de dois cliques: **Jogar**, **Lab ao vivo** e **Atualizar executavel** |
| `docs/jogo` | O jogo: [lore](jogo/LORE.md), [Sobrevivência](jogo/modo_sobrevivencia.md), `civilizacoes` e `unidades` |
| `docs/tecnicas` | Como fazemos: [estilo](tecnicas/ESTILO.md), [técnicas de mapa e modelo](tecnicas/TECNICAS.md), [guia da prancha](tecnicas/guia-da-prancha.md) |
| `sim` | Regras e cálculos, sem nada de visual |
| `data` | Os números: vida, dano, custos, mapa |
| `game` | Tudo o que aparece na tela |
| `assets` | Modelos e texturas prontos |
| `tools` | Scripts que geram os modelos, o executável e o Lab ao vivo |
| `tests` | Testes das regras |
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
| Batalha: andar, mirar, atirar, investir, voar, dano e morte | `sim/Battle.cs` |
| Ficha de uma unidade e a conta do dano | `sim/UnitDef.cs` |
| Sobrevivência: ondas, metal, energia, produção | `sim/Survival.cs` |
| Construções | `sim/Building.cs`, `sim/StructureDef.cs`, `data/survival.json` |
| Tecnologias do hangar | `sim/TechDef.cs`, `data/techs.json` |
| Caminho até o alvo, desviando de obstáculos | `sim/FlowField.cs` |
| Mapa do deserto: o que barra a passagem | `sim/SurvivalMap.cs`, `data/deserto.json` |
| Lutas da aba Amostra | `sim/Skirmish.cs`, `sim/SampleMap.cs`, `data/amostra.json` |
| Batalhas prontas de teste | `sim/Scenarios.cs` |

## Bonecos

Números em `data/units.json` (robôs) e `data/civ_units.json` (Vorrak e Nhar'ek). O código e os shaders ficam em `game/unidades`.

| Boneco | Id nos números | Código | Modelo em `assets/personagens` | Gerado por (`tools/blender`) |
|---|---|---|---|---|
| Rifleman (Vorrak) | `rifleman` | `RiflemanView.cs` | `rifleman` | `rifleman*.py` |
| Skitterling (Nhar'ek) | `skitterling` | `SkitterRenderer.cs` | feito no próprio código | — |
| Stingwing (Nhar'ek) | `stingwing` | `StingwingView.cs` | `stingwing` | `stingwing*.py` |
| Boomstrider (Nhar'ek) | `boomstrider` | `BoomstriderView.cs` | `boomstrider` | `boomstrider*.py` |
| Enxame | `swarm` | `SwarmRenderer.cs` | `enxame` | pronto, de terceiros |
| Gigante | `giant` | `GiantView.cs` | `gigante` | pronto, de terceiros |
| Bastião | `bastion` | `BastionView.cs` | `bastiao` | `bastiao.py` |
| Tarântula | `tarantula` | `TarantulaView.cs` | `tarantula` | `tarantula.py` |
| Soldado | `soldier` | `SoldierView.cs` | `soldado` (só esqueleto e animações) | placas feitas no código |
| Aranha | `spider` | `SpiderView.cs`, `SpiderModel.cs` | feito no próprio código | — |
| Coletor | fica em `sim/Survival.cs` | `CollectorView.cs` | feito no próprio código | — |

- `soldado.glb` também empresta animações ao Rifleman e à Stingwing: não apague.
- `UnitModels.cs` liga o id ao código; `TeamLook.cs` cuida das cores do time.
- As texturas ficam ao lado do modelo porque o Godot as extrai ali a cada importação.
- Autores e licenças: `CREDITS.md`, na raiz.

## O que aparece na tela

| Pasta em `game` | O que tem |
|---|---|
| `telas` | Menu, Sobrevivência, Lab (hangar, arena, mapas, Amostra), Lab ao vivo, e `BattleView.cs`, que desenha a batalha |
| `unidades` | Bonecos, seus shaders e as cores do time |
| `construcoes` | Modelos das construções e o cursor de construir |
| `mapa` | Deserto, cenário da Amostra, chão, céu e luz base |
| `efeitos` | Tiros, explosões, poeira, destroços e acabamento da luz |
| `interface` | Câmeras, painéis, minimapa, barras de vida e retratos |

## Cenário

| Assunto | Lugar |
|---|---|
| Rochas, plantas e postes | `assets/cenario/deserto`, reduzidos por `tools/deserto/simplificar.gd` |
| Texturas de chão, rocha, metal e o céu | `assets/texturas` |
| Relevo, rochas e ruínas do deserto | `game/mapa/DesertMap.cs`, `DesertProps.cs`, `DesertBuildings.cs` |
| Novo visual, em teste | `game/mapa/SampleGround.cs` e `amostra_*` |

## Onde pôr coisa nova

| O que é | Onde vai |
|---|---|
| Boneco | números em `data/civ_units.json`; código e shader em `game/unidades`; modelo em `assets/personagens/NOME`; gerador em `tools/blender`; descrição em `docs/jogo/unidades` |
| Mapa | posições em `data`; visual em `game/mapa`; peças em `assets/cenario/NOME` |
| Técnica que funcionou | `docs/tecnicas/TECNICAS.md` |
| Decisão de regra ou história | `docs/jogo` |
