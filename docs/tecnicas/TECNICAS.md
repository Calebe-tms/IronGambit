# O que está dando certo no mapa e nos modelos

Receitas já usadas no projeto, para repetir nos próximos mapas e bonecos. O visual que buscamos está em [ESTILO.md](ESTILO.md); aqui está **como** chegar nele.

| Situação | O que inclui |
|---|---|
| **No jogo** | Mapas do deserto e da base, Rifleman, Stingwing |

Ao descobrir algo que funciona, anote aqui. Ao trocar uma técnica, apague a antiga.

> Exemplos de unidades que saíram do jogo (Boomstrider, enxames) e a Sobrevivência estão em [arquivo](../../arquivo/LEIA.md). As técnicas continuam valendo.

## Mapa

### Base, no jogo

- **Quem manda é a simulação.** O que barra o caminho vem de `data/deserto.json`, lido por `sim/DesertLayout.cs`; o cenário só desenha por cima. Onde se anda, o chão é plano. A barreira passa uns 3 m da rocha desenhada, para ninguém entrar na pedra.
- **Escala real:** 1 unidade = 1 metro.
- **Terreno por fórmula:** a altura de cada ponto sai de `HeightAt` (`game/mapa/DesertMap.cs`): plano no vale, paredão em três patamares, dunas e mesetas ao longe. A malha tem 640 × 640 células, mais finas no centro, e é dividida em blocos de 64 para só desenhar o que aparece.
- **Texturas projetadas no mundo**, sem abrir UV: areia, cascalho e rocha entram pela inclinação e por manchas de ruído (`game/mapa/desert.gdshader`).
- **Mesma cor em tudo:** de cada textura fica só o claro e escuro, e a cor vem da nossa paleta (`luminance_tint`). É o que faz texturas de origens diferentes parecerem do mesmo lugar.
- **Areia em cima das peças:** faces viradas para cima recebem a cor da areia daquele ponto (`game/mapa/scan.gdshaderinc`).
- **Detalhes que contam história:** faixa apagada na estrada, marcas de esteira, laje partida com areia nas fendas, barro nas crateras, camadas de sedimento na rocha.
- **Sombra de nuvens** passando devagar por cima de tudo.

### Peças do cenário, no jogo

- **Modelos escaneados do Poly Haven** (CC0), reduzidos por `tools/deserto/simplificar.gd`: de 250 triângulos na pedrinha a 9.000 no paredão, com texturas de 1K.
- **Ruínas, posto e nave feitos por código** (`game/mapa/DesertBuildings.cs`), com texturas do mesmo acervo.
- **Cada cópia varia** em giro, inclinação, tamanho e tom, e fica um pouco enterrada.
- **Cópias desenhadas em lotes**, por região de 60 m. As miúdas somem ao longe e não fazem sombra.
- **Construir limpa o terreno:** plantas e pedras soltas saem de baixo da construção e voltam em uma partida nova.

### Luz e ar, no jogo

| Item | Valor no deserto |
|---|---|
| Sol | baixo (38°), quente `#ffd8ae`, energia 1,85: a sombra comprida desenha o relevo |
| Luz ambiente | azulada `#8f9ac4`, energia 0,55: contrasta com o sol |
| Contato com o chão | SSAO, raio 2, intensidade 2,5 |
| Imagem final | ACES, exposição 0,92, contraste 1,06, saturação 0,95 |
| Brilho | só acima de 1,2: apenas luzes de verdade brilham |

Névoa leve, areia soprada rente ao chão e bancos de poeira escondem a borda do mundo. As partículas esmaecem perto do chão, sem linha de corte.

### Acabamento da luz, em todas as telas

Fica em `game/efeitos/LightFinish.cs`, nos mapas do campo de teste e no palco das unidades:

- **Luz rebatida:** parte da luz ambiente vem do céu e do chão, então quem está sobre a areia recebe luz quente por baixo. O SSIL (raio 6, intensidade 3) espalha a cor entre peças vizinhas.
- **O céu visto pela luz é outro:** abaixo do horizonte ele tem a cor do chão ao sol. Se for mais escuro que a luz ambiente, as sombras escurecem em vez de clarear; por isso a Amostra o usa com força 3.
- **Reflexo do lugar:** uma sonda fotografa a base uma vez, ao abrir a tela, e o metal espelha chão e rochas. O que for construído depois não aparece no reflexo.
- **Quinas sem serrilhado:** SMAA com MSAA 2x, no lugar do MSAA 4x, e limite de brilho em curvas pequenas.
- **Traço mais fino que um pixel** (vinco e quina gasta, em `spider.gdshader`) alarga até caber em um e enfraquece na mesma medida. Senão, vira pontilhado.
- **Custo**, em 1920 × 1080 numa RTX A4000: +1,8 ms por quadro no mapa Base (8,9 → 10,7) e +3,2 ms no deserto visto do alto (12,7 → 15,9).

