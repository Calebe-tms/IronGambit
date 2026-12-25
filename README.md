# IronGambit

Jogo de estratégia com mechas: você posiciona o exército e a batalha acontece sozinha.
Em desenvolvimento; por enquanto há uma cena de batalha para testar o visual.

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

O jogo abre no laboratório: escolha o robô e o time, clique no chão para adicionar e aperte Enter para lutar.
A tecla T passa pelas batalhas prontas e L volta ao laboratório.

## Testes

```powershell
dotnet test tests/IronGambit.Sim.Tests.csproj
```

## Gerar o executável

Ajuste em `export_presets.cfg` o caminho dos modelos de exportação do Godot (`custom_template`) e rode:

```powershell
godot --headless --path . --export-release Windows build/IronGambit/IronGambit.exe
```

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
