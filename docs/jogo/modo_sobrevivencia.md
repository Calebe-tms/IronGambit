# Modo Sobrevivência

Você tem uma base no meio de um mapa enorme e precisa sobreviver a 10 ondas. O desafio é manter a economia de pé.

## Decidido

| Assunto | Regra |
|---|---|
| Mapa | Planeta deserto: vale redondo de 468 m de ponta a ponta, fechado por paredões, com a base no centro e ataques por todos os lados. É o mesmo de Lab → Mapas |
| Rochas | Mesetas barram passagem e tiro; pedras, ruínas, crateras e postes barram só a passagem. Ficam sempre no mesmo lugar; as jazidas mudam a cada partida. Posições em `data/deserto.json` |
| Plantas | Não barram nada. Somem onde se constrói |
| Câmera | Como em Age of Empires e LoL: mouse na borda da tela, setas ou WASD movem o mapa; botão do meio arrasta; roda dá zoom; botão direito (segurado) ou Q/E gira; F11 alterna a tela cheia |
| Tropas | Andam sozinhas até o inimigo mais próximo. Não há controle de movimento |
| Movimentação | A régua é o soldado (humano com armadura): 3 m/s. Drone 4; aranha 3,3; bastião 2,4; gigante 2,1; coletor 2; tarântula 1,8; Rifleman 2,5; Skitterling 4 |
| Invasores | Nhar'ek: Skitterlings em todas as ondas, de 10 na primeira a 130 na décima; da 3ª em diante vêm Boomstriders, de 1 a 12, que investem em linha reta e atropelam as tropas; da 4ª em diante vêm também Stingwings, de 3 a 16, que voam por cima das muralhas e disparam a própria mão como míssil sem parar de voar, circulando o alvo ([civilizacoes/nharek.md](civilizacoes/nharek.md)) |
| Vorrak | O Quartel produz o Rifleman, que se ajoelha (modo cerco) quando há inimigo a até 13 m ([civilizacoes/vorrak.md](civilizacoes/vorrak.md)) |
| Coletores | Andam sozinhos até o metal mais próximo, carregam e voltam à base ou ao depósito |
| Bunker | Abriga até 8 drones (os grandes não passam pela porta), protege-os e soma o dano de cada um ao próprio tiro |
| Escala | 1 unidade = 1 m. Núcleo 24 × 24 m e 29 m até a antena; torre 6 × 6 m e 13 m; bunker 8 × 8 m e 3,5 m |

## Recursos

| Recurso | Como funciona | Situação |
|---|---|---|
| Metal | Acumula. Vem das jazidas, que se esgotam. Paga construções e cada robô produzido | No protótipo |
| Energia | Fluxo. Núcleo e geradores produzem; fábricas e torres consomem, dentro do alcance da rede. Faltando, tudo fica mais lento | No protótipo |
| Sucata | Cai dos robôs destruídos; os coletores buscam. Paga melhorias | Depois |

## Construções

| Tecla | Construção | Metal | Energia | Função |
|---|---|---|---|---|
| - | Núcleo | - | +20 | Base. Perdeu, acabou. Tem 3 coletores |
| 1 | Gerador | 120 | +30 | Produz energia e estende a rede |
| 2 | Poste | 30 | 0 | Só estende a rede |
| 3 | Depósito | 150 | 0 | Ponto de entrega perto das jazidas; traz 2 coletores |
| 4 | Colmeia | 140 | -10 | 1 drone a cada 4 s (6 de metal) |
| 5 | Ninho | 200 | -12 | 1 aranha a cada 14 s (35 de metal) |
| 6 | Forja | 320 | -20 | 1 gigante a cada 30 s (90 de metal) |
| 7 | Torre | 150 | -8 | Tiro longo e forte |
| 8 | Bunker | 180 | 0 | 8 vagas para drones. Funciona sem energia |
| 9 | Muralha | 10 | 0 | Desvia o inimigo |
| 0 | Quartel | 160 | -10 | 1 Rifleman a cada 8 s (20 de metal) |

Valores em `data/survival.json`; Rifleman, Skitterling, Stingwing e Boomstrider em `data/civ_units.json`; ondas em `sim/Survival.cs`.

## Como se joga

1. São 90 segundos antes da primeira onda e 70 entre as seguintes.
2. O aviso mostra de que lado a próxima onda vem; o minimapa marca o ponto.
3. Construa a até 55 m de outra construção sua.
4. Tropas prontas enchem os bunkers abertos; as demais vão atrás do inimigo.
5. Sem nada escolhido, clique numa fábrica ou torre para desligar, ou num bunker para esvaziar e fechar.
6. Vence quem destruir toda a 10ª onda.

Os robôs antigos (drone, aranha, gigante) ainda podem ser construídos, até os Vorrak terem as próprias unidades.

## A decidir depois de jogar

- [ ] O mapa está do tamanho certo, ou ainda maior? As mesetas ajudam a defesa ou atrapalham?
- [ ] O equilíbrio das ondas e dos preços.
- [ ] Sucata e melhorias entre ondas.
- [ ] Inimigos que caçam geradores e postes.
- [ ] Névoa de guerra e jazidas a descobrir.
- [ ] Escolher quem entra em cada bunker.
- [ ] Controlar o movimento das tropas.
