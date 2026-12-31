# Planeta: a partida

## Decidido

- Cada partida é a conquista de um planeta.
- O planeta é um conjunto de **territórios**, que são áreas separadas. Um deles é a região da base.
- Há planetas de tamanhos variados.
- Há dois jeitos de conquistar:
  - **abrir caminho até a Colmeia-mãe** e derrotá-la;
  - **aguentar todas as ondas**, feito para ser quase impossível.
- O relógio entre as ondas **cresce** com o avanço da partida, o que abre destinos mais distantes.
- Quando o relógio zera, a onda começa, esteja o jogador na base ou não.
- **Chamar onda agora** começa a próxima antes da hora e paga um bônus proporcional ao tempo adiantado.
- O mapa mostra antes a direção e o perfil da próxima onda. Há aviso visual e sonoro nos últimos 30 segundos.
- Depois de ondas de chefe (por exemplo, a cada 5), há uma pausa que só termina quando o jogador quiser.
- Destruir ninhos enfraquece as ondas que vêm daquela direção.
- Se o Núcleo cai, o planeta está perdido: ver [base.md](base.md).

### Tomar um território

- Cada território tem um **ninho principal**. Destruí-lo toma o território, abre a passagem para os vizinhos e enfraquece as ondas daquele lado. O resto do território é opcional.
- Território tomado fica **abandonado**: os inimigos não voltam a ocupá-lo.
- Nele o jogador pode construir para **gerar recursos**.
- Essas construções só correm risco quando a **rota de uma onda** passa por ali. O mapa mostra a direção antes, e o jogador decide se deixa tropas.

### Viagem

- O squad vai de um território a outro pelo **mapa do planeta**, com sistemas de **teleporte**.

## Criação dos planetas

- Os primeiros serão feitos **à mão**, um a um.
- O sonho é ter planetas quase infinitos, no espírito de No Man's Sky, e não os mesmos para todo mundo. Como gerar será decidido depois.

Para que os planetas manuais sirvam de base ao gerador (*proposta*): cada um é descrito em um arquivo de dados e montado com peças reaproveitáveis. O gerador, no futuro, só escreve esse mesmo arquivo a partir de uma semente. Ele vai precisar de receitas por bioma, uma biblioteca de peças e um verificador que descarte territórios ruins.

## A detalhar

- [ ] **Teleporte: será definido junto com as raças e unidades.** Como funciona: aparelhos construídos ou achados? Gasta tempo do relógio ou recurso? *Proposta: um aparelho na base e um em cada território tomado; para os outros, só ida até a entrada.*
- [ ] Quantos territórios em cada tamanho de planeta, e quanto dura cada partida. *Proposta: pequeno 3 a 5, médio 6 a 8, grande 12 ou mais.*
- [ ] Tempo do primeiro intervalo e quanto cresce. *Proposta: começar em 3 min.*
- [ ] Quantas ondas tem um planeta.
- [ ] Salvar no meio da partida.
