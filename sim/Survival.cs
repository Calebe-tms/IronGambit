namespace IronGambit.Sim;

/// <summary>Sobrevivência: uma base no centro, metal que se coleta, energia em rede e 10 ondas vindas de fora.</summary>
public sealed class Survival : Battle, IBuildSite
{
    public const int Player = 0, Enemy = 1;
    public const int FirstWaveTicks = 90 * TicksPerSecond, WaveTicks = 70 * TicksPerSecond;
    public const int StartMetal = 600, MaxTroops = 120, CargoSize = 10;
    public const float BuildReach = 55, SellRefund = 0.5f;
    private const float SmallRadius = 0.5f, LargeRadius = 1.65f, HuntRange = 25, DropReach = 3, MineReach = 4;
    private const int MineTicks = 4, RespawnTicks = 20 * TicksPerSecond, NetworkTicks = 10, RefreshTicks = 3;

    public static readonly UnitDef Collector = new("collector", "Coletor", 160, 0, 0, 2, 0.5f, 30, 1, 0);

    /// <summary>O que vem em cada onda.</summary>
    private static readonly (string Troop, int Count)[][] Waves =
    [
        [("skitterling", 10)],
        [("skitterling", 16)],
        [("skitterling", 24)],
        [("skitterling", 32), ("stingwing", 3)],
        [("skitterling", 42), ("stingwing", 4)],
        [("skitterling", 54), ("stingwing", 6)],
        [("skitterling", 68), ("stingwing", 8)],
        [("skitterling", 84), ("stingwing", 10)],
        [("skitterling", 100), ("stingwing", 12)],
        [("skitterling", 130), ("stingwing", 16)],
    ];
    public static int WaveCount => Waves.Length;

    private enum Goal { PlayerThings, Enemies, Metal, Drop, Bunkers }

    private readonly IReadOnlyDictionary<string, UnitDef> _troops;
    private readonly Dictionary<string, StructureDef> _structures;
    private readonly List<Order> _orders = [];
    private readonly Dictionary<(Goal, int Size), FlowField> _fields = [];
    private readonly (Goal Goal, int Size)[] _refresh;
    private readonly Dictionary<Unit, List<Unit>> _garrisons = [];
    private readonly Dictionary<Unit, float> _progress = [];
    private readonly Dictionary<Unit, int> _respawn = [];
    private readonly HashSet<Unit> _off = [], _powered = [];
    private readonly List<(Unit Troop, Unit Bunker)> _entering = [];
    private int _nextRefresh;
    private readonly Vec2[] _entries;

    public MapDef Map { get; }
    public IReadOnlyList<Deposit> Deposits { get; }
    public Unit Core { get; }
    public int Metal { get; private set; } = StartMetal;
    public int EnergySupply { get; private set; }
    public int EnergyDemand { get; private set; }
    /// <summary>1 quando há energia para tudo; menos que isso, fábricas e torres ficam mais lentas.</summary>
    public float Efficiency => EnergyDemand <= EnergySupply ? 1 : EnergySupply / (float)EnergyDemand;
    /// <summary>Ondas que já saíram.</summary>
    public int Wave { get; private set; }
    public int NextWaveIn { get; private set; } = FirstWaveTicks;
    /// <summary>De onde vem a próxima onda.</summary>
    public List<Vec2> NextEntries { get; } = [];
    public IReadOnlyCollection<StructureDef> Structures => _structures.Values;

    public Survival(IReadOnlyDictionary<string, UnitDef> troops, IEnumerable<StructureDef> structures, SurvivalMap ground, ulong seed) : base(seed)
    {
        _troops = troops;
        _structures = structures.ToDictionary(s => s.Id);
        _entries = ground.Entries;
        (Map, var deposits) = ground.Create(seed);
        Deposits = deposits;
        foreach (var goal in Enum.GetValues<Goal>())
            for (int size = 0; size < 2; size++)
            {
                if (size == 1 && goal is Goal.Metal or Goal.Drop or Goal.Bunkers) continue; // coletores e drones são pequenos
                _fields[(goal, size)] = new FlowField(Map, size == 0 ? SmallRadius : LargeRadius);
            }
        _refresh = [.. _fields.Keys];
        var core = _structures.Values.Single(s => s.Kind == StructureKind.Core);
        Core = Spawn(core.Body, Player, ground.Base, core);
        Core.Facing = new Vec2(0, 1); // o portão fica para o sul
        for (int i = 0; i < core.Collectors; i++) SpawnCollector(Core);
        PlanWave();
        UpdateNetwork();
        foreach (var key in _refresh) Refresh(key);
    }

