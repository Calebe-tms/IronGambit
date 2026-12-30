namespace IronGambit.Sim;

/// <summary>Um grupo da escaramuça: entra por <paramref name="Entry"/> e, sem inimigo à vista, fica em volta de <paramref name="Post"/>.</summary>
public sealed record Squad(UnitDef Def, int Team, int Count, Vec2 Entry, Vec2 Post)
{
    /// <summary>Sem ninguém à vista, procura o inimigo em vez de esperar.</summary>
    public bool Hunts { get; init; }
}

/// <summary>Luta que não acaba, para observar um cenário: quem cai é reposto e as construções não caem.</summary>
public sealed class Skirmish : Battle
{
    private const float SmallRadius = 0.6f, LargeRadius = 2.4f, Sight = 12;
    private const int RefreshTicks = 10, RestTicks = 3 * TicksPerSecond;

    private readonly IReadOnlyList<Squad> _squads;
    private readonly Dictionary<Unit, (int Squad, Vec2 Spot)> _members = [];
    private readonly int[] _rest;
    private readonly FlowField[,] _fields = new FlowField[2, 2]; // time de quem anda, tamanho

    public MapDef Map { get; }

    public Skirmish(MapDef map, IEnumerable<(StructureDef Def, Vec2 Pos, Vec2 Facing)> buildings, IReadOnlyList<Squad> squads, ulong seed) : base(seed)
    {
        (Map, _squads, _rest) = (map, squads, new int[squads.Count]);
        foreach (var (def, pos, facing) in buildings) Spawn(def.Body, 0, pos, def).Facing = facing;
        for (int i = 0; i < squads.Count; i++) Enter(i, squads[i].Post);
        for (int team = 0; team < 2; team++)
            for (int size = 0; size < 2; size++) _fields[team, size] = new FlowField(map, size == 0 ? SmallRadius : LargeRadius);
        Constrain();
        foreach (var u in _units) u.PrevPos = u.Pos;
        for (int i = 0; i < 4; i++) Refresh(i);
    }

    private void Enter(int index, Vec2 at)
    {
        var squad = _squads[index];
        int columns = (int)MathF.Ceiling(MathF.Sqrt(squad.Count));
        float gap = squad.Def.Radius * 2.6f + 0.5f;
        for (int i = 0; i < squad.Count; i++)
        {
            var place = new Vec2((i % columns - (columns - 1) / 2f) * gap, (i / columns - (columns - 1) / 2f) * gap)
                + new Vec2(_rng.Range(-0.3f, 0.3f), _rng.Range(-0.3f, 0.3f)) * gap;
            _members[Spawn(squad.Def, squad.Team, at + place)] = (index, squad.Post + place);
        }
    }

    protected override void BeginStep()
    {
        foreach (var u in _units)
        {
            if (!u.Alive) _members.Remove(u);
            else if (u.Structure != null) u.Hp = u.Def.MaxHp;
        }
        _units.RemoveAll(u => !u.Alive);
        // O grupo volta inteiro, depois de um fôlego, para a luta vir em ondas.
        for (int i = 0; i < _squads.Count; i++)
        {
            int alive = _members.Values.Count(m => m.Squad == i);
            if (alive > _squads[i].Count / 4 || ++_rest[i] < RestTicks) continue;
            _rest[i] = 0;
            Enter(i, _squads[i].Entry);
        }
        if (Tick % RefreshTicks == 0) Refresh(Tick / RefreshTicks % 4);
    }

    private void Refresh(int i) =>
        _fields[i / 2, i % 2].Compute(_units.Where(u => u.Alive && u.Team != i / 2).Select(u => u.Pos), i / 2, _units);

    private FlowField Field(Unit u) => _fields[u.Team, u.Def.Radius <= SmallRadius ? 0 : 1];

    protected override Unit? ChooseTarget(Unit u)
    {
        if (u.Def.Damage <= 0) return null;
        float sight = u.Def.Range + (u.Structure == null ? Sight : 0), bestScore = float.MaxValue;
        Unit? best = null;
        foreach (var other in _units)
        {
            if (!other.Alive || other.Team == u.Team) continue;
            float gap = (other.Pos - u.Pos).Length - u.Def.Radius - other.Def.Radius;
            // Primeiro quem luta, depois as construções.
            float score = gap + (other.Structure != null ? 8 : 0);
            if (gap > sight || score >= bestScore) continue;
            (best, bestScore) = (other, score);
        }
        return best;
    }

    protected override void Approach(Unit u, Unit target, float distance)
    {
        if (u.Structure != null) return;
        if (Field(u).Clear(u.Pos, u.Pos + u.Facing * distance)) base.Approach(u, target, distance);
        else Follow(u, Field(u));
    }

    protected override void Advance(Unit u)
    {
        if (!_members.TryGetValue(u, out var member)) return;
        if (_squads[member.Squad].Hunts && _units.Exists(e => e.Alive && e.Team != u.Team))
        {
            if (!u.Def.Flying)
            {
                Follow(u, Field(u));
                return;
            }
            Fly(u, _units.Where(e => e.Alive && e.Team != u.Team).MinBy(e => (e.Pos - u.Pos).LengthSquared)!.Pos);
            return;
        }
        Vec2 way = member.Spot - u.Pos;
        float length = way.Length;
        if (u.Def.Flying) Fly(u, member.Spot);
        else if (length > 0.6f)
        {
            u.Facing = way * (1 / length);
            u.Move = u.Facing * MathF.Min(u.Def.Speed * Dt, length);
        }
    }

    private void Fly(Unit u, Vec2 to)
    {
        Vec2 way = to - u.Pos;
        float length = way.Length;
        if (length > 4) u.Facing = way * (1 / length);
        Steer(u, length > 4 ? u.Facing : way * 0.12f, 0.45f, 0.1f);
    }

    protected override void Constrain() => Building.PushOut(_units, Map);

    protected override void CheckEnd() { }
}
