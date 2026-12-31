namespace IronGambit.Sim;

/// <summary>
/// Caminho de qualquer ponto até o destino mais próximo, entre vários. Usa
/// células de 2 m, para caber um mapa enorme.
/// </summary>
internal sealed class FlowField
{
    private readonly float Cell;
    private const int Straight = 10, Diagonal = 14, Solid = 100_000, Lookahead = 6;
    private static readonly (int X, int Y)[] Around = [(1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1)];

    private readonly int _columns, _rows;
    private readonly float _halfX, _halfY, _radius;
    private readonly int[] _terrain, _cost, _distance;
    private readonly PriorityQueue<int, int> _open = new();

    public FlowField(MapDef map, float radius, float cell = 2)
    {
        Cell = cell;
        (_halfX, _halfY, _radius) = (map.HalfX, map.HalfY, radius);
        (_columns, _rows) = ((int)(map.HalfX * 2 / Cell), (int)(map.HalfY * 2 / Cell));
        _terrain = new int[_columns * _rows];
        _cost = new int[_terrain.Length];
        _distance = new int[_terrain.Length];
        foreach (var o in map.Obstacles) Fill(o.Pos, o.Radius + radius, o.Radius + radius, (i, d) =>
        {
            if (d.LengthSquared < (o.Radius + radius) * (o.Radius + radius)) _terrain[i] = Solid;
        });
        for (int i = 0; i < _terrain.Length; i++)
            if (Center(i).Length > map.Radius - radius) _terrain[i] = Solid;
    }

    private Vec2 Center(int i) => new((i % _columns + 0.5f) * Cell - _halfX, (i / _columns + 0.5f) * Cell - _halfY);
    private int Column(float x) => Math.Clamp((int)((x + _halfX) / Cell), 0, _columns - 1);
    private int Row(float y) => Math.Clamp((int)((y + _halfY) / Cell), 0, _rows - 1);
    private int CellAt(Vec2 p) => Row(p.Y) * _columns + Column(p.X);

    private void Fill(Vec2 at, float reachX, float reachY, Action<int, Vec2> mark)
    {
        for (int row = Row(at.Y - reachY); row <= Row(at.Y + reachY); row++)
            for (int column = Column(at.X - reachX); column <= Column(at.X + reachX); column++)
            {
                int i = row * _columns + column;
                mark(i, Center(i) - at);
            }
    }

    public void Compute(IEnumerable<Vec2> goals)
    {
        Array.Copy(_terrain, _cost, _cost.Length);
        Array.Fill(_distance, int.MaxValue);
        _open.Clear();
        foreach (var goal in goals)
        {
            int start = CellAt(goal);
            _distance[start] = 0;
            _open.Enqueue(start, 0);
        }
        while (_open.TryDequeue(out int cell, out int d))
        {
            if (d > _distance[cell]) continue;
            for (int n = 0; n < Around.Length; n++)
            {
                int next = Neighbour(cell, n);
                if (next < 0) continue;
                int total = d + (n < 4 ? Straight : Diagonal) + _cost[next];
                if (total >= _distance[next]) continue;
                _distance[next] = total;
                _open.Enqueue(next, total);
            }
        }
    }

    private int Neighbour(int cell, int direction)
    {
        int x = cell % _columns + Around[direction].X, y = cell / _columns + Around[direction].Y;
        return x >= 0 && y >= 0 && x < _columns && y < _rows ? y * _columns + x : -1;
    }

    public Vec2 Next(Vec2 from)
    {
        int cell = CellAt(from);
        Vec2 best = from;
        for (int i = 0; i < Lookahead; i++)
        {
            int next = cell;
            for (int n = 0; n < Around.Length; n++)
                if (Neighbour(cell, n) is >= 0 and var near && _distance[near] < _distance[next]) next = near;
            if (next == cell) break;
            cell = next;
            if (i == 0 || Clear(from, Center(cell))) best = Center(cell);
        }
        return best;
    }

    public bool Clear(Vec2 a, Vec2 b)
    {
        Vec2 d = b - a;
        int steps = (int)(d.Length / Cell * 2) + 1;
        for (int i = 1; i <= steps; i++)
            if (_cost[CellAt(a + d * (i / (float)steps))] != 0) return false;
        return true;
    }
}
