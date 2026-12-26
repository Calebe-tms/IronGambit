namespace IronGambit.Sim;

public enum OrderKind { Build, Sell, Toggle }

/// <summary>Tudo o que um jogador pode fazer. Em rede, basta trocar estas ordens.</summary>
public readonly record struct Order(int Team, OrderKind Kind, string Def, Vec2 Pos);

public enum BuildCheck { Ok, NoMoney, OutOfZone, Occupied, Limit, BlocksPath }

/// <summary>Um modo em que se constrói: o que o cursor de construção precisa saber.</summary>
public interface IBuildSite
{
    bool Finished { get; }
    BuildCheck CanBuild(int team, StructureDef def, Vec2 pos);
    Unit? StructureAt(Vec2 pos);
    void Issue(Order order);
}

/// <summary>Cerco: cada lado constrói fábricas e defesas; as tropas saem em ondas e marcham sozinhas até o núcleo inimigo.</summary>
public sealed class Siege : Battle, IBuildSite
{
    /// <summary>Lado do quadrado da malha de construção, em metros.</summary>
    public const float BuildCell = 2;
    public const int MaxTroops = 140;
    public const int WaveTicks = 25 * TicksPerSecond, FirstWaveTicks = 20 * TicksPerSecond;
    public const int TimeLimit = 30 * 60 * TicksPerSecond;
    public const int StartMoney = 450, BaseIncome = 100, IncomeGrowth = 10, CenterIncome = 40;
    public const float SellRefund = 0.5f;
    private const float SmallRadius = 0.5f, LargeRadius = 1.65f;
    private const int WaypointTicks = 6;

    private readonly IReadOnlyDictionary<string, UnitDef> _troops;
    private readonly Dictionary<string, StructureDef> _structures;
    private readonly List<Order> _orders = [];
    private readonly int[] _money = [StartMoney, StartMoney];
    private readonly NavField[,] _paths = new NavField[2, 2];
    private readonly NavField _trial;
    private readonly Unit[] _cores = new Unit[2];
    private bool _pathsStale = true;

    public MapDef Map { get; }
    public IReadOnlyCollection<StructureDef> Structures => _structures.Values;
    public int Wave { get; private set; }
    public int NextWaveIn { get; private set; } = FirstWaveTicks;
    /// <summary>Time que domina o centro, ou Draw.</summary>
    public int CenterOwner { get; private set; } = Draw;

    public Siege(MapDef map, IReadOnlyDictionary<string, UnitDef> troops, IEnumerable<StructureDef> structures, ulong seed) : base(seed)
    {
        (Map, _troops) = (map, troops);
        _structures = structures.ToDictionary(s => s.Id);
        _trial = new NavField(map, LargeRadius);
        for (int t = 0; t < 2; t++)
        {
            _paths[t, 0] = new NavField(map, SmallRadius);
            _paths[t, 1] = new NavField(map, LargeRadius);
            var core = _structures.Values.Single(s => s.Kind == StructureKind.Core);
            _cores[t] = Spawn(core.Body, t, map.Core(t), core);
        }
        RefreshPaths();
    }

    public int Money(int team) => _money[team];
    public Unit Core(int team) => _cores[team];
    public int TroopCount(int team) => _units.Count(u => u.Alive && u.Team == team && u.Structure == null);
    public int CountOf(int team, StructureDef def) => _units.Count(u => u.Alive && u.Team == team && u.Structure == def);
    public StructureDef Structure(string id) => _structures[id];

    /// <summary>Quanto o time recebe na próxima onda.</summary>
    public int Income(int team) => BaseIncome + Wave * IncomeGrowth + (CenterOwner == team ? CenterIncome : 0)
        + _units.Where(u => u is { Alive: true, BuildLeft: 0 } && u.Team == team).Sum(u => u.Structure?.Income ?? 0);

    /// <summary>A ordem vale no próximo passo.</summary>
    public void Issue(Order order) => _orders.Add(order);