    public StructureDef Structure(string id) => _structures[id];
    public void Issue(Order order) => _orders.Add(order);
    public int EnemiesLeft => _units.Count(u => u.Alive && u.Team == Enemy);
    public int Troops => _units.Count(IsTroop) + _garrisons.Values.Sum(g => g.Count);
    public int Collectors => _units.Count(u => u.Alive && u.Def == Collector);
    public bool Powered(Unit u) => _powered.Contains(u);
    public bool SwitchedOff(Unit u) => _off.Contains(u);
    public int SlotsUsed(Unit bunker) => _garrisons.TryGetValue(bunker, out var g) ? g.Count : 0;
    private static bool IsTroop(Unit u) => u is { Alive: true, Team: Player, Structure: null } && u.Def != Collector;

    public BuildCheck CanBuild(int team, StructureDef def, Vec2 pos)
    {
        float halfX = def.SizeX / 2, halfY = def.SizeY / 2;
        if (team != Player || def.Kind == StructureKind.Core || MathF.Abs(pos.X) + halfX > Map.HalfX || MathF.Abs(pos.Y) + halfY > Map.HalfY)
            return BuildCheck.OutOfZone;
        if (new Vec2(MathF.Abs(pos.X) + halfX, MathF.Abs(pos.Y) + halfY).Length > Map.Radius) return BuildCheck.Occupied;
        foreach (var o in Map.Obstacles)
            if (Building.Outside(o.Pos - pos, halfX, halfY).LengthSquared < o.Radius * o.Radius) return BuildCheck.Occupied;
        foreach (var d in Deposits)
            if (d.Left > 0 && Building.Outside(d.Pos - pos, halfX, halfY).LengthSquared < 4) return BuildCheck.Occupied;
        bool near = false;
        foreach (var u in _units)
        {
            if (u is not { Alive: true, Structure: { } s }) continue;
            if (MathF.Abs(u.Pos.X - pos.X) < (s.SizeX + def.SizeX) / 2 - 0.01f && MathF.Abs(u.Pos.Y - pos.Y) < (s.SizeY + def.SizeY) / 2 - 0.01f)
                return BuildCheck.Occupied;
            near |= (u.Pos - pos).Length <= BuildReach;
        }
        if (!near) return BuildCheck.OutOfZone;
        return Metal < def.Cost ? BuildCheck.NoMoney : BuildCheck.Ok;
    }

    /// <summary>Põe um invasor no campo fora das ondas, para os testes.</summary>
    internal Unit AddEnemy(string id, Vec2 pos) => Spawn(_troops[id], Enemy, pos);

    public Unit? StructureAt(Vec2 pos) => _units.Find(u => u is { Alive: true, Structure: { } s }
        && MathF.Abs(u.Pos.X - pos.X) <= s.SizeX / 2 && MathF.Abs(u.Pos.Y - pos.Y) <= s.SizeY / 2);

    protected override void BeginStep()
    {
        _units.RemoveAll(u => !u.Alive);
        foreach (var order in _orders) Execute(order);
        _orders.Clear();
        foreach (var u in _units)
            if (u.BuildLeft > 0 && --u.BuildLeft == 0 && u.Structure!.Collectors > 0)
                for (int i = 0; i < u.Structure.Collectors; i++) SpawnCollector(u);
        if (Tick % NetworkTicks == 0) UpdateNetwork();
        Produce();
        ReplaceCollectors();
        if (Wave < WaveCount && --NextWaveIn <= 0) StartWave();
        RefreshNextPath();
    }

