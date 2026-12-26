namespace IronGambit.Sim;

/// <summary>Caminho de qualquer ponto do mapa até uma base, para robôs de um certo tamanho.</summary>
public sealed class NavField
{
    private const int Straight = 10, Diagonal = 14;
    /// <summary>Preço de pisar em rocha: alto o bastante para nunca valer a pena, mas indica a saída a quem foi empurrado.</summary>
    public const int Solid = 100_000;
    /// <summary>Preço de cada metro de construção inimiga: compensa derrubar quando a volta é longa.</summary>
    private const int Breach = 60;
    private const int Lookahead = 9;
    private static readonly (int X, int Y)[] Around = [(1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1)];

    private readonly int _columns, _rows;
    private readonly float _halfX, _halfY, _radius;
    private readonly int[] _terrain, _cost, _distance;
    private readonly Unit?[] _blocker;
    private readonly PriorityQueue<int, int> _open = new();

    public NavField(MapDef map, float radius)
    {
        (_halfX, _halfY, _radius) = (map.HalfX, map.HalfY, radius);
        (_columns, _rows) = ((int)(map.HalfX * 2), (int)(map.HalfY * 2));
        _terrain = new int[_columns * _rows];
        _cost = new int[_terrain.Length];
        _distance = new int[_terrain.Length];
        _blocker = new Unit?[_terrain.Length];
        for (int i = 0; i < _terrain.Length; i++)
        {
            Vec2 p = Center(i);
            bool blocked = MathF.Abs(p.X) > _halfX - radius || MathF.Abs(p.Y) > _halfY - radius
                || map.Obstacles.Any(o => (p - o.Pos).LengthSquared < (o.Radius + radius) * (o.Radius + radius));
            _terrain[i] = blocked ? Solid : 0;
        }
    }

    private Vec2 Center(int i) => new(i % _columns + 0.5f - _halfX, i / _columns + 0.5f - _halfY);

    private int CellAt(Vec2 p) =>
        Math.Clamp((int)(p.Y + _halfY), 0, _rows - 1) * _columns + Math.Clamp((int)(p.X + _halfX), 0, _columns - 1);

    /// <summary>Há caminho livre a partir daqui, sem pisar em nada sólido.</summary>
    public bool Reaches(Vec2 from) => _distance[CellAt(from)] < Solid;

    public int Distance(Vec2 from) => _distance[CellAt(from)];

    /// <param name="extra">Construção que ainda não existe, para saber se ela fecharia a passagem.</param>
    public void Compute(Vec2 goal, int team, IEnumerable<Unit> units, (Vec2 Pos, StructureDef Def)? extra = null)
    {
        Array.Copy(_terrain, _cost, _cost.Length);
        Array.Clear(_blocker);
        foreach (var u in units)
            if (u is { Alive: true, Structure: { } s } && (s.Kind != StructureKind.Core || u.Team == team)) Mark(u.Pos, s, u.Team == team ? null : u);
        if (extra is { } e) Mark(e.Pos, e.Def, null);

        Array.Fill(_distance, int.MaxValue);
        _open.Clear();
        int start = CellAt(goal);
        _distance[start] = 0;
        _open.Enqueue(start, 0);
        while (_open.TryDequeue(out int cell, out int d))
        {
            if (d > _distance[cell]) continue;
            // O campo cresce a partir do destino: sair de "cell" para trás custa o que há em "cell".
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

    private void Mark(Vec2 at, StructureDef def, Unit? enemy)
    {
        float reachX = def.SizeX / 2 + _radius, reachY = def.SizeY / 2 + _radius;
        for (float y = at.Y - reachY - 1; y <= at.Y + reachY + 1; y++)
            for (float x = at.X - reachX - 1; x <= at.X + reachX + 1; x++)
            {
                if (MathF.Abs(x) >= _halfX || MathF.Abs(y) >= _halfY) continue;
                int i = CellAt(new Vec2(x, y));
                Vec2 d = Center(i) - at;
                if (MathF.Abs(d.X) >= reachX || MathF.Abs(d.Y) >= reachY) continue;
                if (enemy == null) _cost[i] = Solid;
                else if (_cost[i] == 0) (_cost[i], _blocker[i]) = (Breach, enemy);
            }
    }

    /// <summary>Célula vizinha na direção dada, ou -1 fora do mapa.</summary>
    private int Neighbour(int cell, int direction)
    {
        int x = cell % _columns + Around[direction].X, y = cell / _columns + Around[direction].Y;
        return x >= 0 && y >= 0 && x < _columns && y < _rows ? y * _columns + x : -1;
    }

    /// <summary>Próximo ponto do caminho, o mais adiante possível em linha reta, e a construção inimiga que está na frente.</summary>
    public Vec2 Next(Vec2 from, out Unit? blocker)
    {
        blocker = null;
        int cell = CellAt(from);
        Vec2 best = from;
        for (int i = 0; i < Lookahead; i++)
        {
            int next = Downhill(cell);
            if (next == cell) break;
            cell = next;
            if (_blocker[cell] is { Alive: true } wall)
            {
                blocker = wall;
                if (i == 0) best = Center(cell);
                break;
            }
            if (i == 0 || Clear(from, Center(cell))) best = Center(cell);
        }
        return best;
    }

    public bool Clear(Vec2 a, Vec2 b)
    {
        Vec2 d = b - a;
        int steps = (int)(d.Length * 2) + 1;
        for (int i = 1; i <= steps; i++)
            if (_cost[CellAt(a + d * (i / (float)steps))] != 0) return false;
        return true;
    }

    private int Downhill(int cell)
    {
        int best = cell;
        for (int n = 0; n < Around.Length; n++)
            if (Neighbour(cell, n) is >= 0 and var next && _distance[next] < _distance[best]) best = next;
        return best;
    }
}
