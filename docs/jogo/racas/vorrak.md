# Vorrak

Primeira civilização do IronGambit. Os vorraks são o povo de um novo planeta.

O jogo é PvM: tower defense com gestão. A civilização é o lado do jogador, contra ondas de monstros.

## Decidido

| Assunto | Escolha |
|---|---|
| Estilo | Militar pesado: blocos chanfrados, blindagem grossa |
| Cores | Verde-oliva e grafite, luzes vermelhas |
| Reconhecimento | Só luzes e símbolo (sem placas na cor do time) |
| Símbolo | Hexágono partido |
| Quem luta | Vorraks em armadura pesada, mais veículos e máquinas grandes |
| Unidades | Pesadas, muito resistentes, pouca mobilidade |
| Geração de unidades | Velocidade média |
| Mecânica própria | Modo cerco |

## Unidades

Os nomes das unidades vorrak são em inglês.

### Rifleman (básica)

> Por enquanto não faz parte do jogo: fica no Lab e na partida apenas para teste, sem ficha.

Fuzileiro barato que segura a linha.

| Assunto | Escolha |
|---|---|
| Arma | Fuzil pesado: alcance médio, tiro constante |
| Defesa | Blindagem básica |
| Modo cerco | Tiro apoiado: ajoelha, ganha alcance e precisão e não anda |
| Munição | 30 tiros, recarrega em 3 s |
| Tipo de dano | Cinético, sem perfuração |
| Crítico | 5% de chance, 1,5 vez o dano |
| Prioridade de alvo | Sempre o mais próximo; o jogador não troca |
| Custo | 20 de metal |
| Tempo de produção | 8 s |

A troca de alvo pelo jogador existe só em algumas unidades, a definir.

Aparência aprovada por prancha de referência: mecha de placas angulosas com as quinas levemente suavizadas, em três tons de verde-oliva acetinado, juntas mecânicas grandes à mostra, pistões de aço polido, visor vermelho em V, ombreiras em placas empilhadas, proporções medidas na prancha, costas todas blindadas (mochila com duas saídas de ar e dois bocais, flancos e lombar em telhas), fuzil longo. Parado, fica na pose da prancha, com o fuzil abaixado ao lado da perna; andando e atirando, segura com as duas mãos. Modelo, texturas e animações saem de `tools/blender/rifleman.py`; dá para girar e ver de perto no Lab, em Bonecos.

Está no jogo, no Lab. Números iniciais, **propostos** e ainda sem ajuste de equilíbrio (o Soldado atual vai entre parênteses):

| Variável | Normal | No cerco |
|---|---|---|
| Vida | 500 (450) | 500 |
| Blindagem | 3 | 3 |
| Dano | 22 (22) | 22 |
| Alcance | 10 m (10) | 13 m |
| Velocidade | 2,5 m/s (3) | 0 |
| Recarga | 20 ticks (20) | 20 ticks |
| Precisão | 85% | 95% |

## Propostas

Ainda não aprovadas.

Como o jogo faz hoje: o Rifleman se ajoelha sozinho quando há inimigo a até 13 m, leva 0,5 s para se firmar e levanta quando ele sai do alcance.

### Modo cerco

A unidade para, se ancora no chão e ganha alcance e blindagem. Enquanto ancorada, não anda.

A definir: quais unidades têm, se é automático ou acionado pelo jogador, quanto tempo leva para ancorar e quanto ela ganha.

### Desenho

- Silhueta larga e baixa, ombros grandes, pés pesados.
- O topo é o que mais aparece: hexágono partido grande nas costas ou nos ombros, com luz vermelha.
- No modo cerco a mudança precisa ser vista de longe: estacas descem, placas abrem, o cano se estende.

## A definir

- [ ] Demais unidades: atiradora, área, caça-grande e colosso
- [ ] Quais unidades deixam o jogador trocar o alvo
- [ ] Aparência do corpo vorrak (tamanho, quantos braços, rosto ou capacete)
- [ ] Construções e torres
- [ ] Modo cerco: continua automático ou o jogador aciona
