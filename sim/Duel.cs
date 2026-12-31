namespace IronGambit.Sim;

/// <summary>Um lado do teste: que unidade e quantas.</summary>
public readonly record struct Side(UnitDef Def, int Count);

/// <summary>Teste de uma unidade contra outra em um mapa: os dois lados se procuram, desviando do que barra o caminho.</summary>
public sealed class Duel : Battle
{
    /// <summary>Distância do centro da luta a cada lado.</summary>
    private const float Start = 17;
    private const int RefreshTicks = 10;

    private readonly MapDef _map;
    private readonly FlowField[,] _fields = new FlowField[2, 2]; // time de quem anda, tamanho

    /// <param name="center">Onde a luta acontece neste mapa.</param>
    public Duel(MapDef map, Side left, Side right, Vec2 center, ulong seed) : base(seed)
    {
        _map = map;
        Enter(left, 0, center);
        Enter(right, 1, center);
        for (int team = 0; team < 2; team++)
            for (int size = 0; size < 2; size++) _fields[team, size] = new FlowField(map, size == 0 ? 0.6f : 2.4f);
        Constrain();
        foreach (var u in _units) u.PrevPos = u.Pos;
        for (int i = 0; i < 4; i++) Refresh(i);
    }

    private void Enter(Side side, int team, Vec2 center)
    {
        int rows = Math.Min(side.Count, 8), columns = (side.Count + rows - 1) / rows;
        float gap = side.Def.Radius * 3 + 1, direction = team == 0 ? -1 : 1;
        for (int i = 0; i < side.Count; i++)
            Spawn(side.Def, team, center + new Vec2(direction * (Start + (i / rows) * gap), (i % rows - (rows - 1) / 2f) * gap));
    }

    protected override void BeginStep()
    {
        if (Tick % RefreshTicks == 0) Refresh(Tick / RefreshTicks % 4);
    }

    private void Refresh(int i) => _fields[i / 2, i % 2].Compute(_units.Where(u => u.Alive && u.Team != i / 2).Select(u => u.Pos));

    protected override void Approach(Unit u, Unit target, float distance)
    {
        var field = _fields[u.Team, u.Def.Radius <= 0.6f ? 0 : 1];
        if (field.Clear(u.Pos, u.Pos + Toward(u, target) * distance)) base.Approach(u, target, distance);
        else Follow(u, field);
    }

    /// <summary>Ninguém atravessa rocha nem sai do mapa; quem voa só para na borda.</summary>
    protected override void Constrain()
    {
        foreach (var u in _units)
        {
            if (!u.Alive) continue;
            float r = u.Def.Radius;
            if (!u.Def.Flying)
            {
                foreach (var o in _map.Obstacles)
                {
                    Vec2 d = u.Pos - o.Pos;
                    float min = o.Radius + r, distSq = d.LengthSquared;
                    if (distSq >= min * min) continue;
                    float dist = MathF.Sqrt(distSq);
                    u.Pos = o.Pos + (dist > 0.001f ? d * (min / dist) : new Vec2(0, min));
                }
                u.Pos = new Vec2(Math.Clamp(u.Pos.X, r - _map.HalfX, _map.HalfX - r), Math.Clamp(u.Pos.Y, r - _map.HalfY, _map.HalfY - r));
            }
            float fromCenter = u.Pos.Length;
            if (fromCenter > _map.Radius - r) u.Pos *= (_map.Radius - r) / fromCenter;
        }
    }
}
