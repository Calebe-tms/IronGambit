namespace IronGambit.Sim;

/// <summary>
/// Caminho de um ponto a outro num território (A*). Para um mapa deste tamanho e uma unidade de cada vez,
/// é bem mais barato que um campo de caminhos inteiro.
/// </summary>
internal sealed class PathFinder(Territory land)
{
    private const int Size = Territory.Size;
    private static readonly (int X, int Y, float Cost)[] Around =
        [(1, 0, 1), (-1, 0, 1), (0, 1, 1), (0, -1, 1), (1, 1, 1.4142f), (1, -1, 1.4142f), (-1, 1, 1.4142f), (-1, -1, 1.4142f)];

    private readonly float[] _cost = new float[Size * Size];
    private readonly int[] _from = new int[Size * Size], _search = new int[Size * Size];
    private readonly PriorityQueue<int, float> _open = new();
    private int _current;

    /// <summary>Os pontos a seguir até o destino; vazio se não há como chegar.</summary>
    public List<Vec2> Find(Vec2 start, Vec2 goal)
    {
        if (Clear(start, goal)) return [goal];
        int first = Territory.CellAt(start), last = Territory.CellAt(goal);
        _current++;
        _open.Clear();
        _cost[first] = 0;
        _from[first] = -1;
        _search[first] = _current;
        _open.Enqueue(first, 0);
        bool found = false;
        while (_open.TryDequeue(out int cell, out _))
        {
            if (cell == last) { found = true; break; }
            int cx = cell % Size, cy = cell / Size;
            foreach (var (dx, dy, step) in Around)
            {
                int x = cx + dx, y = cy + dy;
                if (x < 0 || y < 0 || x >= Size || y >= Size) continue;
                int next = y * Size + x;
                if (land.BlockedCell(next)) continue;
                // Sem cortar quina de rocha.
                if (dx != 0 && dy != 0 && (land.BlockedCell(cy * Size + x) || land.BlockedCell(y * Size + cx))) continue;
                float cost = _cost[cell] + step;
                if (_search[next] == _current && cost >= _cost[next]) continue;
                _search[next] = _current;
                _cost[next] = cost;
                _from[next] = cell;
                int gx = Math.Abs(x - last % Size), gy = Math.Abs(y - last / Size);
                _open.Enqueue(next, cost + (Math.Max(gx, gy) + 0.4142f * Math.Min(gx, gy)) * 1.001f);
            }
        }
        if (!found) return [];
        var cells = new List<Vec2> { goal };
        for (int cell = _from[last]; cell >= 0 && cell != first; cell = _from[cell]) cells.Add(Territory.Center(cell));
        cells.Reverse();

        // Estica o barbante: pula os pontos que dá para alcançar em linha reta.
        var way = new List<Vec2>();
        Vec2 at = start;
        for (int i = 0; i < cells.Count;)
        {
            int far = i;
            for (int j = i + 1; j < cells.Count && j < i + 40; j++)
                if (Clear(at, cells[j])) far = j;
            way.Add(at = cells[far]);
            i = far + 1;
        }
        return way;
    }

    private bool Clear(Vec2 a, Vec2 b)
    {
        Vec2 d = b - a;
        int steps = (int)(d.Length / 0.5f) + 1;
        for (int i = 1; i <= steps; i++)
            if (land.Blocked(a + d * (i / (float)steps))) return false;
        return true;
    }
}
