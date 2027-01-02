# Nhar'ek

Civilização extraterrestre invasora. Por enquanto é o inimigo das ondas; o jogador não a controla.

> Por enquanto, só o Corredor faz parte do jogo. A Stingwing aparece na partida apenas para teste, sem ficha. O Skitterling antigo e o Boomstrider estão em [arquivo](../../../arquivo/LEIA.md).

## Decidido

| Assunto | Escolha |
|---|---|
| Papel | Invasora |
| Estilo | Feitos de metal líquido, mas com forma definida: nada de líquido andando pelo mapa |
| Mecânica própria | Adaptação: remodelam o corpo quando a situação pede |
| Unidade básica | Corpo a corpo, bem mais fraca que o Rifleman: o [Corredor](../unidades/corredor.md) |

## Unidades

> As unidades abaixo são do conceito anterior (insetoides). Serão substituídas, uma a uma, por fichas em [unidades](../unidades/LEIA.md); o que está no jogo ainda não mudou.

### Skitterling (básica)

O nome é **proposta**. Corre até o alvo e morde. É fraco sozinho e perigoso em bando.

Está no jogo, como a massa das ondas. Números iniciais, **propostos** e ainda sem ajuste de equilíbrio:

| Variável | Skitterling | Rifleman |
|---|---|---|
| Vida | 80 | 500 |
| Blindagem | 0 | 3 |
| Dano | 8 | 22 |
| Alcance | 1 m | 10 m |
| Velocidade | 4 m/s | 2,5 m/s |
| Recarga | 30 ticks | 20 ticks |
| Precisão | 100% | 85% |
| Crítico | Não tem | 5% |
| Munição | Não usa | 30 tiros |
| Tipo de dano | Cinético (mordida) | Cinético |
| Prioridade de alvo | O mais próximo | O mais próximo |

Com esses números, o Rifleman mata um Skitterling em 4 acertos. A blindagem dele reduz cada mordida de 8 para 5.

Não tem custo nem tempo de produção: vem nas ondas.

### Stingwing (voadora)

O nome é **proposta**. Voa e dispara a própria mão, que vira um míssil e depois se refaz. Decidido: voa, ataca à distância, passa por cima das muralhas e qualquer unidade ou torre consegue acertá-la.

| Variável (proposta, sem ajuste de equilíbrio) | Valor |
|---|---|
| Vida | 220 |
| Blindagem | 0 |
| Dano | 30 |
| Alcance | 9 m |
| Velocidade | 5,5 m/s |
| Recarga | 48 ticks, mais 27 carregando o tiro (um a cada 2,5 s) |
| Míssil | 11 m/s; persegue o alvo em curva (a curva é só visual) |
| Precisão | 100% |

- Vem a partir da 4ª onda, de 3 até 16 na décima.
- Voa em linha reta até a coisa mais próxima que não seja muralha; só esbarra em quem também voa.
- Aparência: insetoide ciborgue laranja e grafite, dois pares de asas. A cor foge do roxo e verde dos Nhar'ek; repintar é uma decisão em aberto.
- Modelo: matriz do Tripo, guardada fora do repositório; `tools/blender/stingwing.py` gera a versão leve, o esqueleto e as animações (parada no ar, avanço e tiro). O balanço de quem boia vem da captura de movimento CC0 do Quaternius. As asas são batidas por `game/unidades/StingwingView.cs`.
- Tiro: segura o punho direito com a outra mão, a mão vira míssil, o disparo dá um tranco no corpo e a mão se refaz. Se perder o alvo antes de carregar, abaixa os braços.
- Combate: não para para atirar. Como um inseto, arranca para outro ponto em volta do alvo, freia, paira devagar e arranca de novo, cada uma com lado, distância e ritmo próprios. Mantém espaço das companheiras.
- Corpo: aponta para onde voa; a cabeça acompanha o alvo, e o tronco gira na hora de atirar. Pernas, braços e antenas ficam para trás nas arrancadas e balançam nas freadas. Voa baixo quando rápida e sobe ao frear.
- Asas: batida ampla no esforço e curta ao planar, com borrão (`game/unidades/stingwing_borrao.gdshader`).
- Atingida, leva um solavanco na direção do tiro; ao morrer, cai girando e soltando fumaça até o chão.
- Variação: altura, batida de asas, tamanho, balanço e mistura de duas poses (parada e avanço) são diferentes em cada uma; só visual.

### Boomstrider (investida)

O nome é **proposta**. Corre sobre lâminas e, de longe, agacha, enche os dois jatos das costas e investe rompendo a barreira do som. Referência visual: um vídeo do Instagram (@marcondes.ai) enviado pelo dono do projeto; o modelo foi esculpido do zero, por código.

| Variável (proposta, sem ajuste de equilíbrio) | Valor |
|---|---|
| Vida | 420 |
| Blindagem | 1 |
| Dano da garra | 26, a cada 28 ticks |
| Alcance | 1,2 m |
| Velocidade | 4,2 m/s |
| Investida | de 6 a 20 m do alvo, a 24 m/s, 110 de dano em cada um que atropela |
| Preparo e descanso | 24 ticks agachado; 6 s até poder investir de novo |

- Vem a partir da 3ª onda, de 1 até 12 na décima.
- A direção trava na largada: quem sai da frente escapa. Atropela robôs pequenos e segue; para em construções, muralhas, pedras e robôs grandes. Não acerta quem voa.
- Só investe com o caminho livre: muralha na frente obriga a dar a volta ou a derrubá-la na garra.
- Aparência: marfim escamado, bico e crista, olhos pretos, ouvidos em favo, três garras por mão, pés em lâmina curva e dois jatos de carne nos ombros. Foge do roxo dos Nhar'ek; só a garganta dos jatos acende em verde-ácido ao encher, que é o aviso da investida.
- Modelo, texturas e animações: `tools/blender/boomstrider.py` (15 mil faces). No jogo: `arquivo/unidades/boomstrider/codigo/BoomstriderView.cs`. Dá para ver tudo no Hangar do Lab, com o botão Investida.

## Desenho do Skitterling (proposta)

- Corpo baixo e fino, seis pernas, cabeça com mandíbulas grandes.
- Do topo se vê a carapaça roxa com uma linha verde-ácido nas costas.
- Pequeno ao lado do Rifleman, para o bando ser lido como massa.

## A definir

- [ ] Cores (*proposta*: mercúrio escuro com núcleo verde-ácido)
- [ ] Demais unidades
- [ ] Ajustar quantos vêm em cada onda (hoje: 10, 16, 24, 32, 42, 54, 68, 84, 100 e 130)