    /// <summary>Encaixa a construção na malha.</summary>
    public static Vec2 Snap(StructureDef def, Vec2 pos)
    {
        static float Axis(float v, float size)
        {
            float shift = (int)(size / BuildCell) % 2 == 0 ? 0 : BuildCell / 2;
            return MathF.Floor((v - shift) / BuildCell + 0.5f) * BuildCell + shift;
        }
        return new(Axis(pos.X, def.SizeX), Axis(pos.Y, def.SizeY));
    }

    public BuildCheck CanBuild(int team, StructureDef def, Vec2 pos)
    {
        float halfX = def.SizeX / 2, halfY = def.SizeY / 2;
        float forward = team == 0 ? pos.X : -pos.X; // cresce em direção ao inimigo
        if (def.Kind == StructureKind.Core || forward + halfX > -Map.BuildLimitX || forward - halfX < -Map.HalfX || MathF.Abs(pos.Y) + halfY > Map.HalfY)
            return BuildCheck.OutOfZone;
        foreach (var o in Map.Obstacles)
        {
            Vec2 away = Outside(o.Pos - pos, halfX, halfY);
            if (away.LengthSquared < o.Radius * o.Radius) return BuildCheck.Occupied;
        }
        foreach (var u in _units)
            if (u is { Alive: true, Structure: { } s }
                && MathF.Abs(u.Pos.X - pos.X) < (s.SizeX + def.SizeX) / 2 - 0.01f && MathF.Abs(u.Pos.Y - pos.Y) < (s.SizeY + def.SizeY) / 2 - 0.01f)
                return BuildCheck.Occupied;
        if (def.Limit > 0 && CountOf(team, def) >= def.Limit) return BuildCheck.Limit;
        if (_money[team] < def.Cost) return BuildCheck.NoMoney;

        // As próprias tropas, mesmo as maiores, precisam conseguir sair. Assim sempre sobra também uma entrada.
        _trial.Compute(Map.Core(1 - team), team, _units, (pos, def));
        bool open = _trial.Reaches(Gate(team, _cores[team].Structure!, Map.Core(team)))
            && (def.Kind != StructureKind.Factory || _trial.Reaches(Gate(team, def, pos)))
            && _units.All(u => !u.Alive || u.Team != team || u.Structure is not { Kind: StructureKind.Factory } s || _trial.Reaches(Gate(team, s, u.Pos)));
        return open ? BuildCheck.Ok : BuildCheck.BlocksPath;
    }

    /// <summary>Lugar em frente à construção, por onde as tropas saem.</summary>
    private static Vec2 Gate(int team, StructureDef def, Vec2 pos) =>
        pos + new Vec2((def.SizeX / 2 + LargeRadius + 0.6f) * (team == 0 ? 1 : -1), 0);

    /// <summary>Parte de um deslocamento que fica fora do retângulo; zero quando está dentro.</summary>
    internal static Vec2 Outside(Vec2 d, float halfX, float halfY) =>
        new(d.X - Math.Clamp(d.X, -halfX, halfX), d.Y - Math.Clamp(d.Y, -halfY, halfY));

    public Unit? StructureAt(Vec2 pos) => _units.Find(u => u is { Alive: true, Structure: { } s }
        && MathF.Abs(u.Pos.X - pos.X) <= s.SizeX / 2 && MathF.Abs(u.Pos.Y - pos.Y) <= s.SizeY / 2);

    /// <summary>Pontos da rota das tropas de um time, do centro até o núcleo inimigo.</summary>
    public List<Vec2> InvasionRoute(int team)
    {
        var route = new List<Vec2> { new(0, 0) };
        for (int i = 0; i < 100; i++)
        {
            Vec2 next = _paths[team, 0].Next(route[^1], out _);
            if (next == route[^1]) break;
            route.Add(next);
        }
        return route;
    }

