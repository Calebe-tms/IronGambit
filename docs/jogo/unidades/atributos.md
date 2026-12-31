# Atributos das unidades

Para ajustar: diga a unidade, o atributo e o valor novo (ex.: "Casco-duro, giro 60"). Os números estão em `data/units.json` (Lab) e `data/partida.json` (partida de teste). Se mudarem lá, atualize as tabelas daqui.

## O que cada atributo faz

| Atributo | Nome no arquivo | O que faz | Aumentar |
|---|---|---|---|
| Vida | `maxHp` | Quanto dano aguenta | Morre mais devagar |
| Blindagem | `armor` | Tira um valor fixo de cada golpe (mínimo de 1 de dano) | Protege mais, sobretudo contra golpes fracos e rápidos |
| Escudo frontal | `shield` | Parte do dano que some quando o golpe vem de frente, até uns 66° para cada lado (0,85 = 85%). Dano em área ignora | Obriga mais a flanquear |
| Dano | `damage` | Dano de cada golpe | Mata mais rápido |
| Recarga | `cooldownTicks` | Espera entre um golpe e outro, em passos (30 = 1 s) | Ataca **menos** |
| Preparo do tiro | `windupTicks` | Passos carregando cada tiro, com o alvo na mira; soma com a recarga | Ataca menos e dá mais tempo de reação |
| Precisão | `accuracy` | Chance de acertar (1 = sempre). Em dano em área, o erro zera a explosão | Erra menos |
| Chance de crítico | `critChance` | Chance de dano extra (0,05 = 5%) | Críticos mais frequentes |
| Força do crítico | `critFactor` | Multiplica o dano no crítico | Crítico mais forte |
| Alcance | `range` | Distância do golpe, de borda a borda, em metros. Até 1,5 conta como corpo a corpo | Ataca de mais longe |
| Velocidade do projétil | `projectileSpeed` | Metros por segundo até o alvo; o projétil persegue | Dano chega antes |
| Área | `splashRadius` | Raio da explosão em metros (0 = só o alvo) | Pega mais inimigos |
| Velocidade | `speed` | Metros por segundo (0 = parado) | Chega e foge mais rápido |
| **Giro** (novo) | `turnSpeed` | Graus por segundo para virar o corpo. Só atira com o alvo a até 10° da frente; só anda com ele a até 60°. Vazio ou 0 = vira na hora | Reage mais rápido a flanco e troca de alvo |
| Tamanho | `radius` | Raio do corpo em metros: espaço que ocupa, empurrão e facilidade de ser pego por área | Segura mais a passagem, apanha mais em área |
| Voo | `flying` | Passa por cima de rochas e muralhas; corpo a corpo não escolhe como alvo | Sim ou não |
| Munição | `magazine` | Tiros até recarregar o carregador (0 = infinito) | Para menos |
| Tempo do carregador | `reloadTicks` | Passos para recarregar o carregador | Fica **mais** tempo sem atirar |
| Cerco: alcance | `anchorRange` | Com inimigo até essa distância, ajoelha e ganha esse alcance (0 = não tem) | Começa e atinge mais longe |
| Cerco: precisão | `anchorAccuracy` | Precisão enquanto ajoelhado | Erra menos |
| Cerco: preparo | `anchorTicks` | Passos para se firmar | Demora mais a atirar |
| Cura | `heal` | Vida por segundo no aliado mais ferido, a até 10 m. Metade com o Núcleo abaixo da metade | Sustenta mais |
| Vantagem | `strongAgainst`, `strongFactor` | Multiplica o dano contra um tipo de unidade (ninguém usa hoje) | Contra-ataque mais forte |

**Para comparar:** dano por segundo = dano × 30 ÷ (recarga + preparo).

Meia-volta (180°) com giro 90 leva 2 s; com 180, 1 s; com 360, 0,5 s.

## Partida de teste (`data/partida.json`)

| Unidade | Vida | Blind. | Dano | Recarga (+ preparo) | Dano/s | Alcance | Veloc. | Giro | Tamanho | Projétil |
|---|---|---|---|---|---|---|---|---|---|---|
| Herói | 900 | 4 | 30 | 12 | 75 | 11 | 6 | 360 | 0,8 | 40 |
| Rifleman | 350 | 2 | 18 | 18 | 30 | 10 | 5,6 | 240 | 0,6 | 36 |
| Médico (cura 28) | 260 | 0 | 0 | 20 | 0 | 8 | 5,6 | 270 | 0,6 | 20 |
| Guarda | 400 | 2 | 18 | 20 | 27 | 11 | 2,6 | 200 | 0,6 | 36 |
| Torre | 700 | 3 | 36 | 30 | 36 | 17 | 0 | 120 | 1,8 | 40 |
| Skitterling | 60 | 0 | 11 | 24 | 14 | 1,2 | 3,8 | 360 | 0,5 | 20 |
| Saqueador | 90 | 0 | 6 | 24 | 8 | 1,2 | 4,5 | 360 | 0,5 | 20 |
| Stingwing (voa) | 160 | 0 | 24 | 48 + 20 | 11 | 8 | 5 | 300 | 0,6 | 14 |
| Casco-duro (escudo 0,85) | 420 | 2 | 32 | 40 | 24 | 1,5 | 2,8 | 90 | 1,0 | 20 |

Construções sem ataque: Muralha (vida 600, blindagem 4, tamanho 1,3), Núcleo (3000, 3, 5) e Ninho (2500, 2, 4,5).

## Lab (`data/units.json`)

| Unidade | Vida | Blind. | Dano | Recarga (+ preparo) | Dano/s | Alcance | Veloc. | Giro | Tamanho | Projétil |
|---|---|---|---|---|---|---|---|---|---|---|
| Rifleman | 500 | 3 | 22 | 20 | 33 | 10 | 2,5 | 240 | 0,6 | 36 |
| Stingwing (voa) | 220 | 0 | 30 | 48 + 27 | 12 | 9 | 5,5 | 300 | 0,6 | 11 |

Só o Rifleman do Lab usa: precisão 0,85, crítico 5% de 1,5×, munição 30, carregador 90 passos, cerco com alcance 13, precisão 0,95 e preparo 15 passos. O dano por segundo acima não conta erro, crítico nem carregador.
