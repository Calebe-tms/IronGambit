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

### Como jogar

A tela inicial tem dois modos: **Sobrevivência** (descrita em [modo_sobrevivencia.md](docs/jogo/modo_sobrevivencia.md)) e **Lab**.

Nos mapas, como em Age of Empires e LoL, encostar o mouse na borda da tela move o mapa (as setas e WASD também, e o botão do meio arrasta); a roda dá zoom, o botão direito gira e F11 alterna entre tela cheia e janela.

### Lab

No **Hangar** você escolhe o robô como um personagem: dá um apelido, escolhe a cor do esquadrão e instala até 2 tecnologias, que mudam os atributos. Na **Arena** os robôs do seu time lutam com essa montagem.

Na aba **Mapas** dá para passear pelos cenários. Por enquanto há o planeta deserto (vale com um templo antigo, posto de mineração abandonado, nave caída e estrada), o mesmo em que se joga a Sobrevivência.

Na aba **Amostra** está a proposta do novo visual, só na área em volta da base: chão que reage às peças, rochas em conjuntos, tons fechados e luz que banha o chão. Os bonecos lutam sem parar (Nhar'ek contra a base ou robôs contra robôs), ficam parados para comparar, ou somem para ver só o cenário; "Peças unidas ao chão" liga e desliga o tratamento. Posições e grupos em `data/amostra.json`.

As técnicas de mapa e de modelo que funcionaram estão em [TECNICAS.md](docs/tecnicas/TECNICAS.md).

#### Lab ao vivo

Dois cliques em `abrir/Lab ao vivo.cmd` abrem um Lab que fica aberto e se atualiza sozinho enquanto o projeto muda:

- shaders mudam na hora, na mesma janela;
- código, dados, modelos e texturas abrem a versão nova por trás e ela troca de lugar com a antiga quando fica pronta, na mesma aba, com o mesmo boneco, a mesma câmera e o mesmo campo. A luta recomeça;
- se a mudança tiver erro, a versão anterior continua na tela com o motivo escrito.

Para encerrar, feche o Lab. Ele roda direto da pasta do projeto, não pelo executável: publicar continua valendo e não exige fechá-lo. Quem vigia os arquivos é `tools/lab_ao_vivo.ps1`; a parte dentro do jogo é `game/telas/LiveReload.cs`, e o que cada tela lembra está em `game/telas/LabState.cs`.

Atributos em `data/units.json` e `data/techs.json`; construções em `data/survival.json`; mapa do deserto em `data/deserto.json`.

## Testes

```powershell
dotnet test tests/IronGambit.Sim.Tests.csproj
```

## Gerar o executável

Ajuste em `export_presets.cfg` o caminho dos modelos de exportação do Godot (`custom_template`) e rode:

```powershell
powershell -ExecutionPolicy Bypass -File tools/publicar.ps1
```

Ou dê dois cliques em `abrir/Atualizar executavel.cmd`. Sai sempre em `build/IronGambit/IronGambit.exe`, com os dois modos; `abrir/Jogar.cmd` o abre.

### IronGambit Lab

Exposição dos robôs em 3D e arena para montar batalhas, em um executável próprio:

```powershell
godot --headless --path . --export-release Lab "build/IronGambitLab/IronGambit Lab.exe"
```

Sem exportar: `godot --path . res://game/telas/LabApp.tscn`.

## Organização

Onde fica cada boneco, cálculo e tela: [MAPA-DO-PROJETO.md](docs/MAPA-DO-PROJETO.md).

| Pasta | Conteúdo |
|---|---|
| `abrir` | Atalhos: jogar, Lab ao vivo e atualizar o executável |
| `docs/jogo` | Lore, modo Sobrevivência, civilizações e unidades |
| `docs/tecnicas` | Estilo visual, técnicas de mapa e de modelo, guia da prancha |
| `sim` | Regras do combate em C# puro, determinísticas, sem depender do Godot |
| `game` | Visual, câmera, efeitos e interface |
| `data` | Atributos das unidades |
| `tests` | Testes da simulação |
| `tools` | Scripts que geram os modelos, o executável e o Lab ao vivo |
| `assets` | Modelos e texturas; autores e licenças em [CREDITS.md](CREDITS.md) |
