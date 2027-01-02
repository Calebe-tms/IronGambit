# IronGambit

## Executável

**Regra obrigatória:** o dono do projeto confere tudo abrindo o executável. Depois de qualquer mudança no jogo (código, dados, modelos ou texturas), atualize o mesmo executável sem esperar o pedido e antes de dizer que terminou. Se a publicação falhar, avise; nunca deixe a entender que o executável está atualizado.

```powershell
powershell -ExecutionPolicy Bypass -File tools/publicar.ps1
```

Ele sempre sai em `build/IronGambit/IronGambit.exe`, que abre o Lab. Não crie outro destino nem outro nome. Se o jogo estiver aberto, peça para fechá-lo; não encerre o processo.

## Projeto

- O dono do projeto não modela nem configura nada à mão: tudo é feito por código.
- Regras do jogo em `sim` (C# puro, determinístico, com testes em `tests`); visual em `game`; ferramentas do Lab em `lab`; números em `data`. `lab` usa `game`, nunca o contrário.
- **Documentos:** `docs/mecanicas` tem as regras gerais e não cita raça nem unidade pelo nome; o que é de uma raça ou unidade vai em `docs/conteudo`. `tests/DocsTests.cs` confere isso e as ligações entre arquivos.
- **Câmera:** as regras de controle do mapa são as mesmas em todo lugar e ficam só em `game/interface/RtsCamera.cs` e `MapControls.cs` (mover e zoom, que a Planta também usa). Tela nova usa essa câmera e informa o que tem (limites, herói, base, mapa grande); não trate tecla nem botão de câmera dentro da tela. F11 é do programa inteiro: `AppKeys.cs`.
- **Regras padrão, cada assunto em um lugar só** (`tests/StandardsTests.cs` acusa quem sair):
  - cores da interface, dos times, das raças e do mapa: `game/interface/Palette.cs`; a tela usa o nome da cor;
  - conteúdo de `data`: `GameFiles.Data`; nenhuma tela abre arquivo de `data`;
  - dado de quem joga (escolhas, e o que vier de progresso): banco SQLite em `player`, usado só por `PlayerData.Profile`; nenhuma tela grava arquivo. Estrutura nova do banco é um passo novo no fim de `PlayerDatabase.Steps`; nunca mude um passo já publicado;
  - nome e formato de atributo: `sim/UnitAttribute.cs`, que alimenta o Lab e as fichas;
  - a batalha e as telas não tratam um boneco pelo nome: o que ele tem de próprio entra por `IUnitView` ou pelos dados.
  - painel, botão, campo, barra, janela e posição na tela: `game/interface/Ui*.cs` e `ModalWindow.cs`; faltou uma peça, ela nasce ali, não na tela;
  - tela com batalha herda de `game/telas/BattleScreen.cs`, que tem o relógio, a câmera, os efeitos e as barras de vida.
- **Mapas:** por enquanto são 2D (`game/mapa/FlatMap.cs`), sem arte. A arte será desenhada depois; não crie cenário sem o dono pedir.
- O jogo está sendo reinventado. `arquivo/` guarda o que saiu (Sobrevivência e outras unidades): não use nem atualize sem pedido.
- **Versões de bonecos:** só guarde uma quando o dono pedir ("versionar", "guarda essa versão"): `tools/versionar.ps1 BONECO -Nota "o que mudou"`. Ajuste comum não gera versão. Para aprovar, `-Oficial N`; para voltar, `-Restaurar N`. Nunca edite `assets/versoes` à mão.
- Por enquanto só o Corredor faz parte do jogo; as outras unidades e a Partida rápida estão em `arquivo/`.
- **Unidade nova (regra obrigatória):** sempre que o dono quiser criar, desenhar, completar ou pôr no jogo uma unidade (boneco, tropa, criatura, herói), com qualquer palavra, a primeira coisa é usar a skill `nova-unidade` pela ferramenta Skill, antes de perguntar, ler ou escrever qualquer coisa da unidade, mesmo que ele não cite o comando. Siga o processo sem pular etapa nem avançar sem a aprovação dele. Cada unidade tem ficha `.md` completa e a ligação de ações e habilidades com animações em `data/animacoes.json`; `tools/fichas.ps1` atualiza as tabelas da ficha e o teste barra boneco incompleto.
- Onde fica cada coisa está em `docs/MAPA-DO-PROJETO.md`; ao criar, mover ou apagar arquivos, siga essa organização e atualize-o.