O botão **"Acabamento da luz"**, no mapa Base, liga e desliga. Em qualquer tela, `--luz=0` abre sem ele.

Para medir custo, alterne as opções dentro da mesma execução: a placa esquenta, perde velocidade, e execuções separadas não se comparam.

### Novo visual, no mapa Base (a "Amostra")

O princípio: **nada parece colado no chão, porque o chão e a peça trocam informação.** Tudo em `game/mapa/SampleGround.cs` e nos shaders `game/mapa/amostra_*`.

1. **A peça marca o chão.** Uma imagem de 1024 × 1024 guarda quatro marcas, uma por canal: pé das peças, trilha pisada, mato e queimado.
2. **O chão sobe no pé da peça**, como terra que o vento encostou, e cobre a borda reta das lajes.
3. **A peça nasce da cor do chão.** A terra sobe pela base e assenta no topo. Todas usam a mesma função de cor (`ground_color`), por isso sempre combinam.
4. **As unidades também.** `united()`, em `game/mapa/cena_unida.gdshaderinc`, fecha os tons e põe poeira nos pés. Só vale com o mapa Base aberto; nas outras telas nada muda.
5. **Rochas em conjuntos:** uma dominante, quatro companheiras encostadas de um lado só e pedras cada vez menores e mais raras para fora. Um monte com direção, não um círculo.
6. **Clareira livre** no centro, onde se luta. O detalhe fica nas bordas, que também são mais escuras e levam o olho para o meio.
7. **Entulho e mato só onde há motivo:** beira de cratera, pé de construção, borda do piso, volta das rochas. Nunca na trilha.
8. **Duas escalas da mesma textura, uma delas girada**, para a repetição não aparecer de longe.
9. **Cor forte só para o que importa:** cenário em tons fechados; a cor do time banha o chão da base e o verde-ácido, a área dos Nhar'ek.
10. **Caminhos explicam o lugar:** trilhas ligam as portas à estrada, e os cabos ligam o núcleo às construções.
11. **Cada coisa se entende de relance.** Antes de pôr um objeto, responda: o que é e por que está ali? Sem resposta, ele não entra. Hoje o mapa conta uma história: base, estrada com postes, muralha com portão, campo de luta com crateras e um Gigante caído, ninho de onde saem os Nhar'ek (`BuildNest`).
12. **Árvore precisa de copa.** Os troncos secos sem folhas pareciam ossos vistos de cima; agora são palmeiras em grupos, junto das rochas.
13. **Cratera tem três partes:** fundo escuro, borda clara de terra revirada e riscos para fora.
14. **Rocha bem enterrada** (um terço da altura), para não parecer equilibrada no chão.

Luz do mapa Base: sol a 40°, energia 2,1; SSAO 3,2; contraste 1,12; névoa rasa e volumétrica.

O botão **"Peças unidas ao chão"** liga e desliga o tratamento. Comparar assim, na mesma cena, mostra na hora se a mudança ajudou.

### Amostra em um mapa grande, o território (Mapas › Território)

- O mesmo código (`SampleGround`) monta o território: a rocha sobe onde a simulação barra (`sim/Territory.cs`), com os conjuntos na beira e pedras grandes fechando o miolo.
- Chão em blocos; cópias agrupadas por região de 80 m, para só desenhar o que aparece.
- Cada canto com sua cara: cor do chão por região, montes de sucata, canos, colunas ou pedras conforme o lugar, e um marco em cada ponto de exploração (`SampleGround.Territory.cs`, `.Details.cs`, `.Landmarks.cs`).
- Peça solta usa o material que pega a cor do chão. Com o material liso ela fica branca e aparece na névoa.
- Névoa de guerra preta: sem a névoa do ar, e o que não escurece sozinho (postes, marcos) fica escondido até ser visto.
- Estradas principais calçadas; trilhas claras, de terra pisada.
## Modelos

### Três caminhos que funcionaram

| Caminho | Quando usar | Exemplo | Triângulos |
|---|---|---|---|
| **Peças por código**, a partir da prancha | Robôs e máquinas, de placas duras | Rifleman (`tools/blender/rifleman*.py`) | 109.869 / 17.775 / 4.446 |
| **Escultura por código** | Criaturas, de formas orgânicas | Boomstrider (`tools/blender/boomstrider*.py`) | 15.000 |
| **Matriz do Tripo reduzida** | Já existe um modelo 3D pronto e pesado | Corredor (`tools/blender/corredor*.py`), Stingwing (`stingwing*.py`) | 30.000 e 19.999 |

