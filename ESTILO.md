# Estilo do IronGambit

O que faz um desenho parecer "deste jogo". Vale para o jogo e para o lab.

As partes marcadas com **(proposta)** são sugestões: mude o que não gostar.

## Em uma frase

Robôs de guerra pesados e foscos, lutando sozinhos em vilas europeias de guerra, legíveis mesmo vistos de cima e de longe.

## As regras que mais importam

1. **Silhueta antes de detalhe.** Pintado todo de preto, o robô ainda tem que ser reconhecido.
2. **A câmera olha de cima.** O topo do robô é o que o jogador mais vê.
3. **O time se reconhece na hora**, sem ler nada.
4. **Cada robô tem uma função visível**: quem atira longe tem cano longo, quem aguenta dano é largo e baixo.
5. **Máquina que funciona.** Junta tem eixo, perna tem pistão, arma tem de onde receber munição.

## Cenário

A vila é o cenário do Cerco (`data/village.json`) e da arena do laboratório. No Cerco, cada obstáculo é uma construção, entulho ou fonte que cabe no círculo usado pela simulação.

| Item | Como é |
|---|---|
| Lugar | Vila europeia: praça de paralelepípedo, casas de pedra e reboco com telhado de ardósia, igreja, torres |
| Luz | Céu encoberto, luz fria e suave |
| Ar | Névoa cinzenta leve |
| Destaque | Tiros, explosões, luzes dos robôs e a cor dos times sobre o cinza |

O cenário é dessaturado; robôs cinzentos somem nele, então precisam de uma cor forte.

## Cores

| Uso | Cor |
|---|---|
| Time azul | `#2F74E6` |
| Time vermelho | `#CC3A20` |
| Metal escuro | cinza quase preto |
| Metal aparente | cinza médio |
| Luzes e brilhos | laranja ou a cor do time |

**Divisão sugerida por robô:** 60% cor principal, 30% metal escuro, 10% detalhes e luzes. **(proposta)**

## Formas

**(proposta)**

- Chapas retas com quinas chanfradas, sobrepostas em camadas.
- Volumes em cunha e trapézio. Evite esferas lisas e curvas orgânicas.
- Juntas grandes e redondas, fáceis de ler.
- Três tamanhos de detalhe: um volume principal, algumas placas médias, poucas peças miúdas.
- Uma assimetria (antena, lança-foguetes de um lado só) ajuda a dar personalidade.

## Acabamento

**(proposta)**

- Fosco, sem cara de plástico nem de carro novo.
- Desgaste só onde faz sentido: quinas, pés, perto de escapamentos.
- Poeira subindo pelos pés.
- Um número ou símbolo grande por robô, no máximo dois.

## Tamanhos

| Robô | Papel | Raio no campo |
|---|---|---|
| Enxame | Muitos, fracos | 0,45 m |
| Aranha | Médio, tiro rápido | 1,5 m |
| Bastião | Médio, alcance maior | 1,5 m |
| Gigante | Grande, mísseis com área | 1,6 m |
| Tarântula | Muito grande, canhões | 2,4 m |

O Gigante tem cerca de 4,5 m de altura e serve de referência.

## Mapas e estruturas

A referência máxima para mapas e estruturas é **Commandos 3**: construções densas, detalhadas e com tamanho quase realista. Serve de referência de escala e acabamento; os mapas e a arte são nossos.

1 unidade do jogo = 1 metro. As medidas partem de uma pessoa de 1,75 m.

| Elemento | Medida |
|---|---|
| Porta | 1,1 × 2,2 m |
| Janela | 1,0 × 1,3 m, peitoril a 1 m do piso |
| Pavimento | 3 m |
| Casa térrea | 8 × 7 m, cumeeira a uns 5,5 m |
| Sobrado | 10 × 8 m, cumeeira a uns 9 m |
| Casarão de 3 pavimentos | 12 × 9 m, cumeeira a uns 12 m |
| Torre | 4,5 a 5 m de lado, 16 a 22 m com o telhado |
| Muro | 2,5 m de altura |

O Gigante (4,5 m) chega ao segundo pavimento.

## Lista de conferência de um desenho novo

- [ ] A silhueta é diferente de todos os outros robôs?
- [ ] Dá para saber o que ele faz só de olhar?
- [ ] O topo tem interesse visual?
- [ ] Há área grande o bastante para a cor do time?
- [ ] As pernas e juntas conseguem se mexer sem atravessar o corpo?
- [ ] Tem poucos detalhes finos, que somem de longe?

## Ainda a decidir

1. **Cor do time ou pintura própria?** A Tarântula é preta e mostarda, com pouca cor de time; os outros usam a cor do time no corpo. O jogo precisa de uma regra só.
2. **Sério ou estilizado?** Proporções realistas de máquina militar, ou mais exageradas, como um brinquedo?
3. **Que mundo é esse?** Quem construiu os robôs e por que lutam muda os símbolos e o desgaste.
4. **Há facções?** Se cada lado tiver robôs próprios, cada um precisa de formas próprias.

## Referências

Mechabellum como referência de leitura do campo e clima, sem copiar robôs nem arte.
