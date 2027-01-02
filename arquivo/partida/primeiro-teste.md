# Primeiro teste

O mínimo para jogar e saber se a ideia diverte: defender a base, explorar e decidir quando voltar. **Saiu do jogo por enquanto:** a Partida rápida foi para `arquivo/partida/` junto com as unidades que ela usava. O texto abaixo fica como referência.

## Raças

Duas, com poucas peças: **Vorrak** (jogador) contra **Nhar'ek** (inimigo).

### Vorrak

| Peça | Para testar | Situação |
|---|---|---|
| Herói | Controle direto e uma habilidade | Provisório: o Rifleman, maior e de outra cor |
| Rifleman | Squad e guarnição | Pronto |
| Médico/engenheiro | Curar tropas e consertar a base | A criar, simples |
| Núcleo, muralha e torre | O cerco | Modelos existem como cenário |

### Nhar'ek

| Peça | Para testar | Situação |
|---|---|---|
| Skitterling | Enxame e, numa variação, saqueador | Em [arquivo](../LEIA.md) |
| Stingwing | Ataque pelo ar, passando das muralhas | Pronta |
| Blindado com escudo frontal | Obriga o squad a dar a volta | A criar |
| Ninho | O alvo da expedição | Hoje é parte do cenário da base |

## Como ficou na versão jogável

Um **vale grande** (o deserto, com cerca de 1,7 vez o raio) com a base no centro e **três ninhos**, na nave caída, no posto de mineração e no templo. São seis ondas; vence quem destrói os três ninhos ou aguenta todas.

| Tem | Como |
|---|---|
| Herói, squad e guarnição | Botão direito move o herói; o squad segue e luta; H manda segurar a posição; F joga uma granada |
| Base | Núcleo, muralhas, torres e guardas; dá para erguer mais em qualquer lugar, a qualquer hora |
| Ondas | Relógio crescente, direção anunciada, aviso de 30 s, "Chamar onda agora" com bônus |
| Exploração | Estoques perto dos ninhos; T canaliza a volta, levando só 2 cargas |
| Queda | Quem é do squad morre; o herói desmaia e pode ser levantado |
| Economia | Sucata: ao matar e nos estoques. Saqueadores roubam e fogem |

Os números estão em `dados/partida.json` e o vale em `dados/vale.json`, nesta pasta.

## Simplificações só para o teste

- **Um mapa só**, em vez de territórios separados com viagem entre eles.
- **Um recurso só** (o jogo completo terá [três ou mais](../../docs/mecanicas/progressao.md)).
- A volta à base é só por **canalização**, sem teleporte.
- Obras ficam prontas na hora.
- Bonecos **provisórios**; o herói é o Rifleman, maior.

## Fica de fora

Outras raças, chefe e Colmeia-mãe, nível e equipamento do herói, veterania, ordens a um especialista por vez, construções que rendem em território tomado e viagem entre planetas.