    protected override void BeginStep()
    {
        _units.RemoveAll(u => !u.Alive);
        // Mesma sequência nos dois computadores, seja qual for a ordem de chegada entre os times.
        foreach (var order in _orders.OrderBy(o => o.Team)) Execute(order);
        _orders.Clear();
        foreach (var u in _units)
            if (u.BuildLeft > 0) u.BuildLeft--;
        if (--NextWaveIn <= 0) StartWave();
        if (Tick % 15 == 0) UpdateCenter();
        if (_pathsStale) RefreshPaths();
    }

    private void Execute(Order order)
    {
        if (order.Kind == OrderKind.Toggle) return;
        if (order.Kind == OrderKind.Sell)
        {
            if (StructureAt(order.Pos) is not { Structure: { Kind: not StructureKind.Core } sold } old || old.Team != order.Team) return;
            _money[order.Team] += (int)(sold.Cost * SellRefund * old.Hp / old.Def.MaxHp);
            _units.Remove(old);
            old.Alive = false;
            _pathsStale = true;
            return;
        }
        if (!_structures.TryGetValue(order.Def, out var def)) return;
        Vec2 pos = Snap(def, order.Pos);
        if (CanBuild(order.Team, def, pos) != BuildCheck.Ok) return;
        _money[order.Team] -= def.Cost;
        var unit = Spawn(def.Body, order.Team, pos, def);
        unit.BuildLeft = (int)(def.BuildSeconds * TicksPerSecond);
        _pathsStale = true;
    }

    private void StartWave()
    {
        for (int t = 0; t < 2; t++) _money[t] += Income(t);
        Wave++;
        NextWaveIn = WaveTicks;
        int[] room = [MaxTroops - TroopCount(0), MaxTroops - TroopCount(1)];
        foreach (var factory in _units.Where(u => u is { BuildLeft: 0, Structure.Produces: not null }).ToArray())
        {
            var troop = _troops[factory.Structure!.Produces!];
            Vec2 gate = Gate(factory.Team, factory.Structure, factory.Pos);
            float gap = troop.Radius * 2.3f, back = factory.Team == 0 ? -1 : 1;
            int perRow = Math.Max(1, (int)(factory.Structure.SizeY / gap));
            for (int i = 0; i < factory.Structure.Count && room[factory.Team]-- > 0; i++)
            {
                int inRow = Math.Min(perRow, factory.Structure.Count - i / perRow * perRow);
                Spawn(troop, factory.Team, gate + new Vec2(-back * (i / perRow) * gap, (i % perRow - (inRow - 1) / 2f) * gap));
            }
        }
    }

    /// <summary>Quem está sozinho no centro o conquista e fica com ele até o outro time conquistar.</summary>
    private void UpdateCenter()
    {
        var here = new bool[2];
        foreach (var u in _units)
            if (u.Alive && u.Structure == null && u.Pos.LengthSquared < Map.CenterRadius * Map.CenterRadius) here[u.Team] = true;
        if (here[0] != here[1]) CenterOwner = here[0] ? 0 : 1;
    }

    private void RefreshPaths()
    {
        _pathsStale = false;
        for (int t = 0; t < 2; t++)
            for (int size = 0; size < 2; size++) _paths[t, size].Compute(Map.Core(1 - t), t, _units);
        foreach (var u in _units) u.Waypoint = default;
    }

    private NavField Path(Unit u) => _paths[u.Team, u.Def.Radius <= SmallRadius ? 0 : 1];

    /// <summary>Prefere quem atira. Muralha só vira alvo quando está no caminho.</summary>
    protected override Unit? ChooseTarget(Unit u)
    {
        if (u.Def.Damage <= 0) return null;
        const float extraSight = 5, passivePenalty = 6;
        float sight = u.Def.Range + (u.Structure == null ? extraSight : 0);
        Unit? best = null;
        float bestScore = float.MaxValue;
        foreach (var other in _units)
        {
            if (!other.Alive || other.Team == u.Team || other.Structure?.Kind == StructureKind.Wall) continue;
            float gap = (other.Pos - u.Pos).Length - u.Def.Radius - other.Def.Radius;
            if (gap > sight) continue;
            float score = gap + (other.Def.Damage > 0 ? 0 : passivePenalty);
            if (score >= bestScore || !Map.CanSee(u.Pos, other.Pos)) continue;
            (best, bestScore) = (other, score);
        }
        return best;
    }

