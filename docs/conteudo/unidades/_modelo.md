# Modelo de ficha de unidade

Copie este arquivo para `id.md` e preencha na ordem, seguindo o processo de criação de unidades (`/nova-unidade`). O teste confere as seções e se todos os atributos aparecem em alguma tabela.

## 1. Nome

Nome em uso, id nos arquivos de dados e se é definitivo.

## 2. Conceito

O que é, que papel cumpre e o que o jogador deve sentir ao ver. Inclua a classe, o que ela vence e quem a countera ([classes.md](../../mecanicas/classes.md)).

## 3. Atributos

Os valores que o jogo já usa ficam em `data` e são escritos por `tools/fichas.ps1` entre as marcas abaixo. Os atributos decididos que ainda não estão no jogo vão numa segunda tabela, escrita à mão. Nomes e efeitos em [atributos.md](../../mecanicas/atributos.md).

<!-- gerado:numeros -->
<!-- /gerado:numeros -->

| Atributo | Valor |
|---|---|

### Habilidades

Nenhuma, uma, ou quatro no herói: efeito, condição que dispara, preparo e recarga ([regras](../../mecanicas/habilidades.md)).

## 4. Aparência

Lista de características e, depois, o prompt de imagem em português, com as características em lista.

## 5. Comportamento e adaptação

| Gatilho | O que muda | Quanto dura | Como o jogador vence |
|---|---|---|---|

## 6. Silhueta e escala

Tamanho em metros, comparado a uma unidade do jogo, e o que se reconhece visto de cima.

## 7. Animações

As que o jogo usa são escritas a partir de `data/animacoes.json`; depois vêm a duração, se repete e um prompt para cada uma.

<!-- gerado:animacoes -->
<!-- /gerado:animacoes -->

## 8. Efeitos e som

Brilho, partículas, marcas no chão e sons.

## 9. Situação

O Lab transforma esta lista em barra de andamento; mantenha o formato `- [ ]` e `- [x]`.

- [ ] Ficha aprovada
- [ ] Imagem aprovada
- [ ] Vistas para modelagem ([guia da prancha](../../tecnicas/guia-da-prancha.md))
- [ ] Modelo
- [ ] Animações
- [ ] Regras em `sim` com teste
- [ ] Números ajustados
