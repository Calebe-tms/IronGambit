# Mapas

Um arquivo por planeta, com seus territórios. A escrever, depois do funcionamento. Os primeiros serão feitos à mão.

Regras em [planeta.md](../funcionamento/planeta.md). Os mapas são 2D por enquanto; a arte será desenhada depois. Os mapas em 3D de antes (deserto, base e o vale) estão em `arquivo/mapas-3d`.

## Território do Lab

A proposta 3, de contorno irregular e base fora do centro, está no Lab, em Mapas › Território, por enquanto em 2D: [planta-territorio.svg](planta-territorio.svg). Cada mapa é um território; quantos territórios um planeta tem fica para decidir depois.

O território está tomado pelo inimigo, sem divisões internas: spawners podem estar em qualquer lugar. O inimigo não ataca nem aparece de dia, e o dia é para explorar os pontos espalhados.

Os pontos estão em `data/territorio.json`, que vale para o jogo e para o desenho. Depois de mudar, redesenhe com `tools/planta.ps1`.
