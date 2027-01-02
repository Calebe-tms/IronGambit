---
name: nova-unidade
description: Obrigatória sempre que o dono quiser criar, desenhar, completar ou pôr no jogo uma unidade do IronGambit (boneco, tropa, criatura, herói), mesmo sem citar o comando. Também para pôr no jogo uma que está só em teste.
---

# Nova unidade

Siga as etapas na ordem. Onde há "aprovação", pare e espere o dono dizer que sim. Fale em português.

Antes de começar, leia `atributos.md`, `classes.md` e `habilidades.md` em `docs/mecanicas`, e `_modelo.md` e a ficha do Corredor, que é o exemplo, em `docs/conteudo/unidades`.

Escolhas são feitas com caixas de sugestão, uma decisão por vez, dizendo em cada opção como explorar e como counterar. O que ainda estiver em aberto fica escrito como "a decidir"; não invente.

A ficha `docs/conteudo/unidades/ID.md` nasce na etapa 1 e é completada a cada etapa.

| # | Etapa | O que fazer | Aprovação |
|---|---|---|---|
| 1 | Conceito | Nome, id, raça, classe, papel, o que vence e quem a countera. Criar a ficha pelo modelo e a linha em `docs/conteudo/unidades/LEIA.md` e na raça | Sim |
| 2 | Atributos | Todos os de `atributos.md`, mesmo com zero. Partir da classe e perguntar o que a diferencia | Sim |
| 3 | Habilidades e animações | Habilidade (nenhuma ou uma; herói tem 4) e a linha de cada ação em `data/animacoes.json` | Sim |
| 4 | Aparência | Descrição, prompt de imagem e a imagem em `docs/conteudo/unidades/imagens` | Sim |
| 5 | Regras | Números em `data/units.json`, registro em `data/bonecos.json`, comportamento novo em `sim` com teste | Não, se os testes passarem |
| 6 | Visual | Modelo e animações por `tools/blender`, visual em `game/unidades`, entrada em `UnitModels` | Sim, no executável |
| 7 | Ajuste | Lutas contra a classe que ela vence e a que a countera; ajustar os números | Sim |

## Regras

- Número e atributo que o código ainda não tem: anotar na ficha, em "Decididos, mas ainda não estão no jogo", e avisar o dono. Quando o código passar a ter, ele entra em `sim/UnitAttribute.cs`. Não fingir que funciona.
- Toda ação ou habilidade tem uma animação no modelo, ou o motivo em `code`. O tempo é o da regra em `sim`; a animação se ajusta a ele.
- `inGame: true` só depois da etapa 6. Até lá o boneco é de teste.
- Não criar versão guardada sem o dono pedir.
- Ao fim de cada etapa que mexer em números ou animações, rodar `tools/fichas.ps1`, que reescreve as tabelas da ficha e confere os bonecos.
- Antes de dizer que terminou: `dotnet test tests` e `tools/publicar.ps1`, e marcar a "Situação" na ficha.
