namespace IronGambit.Sim;

public sealed class Unit
{
    public required int Id { get; init; }
    public required int Team { get; init; }
    public UnitDef Def { get; internal set; } = null!;
    public Vec2 Pos { get; internal set; }
    public Vec2 PrevPos { get; internal set; }
    public Vec2 Facing { get; internal set; }
    public float Hp { get; internal set; }
    public int Cooldown { get; internal set; }
    public Unit? Target { get; internal set; }
    public bool Alive { get; internal set; } = true;
    /// <summary>Preenchido em construções, que não andam nem são empurradas.</summary>
    public StructureDef? Structure { get; init; }
    /// <summary>Passos que faltam para a construção ficar pronta.</summary>
    public int BuildLeft { get; internal set; }
    /// <summary>Metal que um coletor está levando.</summary>
    public int Cargo { get; internal set; }
    /// <summary>Tiros que restam no carregador.</summary>
    public int Ammo { get; internal set; }
    /// <summary>Passos que faltam para terminar de recarregar.</summary>
    public int Reloading { get; internal set; }
    /// <summary>Parado em modo cerco.</summary>
    public bool Anchored { get; internal set; }
    /// <summary>Passos já gastos se firmando.</summary>
    public int Anchoring { get; internal set; }
    /// <summary>Passos já gastos carregando o tiro.</summary>
    public int Windup { get; internal set; }
    /// <summary>Passos já gastos agachado, antes de investir.</summary>
    public int Bracing { get; internal set; }
    /// <summary>Passos que faltam da investida.</summary>
    public int Charging { get; internal set; }
    /// <summary>Passos até poder investir de novo.</summary>
    internal int ChargeRest;
    internal Vec2 ChargeWay, ChargeFrom;
    internal readonly List<Unit> Trampled = [];
    /// <summary>Construção de onde um coletor saiu.</summary>
    internal Unit? Home;
    internal Vec2 Move, Waypoint;
    /// <summary>Velocidade de quem voa: muda aos poucos, por isso as curvas são largas.</summary>
    internal Vec2 Drift;
}

public sealed class Projectile
{
    public required int Id { get; init; }
    public required Unit Source { get; init; }
    public required Unit Target { get; init; }
    public Vec2 Pos { get; internal set; }
    public Vec2 PrevPos { get; internal set; }
    /// <summary>Multiplica o dano: 0 é tiro errado, acima de 1 é crítico.</summary>
    public float Factor { get; init; } = 1;
    internal Vec2 Aim;
}

public enum BattleEventKind { Fired, Impact, Died }

public readonly record struct BattleEvent(BattleEventKind Kind, Unit Unit, Vec2 Pos);

/// <summary>Combate automático em passos fixos. Mesma entrada, mesmo resultado.</summary>
public class Battle
{
    public const int TicksPerSecond = 30;
    public const float Dt = 1f / TicksPerSecond;
    public const int MaxTicks = 120 * TicksPerSecond;
    public const int Draw = -1;
    private const int RetargetTicks = 10;

    protected readonly List<Unit> _units = [];
    private readonly List<Projectile> _projectiles = [];
    private readonly List<BattleEvent> _events = [];
    protected readonly Rng _rng;
    private int _nextProjectileId, _nextUnitId;

    public Battle(ulong seed) => _rng = new Rng(seed);

    public IReadOnlyList<Unit> Units => _units;
    public IReadOnlyList<Projectile> Projectiles => _projectiles;
    /// <summary>Acontecimentos do último Step, para a parte visual.</summary>
    public IReadOnlyList<BattleEvent> Events => _events;
    public int Tick { get; private set; }
    public bool Finished { get; protected set; }
    /// <summary>0 ou 1; Draw em empate ou enquanto a luta não termina.</summary>
    public int Winner { get; protected set; } = Draw;

