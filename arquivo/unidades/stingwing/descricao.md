# Stingwing

> Texto que estava na ficha da raça, guardado como era quando a unidade saiu do jogo.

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

