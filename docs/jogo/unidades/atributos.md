# Atributos das unidades

Decisões do dono do projeto, tomadas um atributo por vez. Nem tudo está no jogo ainda; os números de cada boneco aparecem no Lab e ficam em `data`. Classes em [classes.md](classes.md).

## Regras gerais

- Toda unidade tem todos os atributos; em muitas, alguns são zero ou bem baixos.
- Números médios: Enxame perto de 60 de vida, Atirador 500, Tanque 3.000.
- Sem crítico e sem precisão: nada de sorte no acerto.
- Sem vantagem de dano por tipo: o counter das classes vem só dos atributos.
- O cerco (fixar no chão e ficar mais forte) será uma habilidade especial, só de algumas unidades.
- Os nomes dizem o que o efeito faz; fogo, ácido ou raio são só a animação.

## Defesa

| Atributo | Como funciona | Como explorar | Como counterar |
|---|---|---|---|
| **Vida** | Só volta com cura. Vida baixa não muda nada | Tanque com curador | Anticura, matar o curador, concentrar o fogo |
| **Blindagem** | Tira um valor fixo de cada golpe; sempre passa pelo menos 1 | Tanque na frente, contra golpes fracos | Perfuração, outro dano especial, golpes fortes |
| **Escudo completo** | Pontos em todos os lados. Recarrega fora de combate; o excesso do golpe passa; a blindagem não vale para ele | Recuar e voltar com o escudo cheio | Anti-escudo, Desligamento, ataque constante |
| **Escudo frontal** | Como o completo, mas só nos 180° da frente. Dano em área o ignora | Andar de frente para o tiro | Flanco, salto para trás, área, Desligamento, Anti-escudo |

Com os dois escudos, um golpe pela frente gasta primeiro o **completo** e depois o frontal.

## Dano

| Atributo | Como funciona | Como explorar | Como counterar |
|---|---|---|---|
| **Dano normal** | Toda unidade tem; valor fixo | Calcular golpes para matar | Blindagem e escudo |
| **Dano especial** | Os efeitos abaixo. Sem limite por unidade. Sai em todo golpe ou como habilidade, conforme o tipo | Combinar efeitos diferentes | Matar quem aplica |
| **Intervalo de ataque** | Lentidão e aceleração o mudam | Acelerar quem ataca em bando | Ficar fora do alcance de quem dá lentidão |
| **Preparo** | Todas têm, muitas com zero ou quase | Alvo parado ou atordoado | Sair, saltar em cima, recuo forte durante o preparo |
| **Munição e recarga** | Toda unidade que atira tem carregador e para para recarregar; corpo a corpo não tem | Derrubar o alvo antes da pausa | Segurar a rajada com Tanque ou escudo e avançar na recarga |
| **Alcance** | Distância do ataque | Atacar de longe | Chegar perto com Assassino ou Enxame |
| **Alcance mínimo** | Não ataca quem está perto demais; zero na maioria | Artilharia de muito longe | Colar nela |
| **Projétil** | Tiro direto persegue; tiro em arco cai onde o alvo estava | Arco contra alvos lentos | Andar para sair de onde o tiro vai cair |
| **Visão** | Separada do alcance: dá para atacar mais longe do que se enxerga | Batedor rápido na frente | Matar o batedor |
| **Área** | Círculo, cone ou linha. Cheia no centro, metade na borda; não fere aliados | Grupos juntos, passagens, colunas | Espalhar, flanquear, forma larga |

### Efeitos

Ninguém resiste a efeitos. Aplicar o mesmo outra vez só reinicia o tempo; não soma.

| Efeito | O que faz | Como explorar | Como counterar |
|---|---|---|---|
| **Desgaste** | Tira uma porcentagem da vida **atual** ao longo do tempo. Só o escudo segura. Unidades específicas | Contra Tanques, no começo da luta | Escudo, Enxame, matar quem finaliza |
| **Perfuração** | Ignora parte da blindagem | Contra blindados | Escudo e Enxame |
| **Anti-escudo** | Gasta o escudo mais rápido | Contra quem tem escudo | Unidades sem escudo |
| **Anticura** | Impede a cura por um tempo | Contra suporte | Matar quem aplica |
| **Desligamento** | Desativa escudos e habilidades | Antes do ataque forte | Unidades que não dependem deles |
| **Lentidão** | Reduz movimento e ataque | Segurar atacantes rápidos | Alcance |
| **Aceleração** | Aumenta movimento e ataque | Enxame e perseguição | Matar quem acelera, área |
| **Atordoar** | Para a unidade por instantes | Durante o preparo de um golpe forte | Muitas unidades, pois pega poucas |
| **Cegueira** | Reduz alcance e visão | Contra atiradores | Avançar ou ter batedores |

## Alvos

| Atributo | Como funciona | Como explorar | Como counterar |
|---|---|---|---|
| **Chão e ar** | Cada unidade define o que ataca | Voar sobre quem não tem antiaéreo | Observar e montar antiaéreo |
| **Prioridade** | Vem da classe; o jogador pode trocar por ordem. Não há provocação | Iscas | Tanque ocupando o caminho |

## Corpo e movimento

| Atributo | Como funciona | Como explorar | Como counterar |
|---|---|---|---|
| **Velocidade** | Metros por segundo | Chegar e fugir | Lentidão, alcance |
| **Arranque** | Investida ou salto; zero na maioria, alto no Assassino | Alcançar Atiradores | Atordoar, Lentidão, Tanque no caminho |
| **Giro** | Decisivo nas pesadas, que viram devagar | Flanquear Tanques e artilharia | Proteger os lados |
| **Tamanho** | Só o espaço ocupado e quantos a área pega | Fechar gargalos | Área e contornar |
| **Peso** | Empurrão, atropelo e escalada (só leves sobem muralha); resiste ao recuo | Bloquear, atropelar Enxame, invadir | Contornar, outro pesado, atirar em quem sobe |
| **Impacto** | Recuo igual ao impacto dividido pelo peso; recuo forte cancela o preparo | Interromper Atirador e Área | Unidades pesadas |
| **Voo** | Passa por muralhas, terreno, atropelo e corpo a corpo | Ir direto ao fundo | Quem ataca o ar; voador tem menos vida pelo mesmo custo |

## Suporte e exército

| Atributo | Como funciona | Como explorar | Como counterar |
|---|---|---|---|
| **Cura** | Há unidades que curam um alvo e outras que curam em área | Curador atrás do Tanque | Anticura, Assassino no curador; área contra grupo curado |
| **Quantidade** | Esquadrão conforme a classe | Enxame cercando | Área |
| **Custo** | Paga para liberar o tipo e para comprar. O inimigo só sabe o que viu no campo | Esconder o que foi liberado | Explorar o mapa; trocar barato por caro |
| **População** | Limite de tamanho do exército | Unidades fortes por vaga | Escolher o counter certo |
| **Nível** | Experiência lutando e melhorias que mudam atributos | Preservar veteranas | Focar nas veteranas |

## Ainda em aberto

- Os valores de cada unidade, e a força e a duração de cada efeito.
- Quais unidades têm cada efeito, e quais efeitos são golpe e quais são habilidade.
- As habilidades de cada unidade e o herói: as regras gerais estão em [habilidades.md](habilidades.md).
- Como o jogador monta o exército: entre as ondas, durante a luta ou os dois.