    private void Execute(Order order)
    {
        if (order.Team != Player) return;
        if (order.Kind == OrderKind.Build)
        {
            if (!_structures.TryGetValue(order.Def, out var def)) return;
            Vec2 pos = Building.Snap(def, order.Pos);
            if (CanBuild(Player, def, pos) != BuildCheck.Ok) return;
            Metal -= def.Cost;
            var built = Spawn(def.Body, Player, pos, def);
            // A frente fica para fora da base: frestas e canhões olham o campo.
            built.Facing = MathF.Abs(pos.X) >= MathF.Abs(pos.Y) ? new Vec2(MathF.Sign(pos.X), 0) : new Vec2(0, MathF.Sign(pos.Y));
            built.BuildLeft = Math.Max(1, (int)(def.BuildSeconds * TicksPerSecond));
            return;
        }
        if (StructureAt(order.Pos) is not { Structure: { Kind: not StructureKind.Core } s } unit) return;
        if (order.Kind == OrderKind.Sell)
        {
            Metal += (int)(s.Cost * SellRefund * unit.Hp / unit.Def.MaxHp);
            unit.Alive = false;
            _units.Remove(unit);
            Release(unit);
        }
        else if (s.Kind is StructureKind.Factory or StructureKind.Tower or StructureKind.Bunker)
        {
            if (!_off.Remove(unit))
            {
                _off.Add(unit);
                if (s.Kind == StructureKind.Bunker) Release(unit);
            }
        }
        UpdateNetwork();
    }

    /// <summary>Liga a rede a partir do núcleo e ajusta quem consome ou abriga.</summary>
    private void UpdateNetwork()
    {
        _off.RemoveWhere(u => !u.Alive);
        _powered.Clear();
        var built = _units.Where(u => u is { Alive: true, Structure: not null, BuildLeft: 0 }).ToArray();
        var nodes = new Queue<Unit>([Core]);
        _powered.Add(Core);
        while (nodes.TryDequeue(out var node))
        {
            float radius = node.Structure!.PowerRadius;
            foreach (var u in built)
                if ((u.Pos - node.Pos).LengthSquared <= radius * radius && _powered.Add(u) && u.Structure!.PowerRadius > 0)
                    nodes.Enqueue(u);
        }
        EnergySupply = _powered.Sum(u => Math.Max(0, u.Structure!.Energy));
        EnergyDemand = -_powered.Where(u => !_off.Contains(u)).Sum(u => Math.Min(0, u.Structure!.Energy));

        foreach (var u in built)
        {
            var s = u.Structure!;
            if (s.Kind == StructureKind.Tower)
                u.Def = !_powered.Contains(u) || _off.Contains(u) || EnergySupply == 0 ? s.Body with { Damage = 0 }
                    : s.Body with { CooldownTicks = (int)MathF.Round(s.CooldownTicks / Efficiency) };
            else if (s.Kind == StructureKind.Bunker) Arm(u);
        }
    }

    /// <summary>O tiro do bunker leva o dano por segundo de todos que estão dentro.</summary>
    private void Arm(Unit bunker)
    {
        var s = bunker.Structure!;
        float damage = s.Damage, range = s.Range;
        if (_garrisons.TryGetValue(bunker, out var inside))
            foreach (var t in inside)
            {
                damage += t.Def.Damage * s.CooldownTicks / t.Def.CooldownTicks;
                range = MathF.Max(range, t.Def.Range);
            }
        bunker.Def = s.Body with { Damage = damage, Range = range };
    }

    private void Produce()
    {
        int room = MaxTroops - Troops;
        foreach (var factory in _units.Where(u => u is { Alive: true, BuildLeft: 0, Structure.Produces: not null }).ToArray())
        {
            if (room <= 0 || _off.Contains(factory) || !_powered.Contains(factory)) continue;
            var s = factory.Structure!;
            float total = s.ProduceSeconds * TicksPerSecond, done = _progress.GetValueOrDefault(factory);
            done = MathF.Min(total, done + Efficiency);
            if (done >= total && Metal >= s.UnitCost)
            {
                Metal -= s.UnitCost;
                done = 0;
                room--;
                var troop = _troops[s.Produces!];
                Spawn(troop, Player, factory.Pos + new Vec2(0, s.SizeY / 2 + troop.Radius + 0.6f));
            }
            _progress[factory] = done;
        }
    }

