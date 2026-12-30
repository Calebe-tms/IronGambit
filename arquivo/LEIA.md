# Arquivo

O que saiu do jogo para ele ser reinventado. Nada daqui compila, é importado pelo Godot ou vai no executável (`.gdignore`).

| Pasta | O que tem |
|---|---|
| `unidades/NOME` | Enxame, Gigante, Bastião, Tarântula, Soldado, Aranha, Skitterling e Boomstrider: `codigo`, `modelo`, `gerador` e descrição, quando há |
| `unidades/compartilhado` | Pintura e peças que mais de um deles usava |
| `sobrevivencia` | O modo: regras, telas e [a descrição](sobrevivencia/modo_sobrevivencia.md) |
| `lab-antigo` | Menu, arena, mapas, Amostra e as lutas prontas |
| `testes` | Os testes de tudo isso |
| `dados` | Cópia dos números como eram (vida, dano, construções, tecnologias, mapas) |

## Como trazer de volta

A etiqueta `antes-da-reinvencao` no git é o estado completo, funcionando, de antes da mudança. Para ver ou jogar aquela versão sem mexer na atual:

```powershell
git worktree add ../IronGambit-antigo antes-da-reinvencao
```

Para trazer só uma unidade: devolva o código para `game/unidades`, o modelo para `assets/personagens/NOME`, copie os números de `dados` para `data/units.json` e ligue o id em `game/unidades/UnitModels.cs`. O código daqui não é atualizado junto com o jogo, então pode precisar de ajustes.
