# IronGambit

Jogo de máquinas de guerra em um futuro em que a humanidade se espalhou pelo espaço (ver [LORE.md](docs/jogo/LORE.md)).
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

O jogo está sendo reinventado; por enquanto o que abre é o **IronGambit Lab**, com cinco abas.

- **Partida:** um teste jogável do jogo novo, em um vale grande com a base no centro. Defenda o Núcleo das ondas e saia com o herói e o squad para destruir os ninhos. Os controles aparecem na tela antes de começar ([o que tem no teste](docs/jogo/primeiro-teste.md)).
- **Mapa:** um território grande, de contorno irregular (uns 1,3 km de ponta a ponta), tomado pelo inimigo: a base, caminhos, spawners, lugares para explorar e névoa de guerra. O botão direito anda (clique) e gira (arraste), Q e E giram, a roda aproxima; WASD, as bordas, o botão do meio ou segurar espaço movem; M abre o mapa inteiro, B vê a base, um toque no espaço segue o herói. Ainda não tem inimigos nem recompensas. Os pontos estão em `data/territorio.json`.
- **Planta:** o desenho desse território visto de cima. A roda aproxima, arrastar move e F mostra tudo.
- **Unidades:** o Rifleman e a Stingwing em um palco. Você dá um apelido, escolhe a cor do esquadrão e vê cada um parado, andando, atirando e caindo.
- **Campo de teste:** escolha o mapa (Planeta deserto, Base ou Campo liso), a unidade de cada lado e quantas. Elas aparecem na hora; **Testar** solta a luta e **Arrumar de novo** volta ao começo.

No campo, como em Age of Empires e LoL, encostar o mouse na borda da tela move o mapa (as setas e WASD também, e o botão do meio arrasta); a roda dá zoom, o botão direito gira e F11 alterna entre tela cheia e janela.

As técnicas de mapa e de modelo que funcionaram estão em [TECNICAS.md](docs/tecnicas/TECNICAS.md).

#### Lab ao vivo

Dois cliques em `abrir/Lab ao vivo.cmd` abrem um Lab que fica aberto e se atualiza sozinho enquanto o projeto muda:

- shaders mudam na hora, na mesma janela;
- código, dados, modelos e texturas abrem a versão nova por trás e ela troca de lugar com a antiga quando fica pronta, na mesma aba, com o mesmo mapa, as mesmas unidades e a mesma câmera. A luta recomeça;
- se a mudança tiver erro, a versão anterior continua na tela com o motivo escrito.

Para encerrar, feche o Lab. Ele roda direto da pasta do projeto, não pelo executável: publicar continua valendo e não exige fechá-lo. Quem vigia os arquivos é `tools/lab_ao_vivo.ps1`; a parte dentro do jogo é `game/telas/LiveReload.cs`, e o que cada tela lembra está em `game/telas/LabState.cs`.

Atributos em `data/units.json`; mapas em `data/deserto.json` e `data/amostra.json`.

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
| `docs/jogo` | [A ideia do jogo](docs/jogo/LEIA.md), regras, raças, unidades, itens, mapas e lore |
| `docs/tecnicas` | Estilo visual, técnicas de mapa e de modelo, guia da prancha |
| `sim` | Regras do combate em C# puro, determinísticas, sem depender do Godot |
| `game` | Visual, câmera, efeitos e interface |
| `data` | Atributos das unidades |
| `tests` | Testes da simulação |
| `tools` | Scripts que geram os modelos, o executável e o Lab ao vivo |
| `arquivo` | O que saiu do jogo, guardado fora dele ([como trazer de volta](arquivo/LEIA.md)) |
| `assets` | Modelos e texturas; autores e licenças em [CREDITS.md](CREDITS.md) |
