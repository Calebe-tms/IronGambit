# Nhar'ek

Civilização extraterrestre invasora. Por enquanto é o inimigo das ondas; o jogador não a controla.

## Decidido

| Assunto | Escolha |
|---|---|
| Papel | Invasora |
| Estilo | Insetoide orgânico: magros, muitas pernas, carapaça roxa escura, brilho verde-ácido |
| Unidade básica | Corpo a corpo, bem mais fraca que o Rifleman |

## Unidades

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
| Velocidade | 3,5 m/s |
| Recarga | 48 ticks, mais 27 carregando o tiro (um a cada 2,5 s) |
| Míssil | 11 m/s; persegue o alvo em curva (a curva é só visual) |
| Precisão | 100% |

- Vem a partir da 4ª onda, de 3 até 16 na décima.
- Voa em linha reta até a coisa mais próxima que não seja muralha; só esbarra em quem também voa.
- Aparência: insetoide ciborgue laranja e grafite, dois pares de asas. A cor foge do roxo e verde dos Nhar'ek; repintar é uma decisão em aberto.
- Modelo: matriz do Tripo, guardada fora do repositório; `tools/blender/stingwing.py` gera a versão leve, o esqueleto e as animações (parada no ar, avanço e tiro). O balanço de quem boia vem da captura de movimento CC0 do Quaternius. As asas são batidas por `game/StingwingView.cs`.
- Tiro: segura o punho direito com a outra mão, a mão vira míssil, o disparo dá um tranco no corpo e a mão se refaz. Se perder o alvo antes de carregar, abaixa os braços.

## Desenho do Skitterling (proposta)

- Corpo baixo e fino, seis pernas, cabeça com mandíbulas grandes.
- Do topo se vê a carapaça roxa com uma linha verde-ácido nas costas.
- Pequeno ao lado do Rifleman, para o bando ser lido como massa.

## A definir

- [ ] Mecânica própria dos Nhar'ek
- [ ] Demais unidades
- [ ] Ajustar quantos vêm em cada onda (hoje: 10, 16, 24, 32, 42, 54, 68, 84, 100 e 130)