    protected override void Approach(Unit u, Unit target, float distance)
    {
        if (u.Structure != null) return;
        if (target.Structure?.Kind == StructureKind.Wall || !Path(u).Clear(u.Pos, u.Pos + u.Facing * distance)) Advance(u);
        else base.Approach(u, target, distance);
    }

    protected override void Advance(Unit u)
    {
        if (u.Structure != null) return;
        if (u.Waypoint == default || (Tick + u.Id) % WaypointTicks == 0 || (u.Waypoint - u.Pos).LengthSquared < 0.3f)
        {
            u.Waypoint = Path(u).Next(u.Pos, out var blocker);
            if (blocker != null) u.Target = blocker;
        }
        Vec2 way = u.Waypoint - u.Pos;
        float length = way.Length;
        if (length < 0.01f) return;
        Vec2 dir = way * (1f / length);
        u.Move = dir * MathF.Min(u.Def.Speed * Dt, length);
        if (u.Target == null) u.Facing = dir;
    }

    protected override void Constrain() => PushOut(_units, Map);

    /// <summary>Ninguém atravessa rocha, construção ou a borda do mapa.</summary>
    internal static void PushOut(List<Unit> units, MapDef map)
    {
        var solids = units.Where(u => u is { Alive: true, Structure: not null }).ToArray();
        foreach (var u in units)
        {
            if (!u.Alive || u.Structure != null) continue;
            float r = u.Def.Radius;
            foreach (var o in map.Obstacles)
            {
                Vec2 d = u.Pos - o.Pos;
                float min = o.Radius + r, distSq = d.LengthSquared;
                if (distSq >= min * min) continue;
                float dist = MathF.Sqrt(distSq);
                u.Pos = o.Pos + (dist > 0.001f ? d * (min / dist) : new Vec2(0, min));
            }
            foreach (var wall in solids)
            {
                var s = wall.Structure!;
                Vec2 d = u.Pos - wall.Pos;
                float halfX = s.SizeX / 2, halfY = s.SizeY / 2;
                if (MathF.Abs(d.X) >= halfX + r || MathF.Abs(d.Y) >= halfY + r) continue;
                Vec2 away = Outside(d, halfX, halfY);
                float dist = away.Length;
                if (dist >= r) continue;
                if (dist > 0.001f) u.Pos += away * ((r - dist) / dist);
                else if (halfX - MathF.Abs(d.X) < halfY - MathF.Abs(d.Y)) u.Pos += new Vec2((d.X < 0 ? -1 : 1) * (halfX + r) - d.X, 0);
                else u.Pos += new Vec2(0, (d.Y < 0 ? -1 : 1) * (halfY + r) - d.Y);
            }
            u.Pos = new Vec2(Math.Clamp(u.Pos.X, r - map.HalfX, map.HalfX - r), Math.Clamp(u.Pos.Y, r - map.HalfY, map.HalfY - r));
        }
    }

    protected override void CheckEnd()
    {
        if (_units.Exists(u => !u.Alive && u.Structure != null)) _pathsStale = true;
        bool a = _cores[0].Alive, b = _cores[1].Alive;
        if (a && b && Tick < TimeLimit) return;
        Finished = true;
        // No limite de tempo, vence o núcleo mais inteiro.
        float left = MathF.Max(0, _cores[0].Hp), right = MathF.Max(0, _cores[1].Hp);
        Winner = left > right ? 0 : right > left ? 1 : Draw;
    }

    public override ulong StateHash()
    {
        ulong h = base.StateHash();
        foreach (int v in (int[])[_money[0], _money[1], Wave, CenterOwner]) h = (h ^ (uint)v) * 1099511628211UL;
        return h;
    }
}