Para os robôs, a prancha precisa seguir o [guia](guia-da-prancha.md): medida que falta vira chute. As matrizes pesadas ficam no Drive, fora do git.

### Escultura por código

Receita do Boomstrider, em `boomstrider_corpo.py`:

1. **Descrever só o lado direito** com tubos que afinam ao longo de curvas, e espelhar.
2. **Fundir com transição suave**, para músculos e pescoço não parecerem canos encaixados. Bocas e cavidades são subtraídas do mesmo jeito.
3. **Virar malha** com grão de 5 mm e reduzir para 15.000 triângulos.
4. **Gravar o detalhe da escultura em texturas:** cor e relevo em 2048, oclusão e rugosidade em 1024.
5. **Calcular o peso dos ossos pela distância** a cada parte do corpo, no máximo quatro ossos por ponto. Ninguém pinta nada à mão.

### Pintura

- **Procedural e depois gravada em textura.** Cada zona (pele, carne, chifre, osso, olho) tem a sua receita.
- **Sujeira nos vãos e desgaste nas quinas**, calculados pela própria forma.
- **Escamas pequenas e com sulco discreto.** Grandes e fundas, parecem paralelepípedo.
- **Pele mais escura e quente do que parece certo no Blender:** no jogo, ela clareia.
- **Partes úmidas ou que brilham com rugosidade alta e pouco reflexo.** Senão, parecem metal.
- **Brilho controlado pelo jogo:** uma máscara diz onde acende, e cada boneco acende na sua hora, como a garganta do Boomstrider.

### Animação

- **Tudo por código**, com ossos em descanso sem rotação: a pose é só o giro de cada um.
- **O pé manda na perna.** Primeiro se define onde o pé toca o chão; joelho e quadril são calculados. O pé não desliza quando o passo combina com a velocidade: 1,52 m/s andando e 3,2 m/s correndo no Rifleman; 4,2 m/s no Boomstrider.
- **A animação segue o relógio da batalha:** pausa e acelera junto.
- **A duração vem da regra:** o Boomstrider se prepara por 24 quadros porque a simulação espera 24 passos.
- **Molas nas partes soltas** (pernas, antenas e corpo da Stingwing): chegam atrasadas, passam do ponto e voltam.
- **Asas com borrão:** cópias da asa giradas para trás dão a impressão de velocidade.
- **Cada um é diferente:** ritmo, tamanho e ponto de partida variam, e o grupo não se mexe em coro.

### Desempenho com muitos bonecos

- **Três malhas por distância** no Rifleman, trocadas a 15 m e a 42 m da câmera. A sombra sai sempre da mais leve.
- **Enxames em um lote só**, com as patas animadas no shader (`game/unidades/SkitterRenderer.cs`, `game/unidades/SwarmRenderer.cs`).

### Leitura na batalha

- **Cada ataque se explica sozinho.** O Boomstrider finca os pés e acende a garganta, depois dispara deixando rastro: dá para entender e reagir.
- **A cor diz a facção:** verde-ácido nos Nhar'ek; verde-oliva, grafite e luz vermelha nos Vorrak.

## Jeito de trabalhar

1. **Rascunho primeiro.** O modo rascunho do Boomstrider levou 9 s por rodada, contra 2 min 27 s da primeira versão completa.
2. **Olhar de vários ângulos**, com `--vistas` e `--poses`, antes de exportar.
3. **Conferir dentro do jogo**, de cima e de longe. A luz do Blender engana.
4. **Conferir em movimento**, no campo de teste do Lab.
5. **Publicar** com `tools/publicar.ps1` e abrir o executável.

```powershell
blender --background --python tools/blender/boomstrider.py -- --ver=PASTA --vistas=frente,lado,cima --rascunho=1
```

## O que evitar

| Não funcionou | O que fazer |
|---|---|
| Peças soltas flutuando (orelha, costelas) | Enterrar metade da peça no corpo |
| Cabeça de boneco alto escondida atrás dos botões do hangar | Afastar a câmera só para ele (`game/telas/Showroom.cs`) |
| Fogo em criatura que cai | Fogo só em máquina (`Burns`) |

## Falta fazer

- [ ] O Rifleman ainda não recebe o tratamento `united()`: no mapa Base, ele fica com as cores de antes.
- [ ] Boomstrider e Stingwing têm uma malha só; medir o desempenho com muitos na tela.