    private void SpawnCollector(Unit home)
    {
        var s = home.Structure!;
        int side = _rng.NextInt(2) * 2 - 1;
        var at = home.Pos + new Vec2(_rng.Range(-s.SizeX / 2, s.SizeX / 2), side * (s.SizeY / 2 + 1));
        Spawn(Collector, Player, at).Home = home;
    }

    /// <summary>Coletor destruído volta depois de um tempo, enquanto a casa dele existir.</summary>
    private void ReplaceCollectors()
    {
        foreach (var home in _units.Where(u => u is { Alive: true, BuildLeft: 0, Structure.Collectors: > 0 }).ToArray())
        {
            if (_units.Count(u => u.Alive && u.Home == home) >= home.Structure!.Collectors) _respawn.Remove(home);
            else if (!_respawn.TryGetValue(home, out int left)) _respawn[home] = RespawnTicks;
            else if (left > 1) _respawn[home] = left - 1;
            else
            {
                SpawnCollector(home);
                _respawn.Remove(home);
            }
        }
    }

    private void PlanWave()
    {
        NextEntries.Clear();
        int first = _rng.NextInt(_entries.Length), entries = Wave < 4 ? 1 : Wave < 8 ? 2 : 3;
        for (int i = 0; i < entries; i++)
            // Entradas afastadas umas das outras; o passo não pode voltar sempre à mesma.
            NextEntries.Add(_entries[(first + i * (_entries.Length % 3 == 0 ? 1 : 3)) % _entries.Length]);
    }

    private void StartWave()
    {
        int n = 0;
        foreach (var (id, count) in Waves[Wave])
            for (int i = 0; i < count; i++, n++)
            {
                var entry = NextEntries[n % NextEntries.Count];
                var def = _troops[id];
                var at = entry + new Vec2(_rng.Range(-12, 12), _rng.Range(-12, 12));
                Spawn(def, Enemy, at);
            }
        Wave++;
        NextWaveIn = WaveTicks;
        if (Wave < WaveCount) PlanWave();
    }

    private bool HasRoom(Unit bunker, UnitDef troop) =>
        troop.Radius < 1 && bunker is { Alive: true, BuildLeft: 0, Structure.Slots: > 0 } && !_off.Contains(bunker)
        && SlotsUsed(bunker) < bunker.Structure.Slots;

    private void Release(Unit bunker)
    {
        if (!_garrisons.Remove(bunker, out var inside)) return;
        int i = 0;
        foreach (var t in inside)
        {
            var s = bunker.Structure!;
            var at = bunker.Pos + new Vec2((i % 4 - 1.5f) * 1.5f, (i / 4 % 2 == 0 ? 1 : -1) * (s.SizeY / 2 + 2));
            Spawn(t.Def, Player, at).Hp = t.Hp;
            i++;
        }
    }

    /// <summary>Um caminho a cada poucos passos, só entre os que alguém vai usar: cada um cobre o mapa inteiro.</summary>
    private void RefreshNextPath()
    {
        if (Tick % RefreshTicks != 0) return;
        bool fighting = _units.Exists(u => u.Alive && u.Team == Enemy);
        bool shelter = _units.Exists(u => u.Alive && u.Structure?.Slots > 0);
        for (int i = 0; i < _refresh.Length; i++)
        {
            var key = _refresh[_nextRefresh++ % _refresh.Length];
            if (!fighting && key.Goal is Goal.PlayerThings or Goal.Enemies || !shelter && key.Goal == Goal.Bunkers) continue;
            Refresh(key);
            return;
        }
    }

