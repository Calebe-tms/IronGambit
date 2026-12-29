# IronGambit

Jogo de máquinas de guerra em um futuro em que a humanidade se espalhou pelo espaço (ver [LORE.md](LORE.md)).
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

A tela inicial tem dois modos: **Sobrevivência** (descrita em [modo_sobrevivencia.md](modo_sobrevivencia.md)) e **Lab**.

Nos mapas, como em Age of Empires e LoL, encostar o mouse na borda da tela move o mapa (as setas e WASD também, e o botão do meio arrasta); a roda dá zoom, o botão direito gira e F11 alterna entre tela cheia e janela.

### Lab

No **Hangar** você escolhe o robô como um personagem: dá um apelido, escolhe a cor do esquadrão e instala até 2 tecnologias, que mudam os atributos. Na **Arena** os robôs do seu time lutam com essa montagem.

Na aba **Mapas** dá para passear pelos cenários. Por enquanto há o planeta deserto (vale com um templo antigo, posto de mineração abandonado, nave caída e estrada), o mesmo em que se joga a Sobrevivência.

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

Sai sempre em `build/IronGambit/IronGambit.exe`, com os dois modos.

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
