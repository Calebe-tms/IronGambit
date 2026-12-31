# Mapas

Um arquivo por planeta, com seus territórios. A escrever, depois do funcionamento. Os primeiros serão feitos à mão.

Regras em [planeta.md](../funcionamento/planeta.md). Hoje existem, no Lab, o Planeta deserto, a Base e o Campo liso, que podem virar territórios.

## Território do Lab

A proposta 3, de contorno irregular e base fora do centro, está na aba Mapa: [planta-territorio.svg](planta-territorio.svg). Cada mapa é um território; quantos territórios um planeta tem fica para decidir depois.

O território está tomado pelo inimigo, sem divisões internas: spawners podem estar em qualquer lugar. O inimigo não ataca nem aparece de dia, e o dia é para explorar os pontos espalhados.

Os pontos estão em `data/territorio.json`, que vale para o jogo e para o desenho. Depois de mudar, redesenhe com `tools/planta.ps1`.
