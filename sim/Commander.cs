namespace IronGambit.Sim;

/// <summary>Adversário controlado pelo computador. Segue as mesmas regras e usa as mesmas ordens de um jogador.</summary>
public sealed class Commander(int team, ulong seed)
{
    private const int ThinkTicks = Battle.TicksPerSecond;
    private readonly Rng _rng = new(seed);
    private StructureDef? _plan;

    /// <summary>Chamar antes de cada passo da simulação.</summary>
    public void Think(Siege siege)
    {
        if (siege.Finished || siege.Tick % ThinkTicks != team) return;
        _plan ??= Choose(siege);
        if (siege.Money(team) < _plan.Cost) return;
        if (FindPlace(siege, _plan) is { } pos) siege.Issue(new Order(team, OrderKind.Build, _plan.Id, pos));
        _plan = null;
    }

    private StructureDef Choose(Siege siege)
    {
        int Mine(StructureKind kind) => siege.Units.Count(u => u.Alive && u.Team == team && u.Structure?.Kind == kind);
        StructureDef Of(StructureKind kind) => siege.Structures.First(s => s.Kind == kind);
        StructureDef Making(string troop) => siege.Structures.First(s => s.Produces == troop);

        int factories = Mine(StructureKind.Factory), towers = Mine(StructureKind.Tower), bunkers = Mine(StructureKind.Bunker);
        if (factories == 0) return Making(_rng.NextInt(2) == 0 ? "swarm" : "spider");
        if (Mine(StructureKind.Refinery) < Math.Min(4, factories)) return Of(StructureKind.Refinery);

        // Com tropas inimigas do lado de cá, reforça a defesa.
        float side = team == 0 ? -1 : 1;
        int invaders = siege.Units.Count(u => u.Alive && u.Team != team && u.Structure == null && u.Pos.X * side > siege.Map.BuildLimitX);
        int defences = towers + bunkers;
        if (defences < factories / 2 + (invaders > 3 ? 2 : 0) && defences < 8)
            return Of(towers <= bunkers ? StructureKind.Tower : StructureKind.Bunker);
        if (defences > 1 && Mine(StructureKind.Wall) < defences * 2 && _rng.NextInt(3) == 0) return Of(StructureKind.Wall);

        // Responde ao que o inimigo mais investiu.
        var threat = siege.Units.Where(u => u.Alive && u.Team != team && u.Structure?.Produces != null)
            .GroupBy(u => u.Structure!.Produces!).OrderByDescending(g => g.Sum(u => u.Structure!.Cost)).ThenBy(g => g.Key, StringComparer.Ordinal)
            .FirstOrDefault()?.Key;
        string answer = threat switch { "swarm" => "giant", "giant" => "spider", "spider" => "swarm", _ => "swarm" };
        return Making(_rng.NextInt(4) == 0 ? new[] { "swarm", "giant", "spider" }[_rng.NextInt(3)] : answer);
    }

    /// <summary>Sorteia lugares e fica com o melhor: fábricas atrás, defesas perto da rota do inimigo.</summary>
    private Vec2? FindPlace(Siege siege, StructureDef def)
    {
        var map = siege.Map;
        float side = team == 0 ? -1 : 1;
        var route = siege.InvasionRoute(1 - team);
        var candidates = new List<(float Score, Vec2 Pos)>();
        for (int i = 0; i < 80; i++)
        {
            Vec2 pos = Siege.Snap(def, new Vec2(side * _rng.Range(map.BuildLimitX + 1, map.HalfX), _rng.Range(-map.HalfY, map.HalfY)));
            float fromFront = MathF.Abs(pos.X) - map.BuildLimitX;
            float toRoute = route.Min(p => (p - pos).Length);
            float score = def.Kind switch
            {
                StructureKind.Factory => MathF.Abs(fromFront - 16) + MathF.Max(0, 7 - toRoute) * 2,
                StructureKind.Refinery => -fromFront + MathF.Max(0, 7 - toRoute) * 2,
                StructureKind.Wall => MathF.Abs(fromFront - 4) * 2 + toRoute,
                _ => MathF.Abs(toRoute - 6) + MathF.Abs(fromFront - 10) * 0.7f,
            };
            candidates.Add((score, pos));
        }
        foreach (var (_, pos) in candidates.OrderBy(c => c.Score))
            if (siege.CanBuild(team, def, pos) == BuildCheck.Ok) return pos;
        return null;
    }
}
