# IronGambit

Jogo de máquinas de guerra em um futuro em que a humanidade se espalhou pelo espaço (ver [LORE.md](docs/conteudo/LORE.md)).
Em desenvolvimento.

## Requisitos

- [Godot 4.8 .NET](https://godotengine.org/download)
- .NET SDK 10
- Git LFS (`git lfs install` antes de clonar)

## Rodar

```powershell
dotnet build IronGambit.sln
godot --path .
```

Na primeira vez, abra o projeto no editor (`godot --editor --path .`) para importar as texturas.

### O Lab

O jogo está sendo reinventado; por enquanto o que abre é o **IronGambit Lab**, em três módulos.

- **Bonecos:** todos os bonecos, com filtros por raça (o principal), situação, papel, movimento, ataque e versões. Ao abrir um:
  - à esquerda, as versões guardadas, a comparação lado a lado e os botões de teste;
  - no centro, o palco, com as ações do jogo, cada animação do modelo, câmera lenta, linha do tempo, régua de altura e a distância da câmera do jogo. Espaço pausa e Esc volta;
  - à direita, o resumo com o andamento, a [ficha](docs/conteudo/unidades/LEIA.md) completa, as imagens de referência e a comparação dos números.
- **Mapas:** o território em 2D (uns 1,3 km, com névoa de guerra; os pontos estão em `data/territorio.json`) e a planta dele.
- **Testes:** o campo de teste, onde qualquer boneco ou versão luta contra outro, o teste de ataque contra um alvo e os assets de cenário, um a um.

#### Versões dos bonecos

Uma versão só é guardada quando pedida:

```powershell
powershell -ExecutionPolicy Bypass -File tools/versionar.ps1 corredor -Nota "O que mudou"
```

Com `-Oficial N` a versão é marcada como oficial, e com `-Restaurar N` o boneco volta a ela.

Os controles são os mesmos em todas as telas com mapa: borda, setas, WASD, botão do meio ou espaço + mouse movem; botão direito arrastando ou Q/E giram; um clique direito manda andar; a roda dá zoom; um toque no espaço segue o herói; B volta à base; N põe o norte para cima; M ou Tab abrem o mapa grande; F11 alterna entre tela cheia e janela.

As técnicas de mapa e de modelo que funcionaram estão em [TECNICAS.md](docs/tecnicas/TECNICAS.md).

#### Lab ao vivo

Dois cliques em `abrir/Lab ao vivo.cmd` abrem um Lab que fica aberto e se atualiza sozinho enquanto o projeto muda:

- shaders mudam na hora, na mesma janela;
- código, dados, modelos e texturas abrem a versão nova por trás e ela troca de lugar com a antiga quando fica pronta, na mesma aba, com o mesmo mapa, as mesmas unidades e a mesma câmera. A luta recomeça;
- se a mudança tiver erro, a versão anterior continua na tela com o motivo escrito.

Para encerrar, feche o Lab. Ele roda direto da pasta do projeto, não pelo executável: publicar continua valendo e não exige fechá-lo. Quem vigia os arquivos é `tools/lab_ao_vivo.ps1`; a parte dentro do jogo é `lab/LiveReload.cs`, e o que cada tela lembra está em `lab/LabState.cs`.

Atributos em `data/units.json`; o mapa do território em `data/territorio.json`.

## Testes

```powershell
dotnet test tests/IronGambit.Sim.Tests.csproj
```

## Gerar o executável

Ajuste em `export_presets.cfg` o caminho dos modelos de exportação do Godot (`custom_template`) e rode:

```powershell
powershell -ExecutionPolicy Bypass -File tools/publicar.ps1
```

Ou dê dois cliques em `abrir/Atualizar executavel.cmd`. Sai sempre em `build/IronGambit/IronGambit.exe`; `abrir/Jogar.cmd` o abre.

## Organização

Onde fica cada boneco, cálculo e tela: [MAPA-DO-PROJETO.md](docs/MAPA-DO-PROJETO.md).

| Pasta | Conteúdo |
|---|---|
| `abrir` | Atalhos: jogar, Lab ao vivo e atualizar o executável |
| `docs` | [A ideia do jogo](docs/LEIA.md) |
| `docs/mecanicas` | As regras gerais, sem citar raça nem unidade |
| `docs/conteudo` | Raças, unidades, itens, mapas e lore |
| `docs/tecnicas` | Estilo visual, técnicas de mapa e de modelo, guia da prancha |
| `sim` | Regras do combate em C# puro, determinísticas, sem depender do Godot |
| `player` | Banco de dados do jogador (SQLite), sem depender do Godot |
| `game` | O que o jogo mostra: batalha, mapas, câmera, efeitos e interface |
| `lab` | O IronGambit Lab: bonecos, planta e telas de teste. Usa `game`; `game` nunca usa o Lab |
| `data` | Os números: unidades, construções, mapas e tecnologias |
| `tests` | Testes das regras do jogo, dos dados, dos documentos e da organização do código |
| `tools` | Scripts que geram os modelos, o executável e o Lab ao vivo |
| `arquivo` | O que saiu do jogo, guardado fora dele ([como trazer de volta](arquivo/LEIA.md)) |
| `assets` | Modelos e texturas; autores e licenças em [CREDITS.md](CREDITS.md) |