    public Unit AddUnit(UnitDef def, int team, Vec2 pos)
    {
        if (team is not (0 or 1)) throw new ArgumentOutOfRangeException(nameof(team));
        if (Tick > 0) throw new InvalidOperationException("A batalha já começou.");
        return Spawn(def, team, pos);
    }

    protected Unit Spawn(UnitDef def, int team, Vec2 pos, StructureDef? structure = null)
    {
        var unit = new Unit
        {
            Id = _nextUnitId++, Structure = structure, Team = team, Def = def, Pos = pos, PrevPos = pos, Hp = def.MaxHp,
            Facing = new Vec2(team == 0 ? 1 : -1, 0), Ammo = def.Magazine,
            Cooldown = _rng.NextInt(def.CooldownTicks), // evita salvas em uníssono
        };
        _units.Add(unit);
        return unit;
    }

    /// <summary>Coloca unidades em grade, centrada em <paramref name="center"/>, com leve variação.</summary>
    public void AddGroup(UnitDef def, int team, Vec2 center, int columns, int rows, float spacing)
    {
        for (int c = 0; c < columns; c++)
            for (int r = 0; r < rows; r++)
            {
                float jitter = spacing * 0.15f;
                AddUnit(def, team, center + new Vec2(
                    (c - (columns - 1) / 2f) * spacing + _rng.Range(-jitter, jitter),
                    (r - (rows - 1) / 2f) * spacing + _rng.Range(-jitter, jitter)));
            }
    }

    public void Step()
    {
        if (Finished) return;
        _events.Clear();
        Tick++;
        BeginStep();
        foreach (var u in _units)
        {
            u.PrevPos = u.Pos;
            u.Move = default;
        }
        foreach (var u in _units)
            if (u.Alive) Act(u);
        Separate();
        foreach (var u in _units)
            if (u.Alive) u.Pos += u.Move;
        Constrain();
        StepProjectiles();
        ResolveDeaths();
        CheckEnd();
    }

    protected virtual void BeginStep() { }
    /// <summary>Corrige posições depois do movimento.</summary>
    protected virtual void Constrain() { }
    /// <summary>O que fazer sem alvo.</summary>
    protected virtual void Advance(Unit u) { }
    /// <summary>Anda até o alvo, no máximo <paramref name="distance"/>.</summary>
    protected virtual void Approach(Unit u, Unit target, float distance) => u.Move = u.Facing * MathF.Min(u.Def.Speed * Dt, distance);

    /// <summary>Há caminho reto para investir por esta distância?</summary>
    protected virtual bool ClearCharge(Unit u, float distance) => true;

    /// <summary>Segue um campo de caminhos, em volta do que barra a passagem.</summary>
    /// <param name="straight">Destino para onde seguir em linha reta quando o campo não leva a lugar nenhum.</param>
    private protected void Follow(Unit u, FlowField field, Vec2? straight = null)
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

