# IronGambit

Jogo de cerco com robôs: construa fábricas e defesas, e as tropas saem em ondas rumo ao núcleo inimigo.
Em desenvolvimento; por enquanto você joga contra o computador, no mapa da vila.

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

A tela inicial tem três modos: **Sobrevivência** (descrita em [modo_sobrevivencia.md](modo_sobrevivencia.md)), **Cerco** e **Lab**.

Em todos os mapas, como em Age of Empires e LoL, encostar o mouse na borda da tela move o mapa (as setas e WASD também, e o botão direito arrasta); a roda dá zoom, o botão do meio gira e F11 alterna entre tela cheia e janela.

### Cerco

Você é o time azul. Vence quem destruir o núcleo do outro.

| Tecla | Construção | Para que serve |
|---|---|---|
| 1 | Colmeia | Drones; cercam as aranhas |
| 2 | Ninho | Aranhas; caçam gigantes |
| 3 | Forja | Gigantes; arrasam enxames |
| 4 | Refinaria | Mais metal por onda |
| 5 | Torre | Tiro longo e forte |
| 6 | Bunker | Resistente, curto alcance |
| 7 | Muralha | Desvia o inimigo |

X vende, Esc cancela, Espaço pausa, H volta à sua base e F1 abre o guia.
O minimapa no canto mostra o campo todo; clique nele para levar a câmera.
Dominar o círculo do centro rende metal extra.

Atributos em `data/units.json` e `data/structures.json`; o mapa em `data/village.json`.

## Testes

```powershell
dotnet test tests/IronGambit.Sim.Tests.csproj
```

## Gerar o executável

Ajuste em `export_presets.cfg` o caminho dos modelos de exportação do Godot (`custom_template`) e rode:

```powershell
powershell -ExecutionPolicy Bypass -File tools/publicar.ps1
```

Sai sempre em `build/IronGambit/IronGambit.exe`, com os três modos.

### IronGambit Lab

Exposição dos robôs em 3D e arena para montar batalhas, em um executável próprio:

```powershell
godot --headless --path . --export-release Lab "build/IronGambitLab/IronGambit Lab.exe"
```

Sem exportar: `godot --path . res://game/LabApp.tscn`.

## Organização

| Pasta | Conteúdo |
|---|---|
| `sim` | Regras do combate em C# puro, determinísticas, sem depender do Godot |
| `game` | Visual, câmera, efeitos e interface |
| `data` | Atributos das unidades |
| `tests` | Testes da simulação |
| `assets` | Modelos e texturas; autores e licenças em [CREDITS.md](CREDITS.md) |
