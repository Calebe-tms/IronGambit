# Boomstrider na ficha dos Nhar'ek

> Texto que estava na ficha da raça, guardado como era quando a unidade saiu do jogo. A descrição completa está em [descricao.md](descricao.md).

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