    private void Act(Unit u)
    {
        if (u.BuildLeft > 0) return;
        if (u.Cooldown > 0) u.Cooldown--;
        if (u.ChargeRest > 0) u.ChargeRest--;
        if (u.Charging > 0)
        {
            Charge(u);
            return;
        }
        if (u.Reloading > 0 && --u.Reloading == 0) u.Ammo = u.Def.Magazine;
        if (u.Target is not { Alive: true } || (Tick + u.Id) % RetargetTicks == 0)
            u.Target = ChooseTarget(u);
        if (u.Target is not { } target)
        {
            Stand(u);
            u.Windup = u.Bracing = 0;
            Advance(u);
            return;
        }

        Vec2 delta = target.Pos - u.Pos;
        float dist = delta.Length;
        if (dist > 0.0001f) u.Facing = delta * (1f / dist);

        float gap = dist - u.Def.Radius - target.Def.Radius;
        if (Brace(u, gap)) return;
        float range = u.Def.Range, accuracy = u.Def.Accuracy;
        if (u.Def.AnchorRange > 0 && gap <= u.Def.AnchorRange)
        {
            // Ajoelhando não anda nem atira.
            if (u.Anchoring < u.Def.AnchorTicks)
            {
                u.Anchoring++;
                return;
            }
            u.Anchored = true;
            (range, accuracy) = (u.Def.AnchorRange, u.Def.AnchorAccuracy);
        }
        else Stand(u);
        // Atira assim que alcança, mas só para com folga: no limite exato, um empurrão impediria o tiro.
        float stopAt = range * 0.95f;
        if (u.Def.Flying) Circle(u, gap, range);
        else if (!u.Anchored && gap > stopAt) Approach(u, target, gap - stopAt);
        if (gap > range) u.Windup = 0;
        else if (u.Cooldown == 0 && u.Reloading == 0)
        {
            if (u.Windup < u.Def.WindupTicks)
            {
                u.Windup++;
                return;
            }
            u.Windup = 0;
            u.Cooldown = u.Def.CooldownTicks;
            if (u.Def.Magazine > 0 && --u.Ammo <= 0) u.Reloading = u.Def.ReloadTicks;
            // Sorteia só quando há chance envolvida, para não mudar quem não usa.
            float factor = accuracy < 1 && _rng.Range(0, 1) >= accuracy ? 0
                : u.Def.CritChance > 0 && _rng.Range(0, 1) < u.Def.CritChance ? u.Def.CritFactor : 1;
            Vec2 muzzle = u.Pos + u.Facing * u.Def.Radius;
            _projectiles.Add(new Projectile
            {
                Id = _nextProjectileId++, Source = u, Target = target, Factor = factor,
                Pos = muzzle, PrevPos = muzzle, Aim = target.Pos,
            });
            _events.Add(new BattleEvent(BattleEventKind.Fired, u, muzzle));
        }
    }

    /// <summary>Agacha para investir; a direção trava na largada, então quem sair da frente escapa.</summary>
    private bool Brace(Unit u, float gap)
    {
        const float nearest = 0.3f, overshoot = 3;
        var def = u.Def;
        if (def.ChargeRange <= 0) return false;
        if (u.Bracing == 0 && (u.ChargeRest > 0 || gap > def.ChargeRange || gap < def.ChargeRange * nearest || !ClearCharge(u, gap))) return false;
        if (++u.Bracing <= def.ChargeWindupTicks) return true;
        u.Bracing = 0;
        u.ChargeRest = def.ChargeRestTicks;
        u.Charging = (int)MathF.Ceiling((gap + overshoot) / (def.ChargeSpeed * Dt));
        u.ChargeWay = u.Facing;
        u.ChargeFrom = u.Pos - u.Facing * (def.ChargeSpeed * Dt);
        u.Trampled.Clear();
        return true;
    }

    /// <summary>Um passo da investida: atropela os pequenos e para em construções, robôs grandes e pedras.</summary>
    private void Charge(Unit u)
    {
        float step = u.Def.ChargeSpeed * Dt;
        u.Charging--;
        u.Facing = u.ChargeWay;
        bool stopped = (u.Pos - u.ChargeFrom).Length < step * 0.5f;
        u.ChargeFrom = u.Pos;
        foreach (var other in _units)
        {
            if (!other.Alive || other.Team == u.Team || other.Def.Flying || u.Trampled.Contains(other)) continue;
            Vec2 way = other.Pos - u.Pos;
            float gap = other.Structure is { } s ? Building.Outside(way, s.SizeX / 2, s.SizeY / 2).Length : way.Length - other.Def.Radius;
            if (gap > u.Def.Radius + step || way.X * u.ChargeWay.X + way.Y * u.ChargeWay.Y < 0) continue;
            u.Trampled.Add(other);
            other.Hp -= MathF.Max(1, u.Def.ChargeDamage - other.Def.Armor);
            stopped |= other.Structure != null || other.Def.Radius > 1.2f;
        }
        if (stopped) u.Charging = 0;
        else u.Move = u.ChargeWay * step;
    }

