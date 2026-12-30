# IronGambit

## Executável

**Regra obrigatória:** o dono do projeto confere tudo abrindo o executável. Depois de qualquer mudança no jogo (código, dados, modelos ou texturas), atualize o mesmo executável sem esperar o pedido e antes de dizer que terminou. Se a publicação falhar, avise; nunca deixe a entender que o executável está atualizado.

```powershell
powershell -ExecutionPolicy Bypass -File tools/publicar.ps1
```

Ele sempre sai em `build/IronGambit/IronGambit.exe`, que abre o Lab. Não crie outro destino nem outro nome. Se o jogo estiver aberto, peça para fechá-lo; não encerre o processo.

## Projeto

- O dono do projeto não modela nem configura nada à mão: tudo é feito por código.
- Regras do jogo em `sim` (C# puro, determinístico, com testes em `tests`); visual em `game`; números em `data`.
- O jogo está sendo reinventado. `arquivo/` guarda o que saiu (Sobrevivência e outras unidades): não use nem atualize sem pedido.
- Onde fica cada coisa está em `docs/MAPA-DO-PROJETO.md`; ao criar, mover ou apagar arquivos, siga essa organização e atualize-o.
