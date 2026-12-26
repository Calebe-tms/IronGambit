# IronGambit

## Executável

Depois de qualquer mudança no jogo, atualize o mesmo executável sem esperar o pedido:

```powershell
powershell -ExecutionPolicy Bypass -File tools/publicar.ps1
```

Ele sempre sai em `build/IronGambit/IronGambit.exe`, com os três modos (Sobrevivência, Cerco e Lab). Não crie outro destino nem outro nome. Se o jogo estiver aberto, peça para fechá-lo; não encerre o processo.

## Projeto

- O dono do projeto não modela nem configura nada à mão: tudo é feito por código.
- Regras do jogo em `sim` (C# puro, determinístico, com testes em `tests`); visual em `game`; números em `data`.
- O modo Sobrevivência está descrito em `modo_sobrevivencia.md`; mantenha-o atualizado.
