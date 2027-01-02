# Modelo de raça do jogo anterior

> Guardado como era. As variáveis de unidade foram substituídas pelas decisões em `docs/mecanicas/atributos.md`.

Toda raça preenche os mesmos campos. O jogo é PvM: tower defense com gestão.

As fórmulas e o perfil em pontos são **propostas**. A lista de variáveis de batalha foi escolhida pelo dono do projeto.

## Identidade

Nome, estilo, cores, símbolo, formas e a mecânica própria (só uma por civilização).

## Perfil em pontos (proposta)

De 1 a 5 em cada um, somando sempre 18: resistência, mobilidade, dano, alcance, produção de unidades e economia.

## Papéis (proposta)

| Papel | Função |
|---|---|
| Básica | Barata, segura a linha |
| Atiradora | Dano de longe |
| Área | Contra hordas |
| Caça-grande | Contra monstros enormes |
| Colosso | Cara, uma ou poucas por partida |

Construções comuns: núcleo, gerador, poste, depósito e muralha. Próprias: três fábricas, uma torre e um bunker.

## Variáveis de cada unidade

### Já existem no jogo

Vida, dano, alcance, velocidade, raio, recarga, velocidade do projétil, raio da área e vantagem contra um tipo.

### Novas

Já programadas: blindagem, precisão e crítico, munição e modo cerco. As demais, ainda não.

| Grupo | Variável | Como funcionaria (proposta) |
|---|---|---|
| Defesa | Blindagem | Reduz um valor fixo de cada golpe, com dano mínimo de 1 |
| Defesa | Escudo | Barra separada; recarrega após alguns segundos sem levar dano |
| Defesa | Regeneração / reparo | Vida por segundo, ou conserto pago em metal |
| Ataque | Tipo de dano | Cinético, explosivo ou energia; cada defesa reage diferente |
| Ataque | Perfuração | Ignora parte da blindagem |
| Ataque | Alcance mínimo | Não atira em quem está mais perto que isso |
| Ataque | Precisão e crítico | Chance de errar e chance de dano extra |
| Efeito | Lentidão / atordoamento | Atrasa ou para o alvo por um tempo |
| Efeito | Dano contínuo | Fogo, ácido ou veneno: dano por segundo por um tempo |
| Efeito | Voo | Unidade aérea; cada arma atinge chão, ar ou os dois |
| Gestão | Munição | Tiros até parar para recarregar |
| Gestão | Veterania | Fica mais forte ao sobreviver a ondas ou abater monstros |
| Gestão | Prioridade de alvo | Mais próximo, mais forte ou mais fraco. O jogador troca só em algumas unidades |

Precisão e crítico usam sorteio. A simulação é determinística, então o sorteio tem que sair da semente da partida.

## Economia da unidade

Custo em metal e tempo de produção.

## Desenho da unidade

Silhueta, o que se vê do topo e como a mecânica própria aparece.
