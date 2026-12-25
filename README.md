# Irongambit

Jogo de estratégia com mechas: você posiciona o exército e a batalha acontece sozinha.
Em desenvolvimento; por enquanto há uma cena de batalha para testar o visual.

## Requisitos

- [Godot 4.8 .NET](https://godotengine.org/download)
- .NET SDK 10
- Git LFS (`git lfs install` antes de clonar)

## Rodar

```powershell
dotnet build RobotChess.sln
godot --path .
```

Na primeira vez, abra o projeto no editor (`godot --editor --path .`) para importar as texturas.

## Testes

```powershell
dotnet test tests/RobotChess.Sim.Tests.csproj
```

## Gerar o executável

Ajuste em `export_presets.cfg` o caminho dos modelos de exportação do Godot (`custom_template`) e rode:

```powershell
godot --headless --path . --export-release Windows build/Irongambit/Irongambit.exe
```

## Organização

| Pasta | Conteúdo |
|---|---|
| `sim` | Regras do combate em C# puro, determinísticas, sem depender do Godot |
| `game` | Visual, câmera, efeitos e interface |
| `data` | Atributos das unidades |
| `tests` | Testes da simulação |
| `assets` | Modelos e texturas; autores e licenças em [CREDITS.md](CREDITS.md) |

"RobotChess" é o nome interno do código.
