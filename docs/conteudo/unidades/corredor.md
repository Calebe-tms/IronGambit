# Corredor

Unidade básica dos [Nhar'ek](../racas/nharek.md). Modelo da ficha: [_modelo.md](_modelo.md).

## 1. Nome

**Corredor** (provisório). Id sugerido nos dados: `corredor`. Ocupa o lugar do Skitterling.

## 2. Conceito

Um caçador de metal líquido solidificado: quadrúpede baixo, magro e rápido, que vem em bando. Fraco sozinho. Corre direto para o alvo e, quando encontra uma muralha, **remodela as patas da frente em ganchos e sobe**.

- **Classe:** Enxame ([classes](../../mecanicas/classes.md)). Vence Tanque; Área o countera.
- **Papel:** massa das ondas, corpo a corpo, bem mais fraco que o Rifleman.
- **Aparece:** desde a primeira onda, que só tem Corredores.
- **O que o jogador sente:** "a muralha sozinha não segura".
- **Regra da raça:** tem forma definida. O metal só fica líquido na parte que está mudando, por um instante.

## 3. Atributos

Os valores em uso vêm de `data/units.json`. A tabela é gerada por `tools/fichas.ps1`; não a edite. O que cada um faz está em [atributos](../../mecanicas/atributos.md).

<!-- gerado:numeros -->
| Atributo | Valor |
|---|---|
| Vida | 60 |
| Blindagem | 0 |
| Dano normal | 11 |
| Intervalo de ataque | 0,8 s |
| Preparo | 0,2 s |
| Alcance | 1,2 m |
| Projétil | não usa |
| Área | 0 m |
| Velocidade | 7 m/s |
| Arranque | bote de até 3 m, uma vez |
| Giro | 360°/s |
| Tamanho (raio) | 0,5 m |
| Peso | 60 |
| Voo | não |
| Cura | 0/s |
<!-- /gerado:numeros -->

Decididos, mas ainda não estão no jogo:

| Atributo | Valor |
|---|---|
| Escudo completo | 0 |
| Escudo frontal | 0 |
| Dano especial | nenhum |
| Munição e recarga | não usa (corpo a corpo) |
| Alcance mínimo | 0 |
| Visão | 8 m |
| Chão e ar | ataca só o chão |
| Prioridade | o mais perto |
| Impacto | 0 |
| Quantidade | 12 por esquadrão |
| Custo | a decidir |
| População | a decidir |
| Nível | melhorias a decidir |

- **Como explorar:** cercar Tanques em bando, saltar em Atiradores e entrar escalando a muralha.
- **Como counterar:** Área, blindagem, um Tanque no caminho, Atordoar ou Lentidão contra o bote, e atirar enquanto ele sobe.

Faltam decidir: custo, preço para liberar, vagas de população, melhorias de nível, velocidade escalando e quantos vêm por onda.

### Habilidades

Nenhuma ([regras](../../mecanicas/habilidades.md)). O bote é o arranque dele, não uma habilidade.

## 4. Aparência

Tudo aqui é *proposta* até a imagem ser aprovada.

- Quadrúpede esguio, corpo baixo e alongado, na altura da cintura do Rifleman.
- Cintura fina, peito estreito e pernas longas, com pouco volume de músculo.
- Cabeça grande em relação ao corpo.
- Patas da frente mais longas e fortes que as de trás, com três garras curvas.
- Cabeça em cunha, sem olhos, com mandíbula robusta e presas curvas.
- Dorso com placas sobrepostas, como escamas grandes, da nuca à cauda.
- Cauda longa e forte, grossa na base, com placas e ponta em lâmina.
- Juntas finas, onde o metal parece mais fluido.
- Metal líquido solidificado: mercúrio escuro, quase negro, liso e reflexivo.
- Um núcleo verde-ácido no peito, visível também por uma fenda no dorso.
- Sem tecido, carne, parafusos, cabos ou peças mecânicas.

### Prompt de imagem

```text
Crie a arte de conceito de uma criatura alienígena original para um jogo de
estratégia visto de cima.

Corpo:
- Quadrúpede predador, baixo, comprido e muito esguio.
- Cintura fina e peito estreito, com pouco volume de músculo.
- Pernas longas e secas; as dianteiras um pouco mais longas e fortes.
- Três garras curvas em cada pata.

Cabeça:
- Muito grande em relação ao corpo.
- Comprida, em formato de cunha, com o focinho pontudo.
- Sem olhos.
- Mandíbula robusta, entreaberta, com presas curvas.

Cauda:
- Muito longa e forte, do tamanho do corpo.
- Grossa na base, afinando até uma ponta em lâmina.
- Coberta de placas e levantada, equilibrando o peso da cabeça.

Dorso:
- Placas grandes sobrepostas, como escamas pontudas, da nuca até a cauda.

Material e cores:
- Metal líquido que endureceu: liso, polido e reflexivo, cor de chumbo
  escuro.
- Formas fluidas, como músculos esculpidos em mercúrio.
- Linha verde-ácido brilhante no meio do dorso.
- Núcleo verde-ácido brilhante no peito.
- Sem carne, sem tecido, sem parafusos, sem cabos, sem armas.

Imagem:
- Em pé nas quatro patas, vista de três quartos, virada para a esquerda.
- Corpo inteiro no quadro, inclusive a ponta da cauda.
- Arte de conceito semirrealista, silhueta forte.
- Fundo cinza claro liso, sem cenário e sem texto, luz uniforme.
```

### Prompt das vistas para modelagem

Use depois de aprovar a imagem. Anexe-a no chat, envie o primeiro prompt e peça uma vista por mensagem.

Primeiro, o lado (a vista que fixa o desenho):

```text
A imagem anexada é uma criatura original de um jogo. Preciso das vistas
técnicas dela para modelagem 3D, uma imagem por vez. Mantenha exatamente o
mesmo desenho, proporções, placas, cores e detalhes verdes.

Regras para todas as vistas:
- Vista ortográfica, sem perspectiva.
- Em pé, parada, as quatro patas apoiadas no mesmo chão e um pouco
  afastadas.
- Pose simétrica, mandíbula fechada.
- Cauda reta para trás, sem curvar para os lados.
- Corpo inteiro no quadro, com margem, inclusive a ponta da cauda.
- Fundo cinza claro liso, sem cenário, sem texto, sem sombra projetada.
- Luz uniforme, sem brilho estourado; partes escuras claras o bastante
  para enxergar a forma.
- A maior resolução possível.

Comece pela vista do LADO ESQUERDO, exatamente a 90 graus.
```

Depois, um de cada vez:

```text
Agora a vista de FRENTE, exatamente de frente. Mesma criatura, mesma escala
e mesma altura do chão, do dorso e da cabeça que na vista de lado.
```

```text
Agora a vista de TRÁS, exatamente de trás. Mesma escala e mesmas alturas. A
cauda aponta para a câmera; mostre as patas traseiras e a largura do
quadril.
```

```text
Agora a vista de CIMA, exatamente de cima, cabeça para a esquerda. Mesmo
comprimento da vista de lado, da ponta do focinho à ponta da cauda.
```

Detalhes de perto:

```text
Agora um detalhe da CABEÇA, de lado e de frente, sem perspectiva, com a
mandíbula aberta, mostrando presas e interior da boca.
```

```text
Agora um detalhe de uma PATA DIANTEIRA e de uma PATA TRASEIRA, de lado e de
cima, mostrando as juntas e as três garras.
```

Folha de referência, anexando todas as vistas aprovadas. Serve para conferir e apresentar; para modelar, guarde também cada vista em seu arquivo.

```text
Monte uma folha de referência de personagem (model sheet) usando as imagens
anexadas. Não redesenhe nem altere a criatura: apenas recorte, alinhe e
organize as imagens.

Layout, em formato horizontal 16:9:
- Linha de cima: lado esquerdo, frente e costas, na mesma escala e sobre a
  mesma linha de chão.
- Linha de baixo: vista de cima (no mesmo comprimento da vista de lado),
  detalhe da cabeça e detalhe das patas.
- No canto, amostras de cor: chumbo escuro, cinza do reflexo e verde-ácido.

Regras:
- Fundo cinza claro liso.
- Título "CORREDOR" no topo e um rótulo pequeno em cada vista: LADO, FRENTE,
  COSTAS, CIMA, CABEÇA, PATAS.
- Nada cortado nem sobreposto.
- A maior resolução possível.
```

A **forma escaladora** (patas da frente em ganchos) fica para depois que o modelo normal estiver aprovado.

## 5. Comportamento e adaptação

*Proposta.*

| Gatilho | O que muda | Quanto dura | Como o jogador vence |
|---|---|---|---|
| Primeiro alvo no chão a até 3 m | Salta direto da corrida (0,43 s); o golpe sai no contato | Uma vez por Corredor | Sair de perto durante o voo, ou pôr um Tanque na frente |
| Muralha entre ele e o alvo | Patas da frente viram ganchos e ele escala | Cerca de 1 s para mudar; volta ao normal ao descer | Atirar enquanto muda ou sobe: não ataca e está lento |

- O bote e a corrida já valem no jogo: 7 m/s (12% para mais ou para menos em cada um), serpenteando de leve.
- Depois do primeiro salto, encostado no alvo, morde sem saltar.
- Sem muralha no caminho, nunca se transforma.
- Muitos escalando o mesmo trecho não se empilham: cada um usa um espaço.

## 6. Silhueta e escala

- Baixo, comprido e de pernas abertas: o contrário do bloco em pé do Rifleman.
- De cima se reconhece pelo V das placas no dorso e pela linha verde.
- Escalando, o corpo fica vertical e os ganchos aparecem acima da muralha.

## 7. Animações

O que o jogo usa hoje (gerado de `data/animacoes.json`):

<!-- gerado:animacoes -->
| Ação ou habilidade | Animação no modelo | Momento do efeito |
|---|---|---|
| Parado | Idle | nenhum |
| Andar | Walk | nenhum |
| Correr | Run | nenhum |
| Atacar | Attack | no fim do preparo, quando a boca fecha |
| Bote | Leap, Land | no contato, ao fim do salto |
| Destruir | sem animação própria: o boneco some com um efeito feito pelo jogo | nenhum |
<!-- /gerado:animacoes -->

A lista completa pretendida, com os prompts de referência:

Os prompts servem para gerar vídeos de **referência de movimento**; a animação do jogo é feita por código. Anexe a imagem aprovada em todos.

Comece cada prompt com este bloco:

```text
Use a criatura da imagem anexada, sem mudar o desenho. Câmera parada, de
lado, corpo inteiro no quadro, fundo cinza claro liso, sem cortes, sem
texto. O corpo é metal sólido: não derrete nem vira poça, a não ser onde o
pedido disser.
```

| # | Animação | Duração | Repete |
|---|---|---|---|
| 1 | Surgir | 1,0 s | Não |
| 2 | Parado | 2,0 s | Sim |
| 3 | Corrida (e trote) | 0,5 s (0,7 s) | Sim |
| 4 | Ataque de garra | 0,8 s | Não |
| 5 | Ataque de mordida | 0,55 s | Não |
| 5b | Bote: saltar e aterrissar | 1,0 s | Não |
| 6 | Virar escalador | 1,0 s | Não |
| 7 | Escalar | 0,8 s | Sim |
| 8 | Passar o topo e descer | 1,0 s | Não |
| 9 | Voltar ao normal | 0,6 s | Não |
| 10 | Levar dano | 0,3 s | Não |
| 11 | Morrer | 1,2 s | Não |

### 1. Surgir

```text
A criatura está enrolada e compacta no chão e se desdobra: primeiro as
patas, depois o tronco e por último a cabeça. Termina em pé, e o núcleo
verde acende. 1 segundo.
```

### 2. Parado

```text
Em pé nas quatro patas, atenta. Respiração sutil, cabeça varrendo devagar
de um lado para o outro, cauda oscilando, uma leve ondulação percorrendo as
placas do dorso. Movimento em ciclo perfeito de 2 segundos.
```

### 3. Corrida

```text
Galope rápido e baixo, como um felino: as patas traseiras empurram juntas,
o corpo estica no ar e as dianteiras aterrissam. Cabeça estável apontada
para a frente. Corre no lugar, sem sair do quadro. Ciclo perfeito de 0,6
segundo.
```

### 4. Ataque de garra

```text
Recua o peso para as patas traseiras, ergue uma pata dianteira e desce um
golpe diagonal rápido com as três garras. Volta à posição inicial. A
preparação é bem visível e o golpe é seco. 0,8 segundo.
```

### 5. Ataque de mordida

```text
Encolhe o pescoço, dá um bote curto para a frente com a mandíbula aberta,
fecha com força, sacode uma vez e recua. 0,8 segundo.
```

### 6. Virar escalador

```text
De frente para uma parede, a criatura para. Só as patas dianteiras ficam
líquidas por um instante: o metal escorre, se alonga e endurece em dois
ganchos longos e curvos. O núcleo verde brilha mais forte durante a
mudança. O resto do corpo continua sólido. 1 segundo.
```

### 7. Escalar

```text
Com as patas dianteiras em forma de ganchos, sobe uma parede vertical,
alternando um gancho e outro, com as patas traseiras empurrando. Corpo
colado à parede. Movimento com esforço, em ciclo perfeito de 0,8 segundo.
```

### 8. Passar o topo e descer

```text
Chega ao topo da parede, prende os dois ganchos na borda, puxa o corpo para
cima, salta para o outro lado e aterrissa agachada nas quatro patas. 1
segundo.
```

### 9. Voltar ao normal

```text
Já no chão, os dois ganchos ficam líquidos por um instante e voltam a ser
patas com três garras. A criatura se sacode e se prepara para correr. 0,6
segundo.
```

### 10. Levar dano

```text
Recebe um tiro no flanco: o corpo dá um solavanco, abre uma cratera no
metal com ondulações em volta, e a cratera se fecha sozinha. 0,3 segundo.
```

### 11. Morrer

```text
O núcleo verde pisca e apaga. As pernas cedem, o corpo endurece, trinca em
vários pedaços sólidos e desmorona no chão. Não vira poça e não se levanta.
1,2 segundo.
```

## 8. Efeitos e som

*Proposta.*

- **Transformação:** brilho verde no núcleo e ondulação na parte que muda; som de metal esticando.
- **Escalada:** faíscas onde o gancho crava; raspão agudo.
- **Corrida:** poeira leve; patadas secas e metálicas.
- **Dano:** respingo de gotas escuras.
- **Morte:** estalo e cacos, que somem depois de alguns segundos.

## 9. Situação

- [ ] Ficha aprovada
- [ ] Imagem aprovada
- [x] Vistas para modelagem ([guia da prancha](../../tecnicas/guia-da-prancha.md)), em [imagens](imagens/)
- [x] Modelo, versão 2: matriz do Tripo reduzida por `tools/blender/corredor.py` (30 mil triângulos)
- [ ] Animações: há parado, trote, corrida, bote e mordida; faltam as demais
- [ ] Regras em `sim` com teste: corrida e bote prontos; falta escalar
- [ ] Números ajustados

No Lab já aparece este modelo. Os números que ele usa são provisórios e ficam em `data/units.json`.
