# Guia da prancha para modelagem 3D

O que o desenho de um robô precisa ter para virar modelo 3D sem adivinhação. Vale para qualquer unidade; o que é só do Rifleman está no fim.

O modelo é feito por código, com medidas tiradas dos pixels do desenho: a frente dá largura e altura, o lado dá a profundidade. O que estiver coberto, torto ou diferente entre as vistas vira chute.

## Ordem de entrega

1. **Mínimo para começar:** frente, lado e costas do corpo, sem arma.
2. **Depois:** arma separada e detalhes de perto.
3. **Para o acabamento:** vista de cima, mapa de peças e cores.

## 1. Vistas do corpo

| Vista | Como deve ser |
|---|---|
| Frente | Exatamente de frente |
| Lado esquerdo | Exatamente de lado, a 90° |
| Costas | Exatamente de trás; 3/4 não substitui |
| Cima | Exatamente de cima; é o ângulo que mais aparece no jogo |
| Lado direito | Só se for diferente do esquerdo |
| 3/4 | Opcional, só para mostrar o volume; não serve para medir |

Em todas as vistas:

- Sem perspectiva (vista ortográfica).
- Mesma escala e mesma altura: topo da cabeça, ombros, cintura, joelhos e chão alinhados.
- Mesmo desenho: nenhuma peça muda de forma, tamanho ou lugar entre as vistas.
- Corpo inteiro, sem cortar nada.

## 2. Pose

- Em pé, com o corpo reto e a cabeça para a frente.
- Braços afastados do corpo, de 30 a 45°, sem cobrir a cintura.
- Mãos vazias, com os dedos visíveis.
- Pernas um pouco abertas, com um espaço entre elas e os pés alinhados, nenhum à frente do outro.
- A mesma pose em todas as vistas.

A pose de combate não entra aqui: ela é feita depois, na animação. Se quiser mostrá-la, mande em uma imagem à parte.

## 3. Imagem

- Um arquivo por vista.
- Robô com pelo menos 2.000 pixels de altura.
- PNG, ou outro formato sem compressão visível.
- Fundo liso e claro, sem cenário, grade, texto ou moldura.
- Luz uniforme, sem sombra forte, brilho estourado, névoa ou desfoque.
- Partes escuras claras o bastante para enxergar a forma.

## 4. Arma

Sempre separada do corpo:

- Lado, cima e frente, sem perspectiva.
- Cano na horizontal.
- Empunhadura, gatilho e apoio da outra mão visíveis.
- Uma imagem à parte com o robô segurando a arma, para comparar o tamanho e o encaixe das mãos.

## 5. Detalhes de perto

Uma imagem de cada parte, mostrando como as peças se encaixam:

- Cabeça, de frente e de lado.
- Ombro, com a ombreira e a junta por baixo.
- Cotovelo.
- Mão, por cima e pela palma.
- Cintura e quadril, de frente, de lado e de trás.
- Joelho, de frente, de lado e de trás.
- Tornozelo e pé.
- Mochila.

Se houver um corpo escuro por baixo da armadura, mande também uma imagem dele **sem as placas**.

## 6. Mapa de peças

Uma cópia da frente, do lado e das costas em que:

- cada peça tem uma cor chapada, sem sombra;
- peças vizinhas têm cores bem diferentes;
- a mesma peça tem a mesma cor em todas as vistas.

Mostra onde cada placa começa e termina.

## 7. Cores e materiais

- Amostra de cada cor, dizendo onde é usada.
- O que é pintura, metal polido, metal escuro, borracha ou luz.
- Quais partes acendem e em que cor.
- Quanto desgaste: riscos, sujeira e bordas gastas.

## Pedido pronto para IA de imagem

Anexe a prancha atual e peça uma etapa por vez.

Corpo:

```text
Same robot, exact same design and proportions. Orthographic character
turnaround for 3D modeling: front, exact left side, exact back.
No perspective. A-pose, arms 40 degrees away from body, empty hands,
no weapon. Waist and hips fully visible. Feet side by side. Same scale,
feet on the same ground line. Flat even lighting, plain light gray
background, no text.
```

Arma:

```text
Same rifle, exact same design. Orthographic views for 3D modeling:
exact side, exact top, exact front. No perspective, barrel horizontal,
no hands, no character. Flat even lighting, plain light gray background,
no text.
```

Mapa de peças:

```text
Same image, same pose and outline. Paint each separate armor plate and
mechanical part with one flat solid color, no shading. Neighboring parts
must have clearly different colors. The same part keeps the same color
in every view.
```

A IA costuma mudar detalhes entre as vistas. Se as medidas não baterem, gere de novo em vez de mandar assim.

## Conferir antes de mandar

- [ ] Frente, lado e costas retos, sem perspectiva
- [ ] Ombros, cintura, joelhos e pés na mesma altura em todas as vistas
- [ ] Mesmas peças em todas as vistas
- [ ] Mãos vazias e cintura toda visível, também de lado
- [ ] Pés alinhados
- [ ] Um arquivo por vista, com pelo menos 2.000 pixels de altura
- [ ] Fundo liso e luz uniforme
- [ ] Arma em imagem separada

## Rifleman: o que falta na prancha atual

O estilo está aprovado e deve ser mantido. Falta resolver:

- **Cintura e quadril:** na vista lateral, o braço e o fuzil cobrem essa parte.
- **Costas:** a vista traseira atual é 3/4; precisa de uma reta.
- **Pernas:** mostrar a abertura e o leve giro do joelho para fora, iguais em todas as vistas.
- **Pés:** na lateral, um aparece mais alto que o outro por causa da perspectiva.
- **Braços:** estão baixos e junto ao corpo; precisam ficar afastados.
- **Corpo por baixo da armadura:** falta uma imagem sem as placas, com aparência humana.
- **Mão do gatilho:** falta um detalhe de perto segurando o fuzil.
- **Fuzil:** falta separado, de lado, de cima e de frente.