    private void Refresh((Goal Goal, int Size) key)
    {
        var goals = key.Goal switch
        {
            Goal.PlayerThings => _units.Where(u => u.Alive && u.Team == Player && u.Structure?.Kind != StructureKind.Wall).Select(u => u.Pos),
            Goal.Enemies => _units.Where(u => u.Alive && u.Team == Enemy).Select(u => u.Pos),
            Goal.Metal => Deposits.Where(d => d.Left > 0).Select(d => d.Pos),
            Goal.Drop => _units.Where(u => u is { Alive: true, BuildLeft: 0, Structure.Kind: StructureKind.Core or StructureKind.Depot }).Select(u => u.Pos),
            _ => _units.Where(u => u.Alive && u.Structure?.Slots > 0 && u.BuildLeft == 0 && !_off.Contains(u)
                && SlotsUsed(u) < u.Structure.Slots).Select(u => u.Pos),
        };
        _fields[key].Compute(goals, key.Goal == Goal.PlayerThings ? Enemy : Player, _units);
    }

    protected override Unit? ChooseTarget(Unit u)
    {
        if (u.Def.Damage <= 0) return null;
        const float extraSight = 6, passivePenalty = 6;
        float sight = u.Def.Range + (u.Structure == null ? extraSight : 0);
        Unit? best = null;
        float bestScore = float.MaxValue;
        foreach (var other in _units)
        {
            if (!other.Alive || other.Team == u.Team || other.Structure?.Kind == StructureKind.Wall) continue;
            float gap = (other.Pos - u.Pos).Length - u.Def.Radius - other.Def.Radius;
            if (gap > sight) continue;
            float score = gap + (other.Def.Damage > 0 ? 0 : passivePenalty);
            // Quem voa está acima das casas: vê e é visto por cima delas.
            if (score >= bestScore || !u.Def.Flying && !other.Def.Flying && !Map.CanSee(u.Pos, other.Pos)) continue;
            (best, bestScore) = (other, score);
        }
        return best;
    }

    protected override void Approach(Unit u, Unit target, float distance)
    {
        if (u.Structure != null) return;
        if (u.Def.Flying)
        {
            base.Approach(u, target, distance);
            return;
        }
        var field = Field(u, u.Team == Enemy ? Goal.PlayerThings : Goal.Enemies);
        if (target.Structure?.Kind != StructureKind.Wall && field.Clear(u.Pos, u.Pos + u.Facing * distance)) base.Approach(u, target, distance);
        else Follow(u, field);
    }

    protected override void Advance(Unit u)
    {
        if (u.Structure != null) return;
        if (u.Def == Collector) Collect(u);
        else if (u.Team == Enemy)
        {
            if (u.Def.Flying) FlyToPlayer(u);
            else Follow(u, Field(u, Goal.PlayerThings));
        }
        else Guard(u);
    }

    /// <summary>Voa em linha reta até a coisa mais próxima do jogador que não seja muralha.</summary>
    private void FlyToPlayer(Unit u)
    {
        var prey = _units.Where(p => p.Alive && p.Team == Player && p.Structure?.Kind != StructureKind.Wall)
            .MinBy(p => (p.Pos - u.Pos).LengthSquared);
        if (prey == null) return;
        Vec2 way = prey.Pos - u.Pos;
        float length = way.Length;
        if (length < 0.01f) return;
        u.Facing = way * (1f / length);
        u.Move = u.Facing * MathF.Min(u.Def.Speed * Dt, length);
    }

    /// <summary>Enche os bunkers; depois, vai atrás do inimigo; sem inimigo, volta para perto da base.</summary>
    private void Guard(Unit u)
    {
        var bunker = _units.Where(b => HasRoom(b, u.Def)).MinBy(b => (b.Pos - u.Pos).LengthSquared);
        bool pressed = _units.Any(e => e.Alive && e.Team == Enemy && (e.Pos - u.Pos).LengthSquared < HuntRange * HuntRange);
        if (bunker != null && !pressed)
        {
            float reach = MathF.Max(bunker.Structure!.SizeX, bunker.Structure.SizeY) / 2 + u.Def.Radius + DropReach;
            if ((bunker.Pos - u.Pos).LengthSquared <= reach * reach) _entering.Add((u, bunker));
            else Follow(u, Field(u, Goal.Bunkers, small: true), bunker.Pos); // quem cabe no bunker é pequeno
            return;
        }
        var enemies = Field(u, Goal.Enemies);
        if (enemies.HasGoal && _units.Exists(e => e.Alive && e.Team == Enemy)) Follow(u, enemies);
        else if ((u.Pos - Core.Pos).LengthSquared > 28 * 28) Follow(u, Field(u, Goal.Drop, small: true), Core.Pos);
    }