    /// <summary>Um número de 0 a 1 que depende só da unidade e do momento: o jeito de cada uma, sem mexer no sorteio da batalha.</summary>
    private static float Whim(Unit u, int era, int trait)
    {
        uint h = (uint)(u.Id + 1) * 73856093 ^ (uint)(era + 1) * 19349663 ^ (uint)trait * 83492791;
        h = (h ^ h >> 13) * 0x5bd1e995;
        h ^= h >> 15;
        return (h & 0xffff) / 65536f;
    }

    /// <summary>De tempos em tempos, cada voadora muda de ideia; o intervalo também é de cada uma.</summary>
    private int Mood(Unit u) => (Tick + u.Id * 31) / MoodTicks(u);
    private static int MoodTicks(Unit u) => 45 + u.Id * 17 % 50;

    /// <summary>Cada ideia começa com uma arrancada; no resto do tempo ela plana.</summary>
    private bool Dashing(Unit u) => (Tick + u.Id * 31) % MoodTicks(u) < MoodTicks(u) * (0.35f + 0.25f * Whim(u, Mood(u), 6));

    /// <summary>De longe, chega serpenteando, em arrancadas.</summary>
    protected void Cruise(Unit u) => Steer(u, u.Facing * (Dashing(u) ? 1 : 0.8f), 0.45f, 0.1f);

    /// <summary>Como um inseto em volta do alvo: arranca para outro ponto, freia, paira devagar e arranca de novo. Nunca para de todo.</summary>
    private void Circle(Unit u, float gap, float range)
    {
        if (gap > range * 0.9f)
        {
            Cruise(u);
            return;
        }
        int mood = Mood(u);
        bool dash = Dashing(u);
        float side = Whim(u, mood, 1) < 0.5f ? -1 : 1, pace = dash ? 1 : 0.22f + 0.15f * Whim(u, mood, 2);
        if (u.Windup > 0) pace = MathF.Max(pace, 0.4f); // atira em movimento
        float wanted = range * (0.5f + 0.32f * Whim(u, mood, 3)), pull = dash ? 0.8f : 0.3f;
        Vec2 across = new(-u.Facing.Y * side, u.Facing.X * side);
        Steer(u, across * pace + u.Facing * Math.Clamp((gap - wanted) * 0.4f, -pull, pull), 0, dash ? 0.17f : 0.1f);
    }

    /// <summary>Leva quem voa na direção pedida (tamanho 1 é a velocidade toda), com curvas largas e distância das companheiras.</summary>
    protected void Steer(Unit u, Vec2 way, float weave, float response)
    {
        const float space = 4.4f;
        way += new Vec2(-way.Y, way.X) * ((Whim(u, Mood(u), 4) * 2 - 1) * weave);
        foreach (var other in _units)
        {
            if (other == u || !other.Alive || !other.Def.Flying || other.Team != u.Team) continue;
            Vec2 away = u.Pos - other.Pos;
            float distance = away.Length;
            if (distance < space && distance > 0.001f) way += away * ((1 - distance / space) * 1.6f / distance);
        }
        if (way.Length > 1) way *= 1 / way.Length;
        float speed = u.Def.Speed * (0.86f + 0.28f * Whim(u, 0, 5));
        u.Drift += (way * speed - u.Drift) * response;
        u.Move = u.Drift * Dt;
    }

    private static void Stand(Unit u)
    {
        u.Anchored = false;
        u.Anchoring = 0;
    }

    protected virtual Unit? ChooseTarget(Unit u)
    {
        Unit? best = null;
        float bestDist = float.MaxValue;
        foreach (var other in _units)
        {
            if (!other.Alive || other.Team == u.Team) continue;
            float d = (other.Pos - u.Pos).LengthSquared;
            if (d < bestDist) { bestDist = d; best = other; }
        }
        return best;
    }

