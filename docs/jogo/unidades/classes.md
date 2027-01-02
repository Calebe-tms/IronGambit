# Classes das unidades

Cada unidade tem uma classe, que diz o que ela vence e quem a countera. Os dados estão em `data/classes.json`; a classe de cada boneco, em `data/bonecos.json`. Por enquanto, só o Lab mostra.

## Classes puras

Em círculo: **Área → Enxame → Tanque → Assassino → Atirador → Área**.

| Classe | O que faz | Vence | Countera ela |
|---|---|---|---|
| Área | Explosão, alcance médio | Enxame | Atirador |
| Enxame | Muitos, fracos e rápidos | Tanque | Área |
| Tanque | Muita vida, lento | Assassino | Enxame |
| Assassino | Salta ou contorna a linha | Atirador | Tanque |
| Atirador | Tiro forte, longe, um alvo | Área | Assassino |

## Classes cruzadas

Juntam as duas vitórias e são piores em cada uma que a classe pura, ou custam mais. Se as duas classes não são vizinhas no círculo, uma metade cobre a fraqueza da outra e sobra uma fraqueza; se são vizinhas, ficam duas.

| Cruzada | Mistura | Vence | Countera ela |
|---|---|---|---|
| Colosso | Tanque + Área | Assassino, Enxame | Atirador |
| Matilha | Enxame + Assassino | Tanque, Atirador | Área |
| Artilharia | Atirador + Área | Área, Enxame | Assassino, Atirador |
| Caçador | Assassino + Atirador | Atirador, Área | Tanque, Assassino |

As outras seis misturas só ganham nome se uma unidade precisar.

## Bonecos

| Boneco | Classe |
|---|---|
| [Corredor](corredor.md) | Enxame |

## Para depois

- Como o jogador monta o exército: entre as ondas, durante a luta ou os dois.
- Proposta: a vantagem vir do comportamento de cada classe, sem bônus escondido de dano. Ainda não há regra em `sim`.