    private void Collect(Unit u)
    {
        if (u.Cargo >= CargoSize || u.Cargo > 0 && !Deposits.Any(d => d.Left > 0))
        {
            var drop = _units.Where(b => b is { Alive: true, BuildLeft: 0, Structure.Kind: StructureKind.Core or StructureKind.Depot })
                .MinBy(b => (b.Pos - u.Pos).LengthSquared);
            if (drop == null) return;
            var s = drop.Structure!;
            if (Building.Outside(u.Pos - drop.Pos, s.SizeX / 2, s.SizeY / 2).Length <= DropReach)
            {
                Metal += u.Cargo;
                u.Cargo = 0;
            }
            else Follow(u, _fields[(Goal.Drop, 0)], drop.Pos);
            return;
        }
        Deposit? nearest = null;
        foreach (var d in Deposits)
            if (d.Left > 0 && (nearest == null || (d.Pos - u.Pos).LengthSquared < (nearest.Pos - u.Pos).LengthSquared)) nearest = d;
        if (nearest == null) return;
        if ((nearest.Pos - u.Pos).LengthSquared <= MineReach * MineReach)
        {
            Vec2 to = nearest.Pos - u.Pos;
            if (to.Length > 0.1f) u.Facing = to * (1 / to.Length);
            if ((Tick + u.Id) % MineTicks == 0)
            {
                nearest.Left--;
                u.Cargo++;
            }
        }
        else Follow(u, _fields[(Goal.Metal, 0)], nearest.Pos);
    }

    private FlowField Field(Unit u, Goal goal, bool small = false) => _fields[(goal, small || u.Def.Radius <= SmallRadius ? 0 : 1)];

    /// <param name="straight">Destino para onde seguir em linha reta quando o campo não leva a lugar nenhum.</param>
    private void Follow(Unit u, FlowField field, Vec2? straight = null)
    {
        if (u.Waypoint == default || (Tick + u.Id) % 6 == 0 || (u.Waypoint - u.Pos).LengthSquared < 1)
        {
            u.Waypoint = field.Next(u.Pos, out var blocker);
            if (blocker != null && u.Def.Damage > 0) u.Target = blocker;
            if (straight is { } goal && (field.Clear(u.Pos, goal) || (u.Waypoint - u.Pos).LengthSquared < 1)) u.Waypoint = goal;
        }
        Vec2 way = u.Waypoint - u.Pos;
        float length = way.Length;
        if (length < 0.01f) return;
        Vec2 dir = way * (1f / length);
        u.Move = dir * MathF.Min(u.Def.Speed * Dt, length);
        if (u.Target == null) u.Facing = dir;
    }

    protected override void Constrain() => Building.PushOut(_units, Map);

    protected override void CheckEnd()
    {
        foreach (var (troop, bunker) in _entering)
        {
            if (!troop.Alive || !HasRoom(bunker, troop.Def)) continue;
            troop.Alive = false;
            if (!_garrisons.TryGetValue(bunker, out var inside)) _garrisons[bunker] = inside = [];
            inside.Add(troop);
            Arm(bunker);
        }
        _entering.Clear();
        // Bunker destruído devolve quem estava dentro.
        foreach (var bunker in _garrisons.Keys.Where(b => !b.Alive).ToArray()) Release(bunker);

        bool alive = Core.Alive;
        if (alive && (Wave < WaveCount || _units.Exists(u => u.Alive && u.Team == Enemy))) return;
        Finished = true;
        Winner = alive ? Player : Enemy;
    }

    public override ulong StateHash()
    {
        ulong h = base.StateHash();
        foreach (int v in (int[])[Metal, Wave, Troops]) h = (h ^ (uint)v) * 1099511628211UL;
        return h;
    }
}