    /// <summary>Afasta unidades sobrepostas; a mais larga cede menos.</summary>
    private void Separate()
    {
        for (int i = 0; i < _units.Count; i++)
        {
            var a = _units[i];
            if (!a.Alive || a.Structure != null) continue;
            for (int j = i + 1; j < _units.Count; j++)
            {
                var b = _units[j];
                if (!b.Alive || b.Structure != null || b.Def.Flying != a.Def.Flying) continue;
                Vec2 delta = b.Pos - a.Pos;
                float min = a.Def.Radius + b.Def.Radius;
                float distSq = delta.LengthSquared;
                if (distSq >= min * min) continue;
                float dist = MathF.Sqrt(distSq);
                Vec2 dir = dist > 0.0001f ? delta * (1f / dist) : new Vec2(0, 1);
                float massA = a.Def.Radius * a.Def.Radius, massB = b.Def.Radius * b.Def.Radius;
                Vec2 push = dir * ((min - dist) * 0.5f / (massA + massB));
                a.Move -= push * massB;
                b.Move += push * massA;
            }
        }
    }

    private void StepProjectiles()
    {
        for (int i = _projectiles.Count - 1; i >= 0; i--)
        {
            var p = _projectiles[i];
            p.PrevPos = p.Pos;
            if (p.Target.Alive) p.Aim = p.Target.Pos;
            Vec2 delta = p.Aim - p.Pos;
            float dist = delta.Length;
            float step = p.Source.Def.ProjectileSpeed * Dt;
            if (dist > step)
            {
                p.Pos += delta * (step / dist);
                continue;
            }
            p.Pos = p.Aim;
            Impact(p);
            _projectiles.RemoveAt(i);
        }
    }

    private void Impact(Projectile p)
    {
        var def = p.Source.Def;
        _events.Add(new BattleEvent(BattleEventKind.Impact, p.Source, p.Pos));
        if (def.SplashRadius <= 0)
        {
            if (p.Target.Alive) p.Target.Hp -= def.DamageTo(p.Target.Def, p.Factor);
            return;
        }
        foreach (var u in _units)
        {
            if (!u.Alive || u.Team == p.Source.Team) continue;
            float reach = def.SplashRadius + u.Def.Radius;
            if ((u.Pos - p.Pos).LengthSquared <= reach * reach) u.Hp -= def.DamageTo(u.Def, p.Factor);
        }
    }

    private void ResolveDeaths()
    {
        foreach (var u in _units)
        {
            if (!u.Alive || u.Hp > 0) continue;
            u.Alive = false;
            _events.Add(new BattleEvent(BattleEventKind.Died, u, u.Pos));
        }
    }

    protected virtual void CheckEnd()
    {
        int a = AliveCount(0), b = AliveCount(1);
        if (a > 0 && b > 0 && Tick < MaxTicks) return;
        Finished = true;
        Winner = a > 0 && b == 0 ? 0 : b > 0 && a == 0 ? 1 : Draw;
    }

    public int AliveCount(int team)
    {
        int n = 0;
        foreach (var u in _units)
            if (u.Alive && u.Team == team) n++;
        return n;
    }

    /// <summary>Impressão digital do estado (FNV-1a), para comparar simulações.</summary>
    public virtual ulong StateHash()
    {
        ulong h = 14695981039346656037UL;
        void Mix(int v) { h = (h ^ (uint)v) * 1099511628211UL; }
        Mix(Tick);
        foreach (var u in _units)
        {
            Mix(BitConverter.SingleToInt32Bits(u.Pos.X));
            Mix(BitConverter.SingleToInt32Bits(u.Pos.Y));
            Mix(BitConverter.SingleToInt32Bits(u.Hp));
            Mix(u.Cooldown);
            Mix(u.Ammo);
            Mix(u.Anchoring);
            Mix(u.Windup);
            Mix(u.Bracing);
            Mix(u.Charging);
        }
        foreach (var p in _projectiles)
        {
            Mix(p.Id);
            Mix(BitConverter.SingleToInt32Bits(p.Pos.X));
            Mix(BitConverter.SingleToInt32Bits(p.Pos.Y));
        }
        return h;
    }
}
