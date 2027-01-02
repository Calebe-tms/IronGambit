namespace IronGambit.Sim;

public enum Build { Guard, Tower, Wall }

/// <summary>Um estoque no chão.</summary>
public sealed class Crate
{
    public required Vec2 Pos { get; init; }
    public required int Value { get; init; }
}

/// <summary>
/// Partida de teste: herói e squad saem da base para destruir os ninhos enquanto as ondas atacam o Núcleo.
/// Time 0 é o jogador. Vence derrubando todos os ninhos ou aguentando todas as ondas; perde se o Núcleo cair.
/// </summary>
public sealed class Match : Battle
{
    private const float Sight = 8, EnemySight = 14, Home = 24, Leash = 14, GuardLeash = 7, Cell = 3;

    private readonly MapDef _ground;
    private readonly Dictionary<string, UnitDef> _defs;
    private readonly Dictionary<Unit, Vec2> _post = [];
    private readonly HashSet<Unit> _squad = [], _raiders = [];
    private readonly Dictionary<Unit, int> _loot = []; // quanto cada saqueador carrega
    private readonly HashSet<Unit> _paid = [];
    private readonly List<Crate> _crates = [];
    private FlowField _home = null!, _order = null!, _follow = null!, _flee = null!;
    private Vec2? _destination;
    private float _channel, _lastHeroHp, _grenadeWait, _reviving, _stun;
    private int _wave, _followAge;

    public MatchRules Rules { get; }
    public Unit Core { get; }
    public Unit Hero { get; private set; }
    public IReadOnlyList<Unit> Nests { get; }
    public IReadOnlyList<Crate> Crates => _crates;
    public IEnumerable<Unit> Squad => _squad.Where(u => u.Alive);
    public int Money { get; private set; }
    /// <summary>Valor que o squad carrega e ainda não entregou na base.</summary>
    public List<int> Carried { get; } = [];
    public int WavesSent => _wave;
    public float WaveIn { get; private set; }
    /// <summary>De onde vem a próxima onda.</summary>
    public Unit? NextFrom { get; private set; }
    public bool WaveActive => _raiders.Any(u => u.Alive);
    public bool HeroDown => !Hero.Alive;
    public bool Holding { get; private set; }
    public float Channel => _channel;
    public float GrenadeWait => _grenadeWait;
    public int SlotsUsed => _squad.Count(u => u.Alive);
    public int Slots => Rules.Slots + Nests.Count(n => !n.Alive);
    public bool AtBase => !HeroDown && (Hero.Pos - Core.Pos).Length < Home;
    /// <summary>Último aviso para o jogador e quando foi dado.</summary>
    public (string Text, int Tick) Notice { get; private set; } = ("", -1000);
    public MapDef Ground => _ground;

    /// <param name="ground">O terreno, sem as construções da partida.</param>
    public Match(MatchRules rules, MapDef ground, ulong seed) : base(seed)
    {
        (Rules, _ground, Money, WaveIn) = (rules, ground, rules.StartMoney, rules.FirstWave);
        _defs = rules.Units.ToDictionary(d => d.Id);
        Core = Put("core", 0, default);
        foreach (var w in rules.Walls) Put("wall", 0, new Vec2(w[0], w[1]));
        foreach (var t in rules.Towers) Put("tower", 0, new Vec2(t[0], t[1]));
        foreach (var g in rules.Guards) Put("guard", 0, new Vec2(g[0], g[1]));
        Hero = Put("hero", 0, new Vec2(0, 10));
        _lastHeroHp = Hero.Hp;
        Join("rifleman", new Vec2(-3, 12));
        Join("medic", new Vec2(3, 12));
        var nests = new List<Unit>();
        foreach (var n in rules.Nests)
        {
            var at = new Vec2(n.At[0], n.At[1]);
            nests.Add(Put("nest", 1, at));
            int k = 0;
            foreach (var (id, count) in ((string, int)[])[("skitterling", n.Skitterling), ("stingwing", n.Stingwing), ("shield", n.Shield)])
                for (int i = 0; i < count; i++, k++)
                    Put(id, 1, at + new Vec2(MathF.Cos(k * 2.4f), MathF.Sin(k * 2.4f)) * (8 + k % 3 * 2.5f));
            foreach (var c in n.Crates) _crates.Add(new Crate { Pos = new Vec2(c[0], c[1]), Value = rules.CrateValue });
        }
        Nests = nests;
        NextFrom = Nests[_rng.NextInt(Nests.Count)];
        Rebuild();
        _order = Field();
        _follow = Field();
        _flee = Field();
        Say("Proteja o Núcleo. Destrua os três ninhos ou aguente todas as ondas.");
    }

    public UnitDef Def(string id) => _defs[id];
    public string NameOfNest(Unit nest) => Rules.Nests[Nests.ToList().IndexOf(nest)].Name;
    private void Say(string text) => Notice = (text, Tick);

    private Unit Put(string id, int team, Vec2 pos)
    {
        var unit = Spawn(_defs[id], team, pos);
        _post[unit] = pos;
        return unit;
    }

    private void Join(string id, Vec2 pos) => _squad.Add(Put(id, 0, pos));

    private static bool IsBuilding(Unit u) => u.Def.Speed <= 0;

    private FlowField Field()
    {
        var walls = _units.Where(u => u.Alive && IsBuilding(u)).Select(u => new Obstacle(ObstacleKind.Building, u.Pos.X, u.Pos.Y, u.Def.Radius));
        return new FlowField(_ground with { Obstacles = [.. _ground.Obstacles, .. walls] }, 0.7f, Cell);
    }

    /// <summary>Refaz o caminho até o Núcleo quando uma construção surge ou cai.</summary>
    private void Rebuild()
    {
        _home = Field();
        _home.Compute([Core.Pos]);
    }

    // ---- Ordens do jogador ----

    public void MoveTo(Vec2 point)
    {
        if (Finished || HeroDown || _stun > 0) return;
        _destination = point;
        _channel = 0;
        _order.Compute([point]);
    }

    /// <summary>Manda o squad ficar onde está, ou voltar a seguir o herói.</summary>
    public void ToggleHold()
    {
        Holding = !Holding;
        foreach (var u in Squad) _post[u] = u.Pos;
        Say(Holding ? "Squad segurando a posição." : "Squad seguindo o herói.");
    }

    public bool Grenade(Vec2 at)
    {
        if (Finished || HeroDown || _grenadeWait > 0 || (at - Hero.Pos).Length > Rules.GrenadeRange) return false;
        _grenadeWait = Rules.GrenadeCooldown;
        foreach (var u in _units)
            if (u.Alive && u.Team == 1 && (u.Pos - at).Length <= Rules.GrenadeRadius + u.Def.Radius) u.Hp -= Rules.GrenadeDamage;
        return true;
    }

    /// <summary>Começa a voltar à base.</summary>
    public void Return()
    {
        if (Finished || HeroDown || AtBase || _channel > 0) return;
        _channel = Rules.ChannelSeconds;
        _destination = null;
        _lastHeroHp = Hero.Hp;
        Say("Canalizando o retorno...");
    }

    public void CallWave()
    {
        if (Finished || _wave >= Rules.Waves.Length || WaveIn <= 5) return;
        int bonus = (int)(WaveIn / 2);
        Money += bonus;
        WaveIn = 0;
        Say($"Onda chamada antes da hora: +{bonus}");
    }

    public bool Recruit(string id)
    {
        int cost = id == "medic" ? Rules.RecruitMedic : Rules.RecruitRifleman;
        if (Finished || !AtBase || SlotsUsed >= Slots || Money < cost) return false;
        Money -= cost;
        Join(id, Hero.Pos + new Vec2(_rng.Range(-3, 3), 3));
        return true;
    }

    public int Cost(Build build) => build switch { Build.Guard => Rules.GuardCost, Build.Tower => Rules.TowerCost, _ => Rules.WallCost };
    public static string IdOf(Build build) => build switch { Build.Guard => "guard", Build.Tower => "tower", _ => "wall" };

    /// <summary>Qualquer lugar de chão livre vale.</summary>
    public bool CanPlace(Build build, Vec2 at)
    {
        float r = _defs[IdOf(build)].Radius;
        return at.Length < _ground.Radius - r
            && _ground.Obstacles.All(o => (o.Pos - at).Length > o.Radius + r)
            && _units.All(u => !u.Alive || !IsBuilding(u) || (u.Pos - at).Length > u.Def.Radius + r - 0.4f);
    }

    public bool Place(Build build, Vec2 at)
    {
        if (Finished || Money < Cost(build) || !CanPlace(build, at)) return false;
        Money -= Cost(build);
        Put(IdOf(build), 0, at);
        if (build != Build.Guard) Rebuild();
        return true;
    }

    public bool Repair()
    {
        if (Finished || Money < Rules.RepairCost || Core.Hp >= Core.Def.MaxHp) return false;
        Money -= Rules.RepairCost;
        Core.Hp = MathF.Min(Core.Def.MaxHp, Core.Hp + Rules.RepairAmount);
        return true;
    }

    // ---- O passo da partida ----

    protected override void BeginStep()
    {
        if (_grenadeWait > 0) _grenadeWait -= Dt;
        if (_stun > 0) _stun -= Dt;
        if (_wave < Rules.Waves.Length && (WaveIn -= Dt) <= 0) SendWave();
        else if (_wave < Rules.Waves.Length && WaveIn is > 30 - Dt and <= 30) Say("Onda em 30 segundos!");
        Heal();
        Carry();
        Recover();
        if (_channel > 0) Teleport();
        if (!HeroDown && ++_followAge >= 20 && Squad.Any(u => !_follow.Clear(u.Pos, Hero.Pos)))
        {
            _follow.Compute([Hero.Pos]);
            _followAge = 0;
        }
    }

    private void SendWave()
    {
        var wave = Rules.Waves[_wave++];
        var from = NextFrom is { Alive: true } ? NextFrom : Nests.FirstOrDefault(n => n.Alive) ?? Nests[0];
        Vec2 way = from.Pos - Core.Pos;
        way *= 1 / way.Length;
        Vec2 across = new(-way.Y, way.X), start = Core.Pos + way * Rules.WaveSpawnDistance;
        // Cada ninho destruído tira um quinto da força das ondas.
        float strength = 1 - 0.2f * Nests.Count(n => !n.Alive);
        int k = 0;
        foreach (var (id, count) in ((string, int)[])[("shield", wave.Shield), ("skitterling", wave.Skitterling), ("looter", wave.Looter), ("stingwing", wave.Stingwing)])
            for (int i = 0; i < (int)MathF.Ceiling(count * strength); i++, k++)
                _raiders.Add(Put(id, 1, start + across * ((k % 8 - 3.5f) * 2.2f) + way * (k / 8 * 2.2f)));
        _flee = Field();
        _flee.Compute([start]);
        var living = Nests.Where(n => n.Alive).ToArray();
        NextFrom = living.Length > 0 ? living[_rng.NextInt(living.Length)] : from;
        WaveIn = _wave < Rules.Waves.Length ? Rules.WaveInterval + Rules.WaveGrowth * _wave : 0;
        Say($"Onda {_wave} de {Rules.Waves.Length}, vinda de {NameOfNest(from)}!");
    }

    private void Heal()
    {
        float share = Core.Hp < Core.Def.MaxHp / 2 ? 0.5f : 1;
        foreach (var medic in _units)
        {
            if (!medic.Alive || medic.Def.Heal <= 0) continue;
            Unit? worst = null;
            foreach (var u in _units)
                if (u.Alive && u.Team == medic.Team && u != medic && u.Hp < u.Def.MaxHp && (u.Pos - medic.Pos).Length < 10 + u.Def.Radius
                    && (worst == null || u.Hp / u.Def.MaxHp < worst.Hp / worst.Def.MaxHp)) worst = u;
            if (worst != null) worst.Hp = MathF.Min(worst.Def.MaxHp, worst.Hp + medic.Def.Heal * share * Dt);
        }
        // Entre as ondas, a guarnição e o squad na base se recuperam sozinhos.
        if (WaveActive) return;
        foreach (var u in _units)
            if (u.Alive && u.Team == 0 && u != Core && !IsBuilding(u) && (u.Pos - Core.Pos).Length < Home + 10)
                u.Hp = MathF.Min(u.Def.MaxHp, u.Hp + u.Def.MaxHp * 0.05f * share * Dt);
    }

    private void Carry()
    {
        if (HeroDown) return;
        for (int i = _crates.Count - 1; i >= 0; i--)
        {
            if ((_crates[i].Pos - Hero.Pos).Length > 3) continue;
            Carried.Add(_crates[i].Value);
            _crates.RemoveAt(i);
            Say("Estoque recolhido. Leve até a base.");
        }
        if (Carried.Count == 0 || !AtBase) return;
        int total = Carried.Sum();
        Money += total;
        Carried.Clear();
        Say($"Carga entregue: +{total}");
    }

    private void Recover()
    {
        if (!HeroDown) return;
        var fallen = Hero.Pos;
        bool safe = !_units.Any(u => u.Alive && u.Team == 1 && (u.Pos - fallen).Length < 10);
        bool near = Squad.Any(u => (u.Pos - fallen).Length < 5);
        _reviving = safe && near ? _reviving + Dt : 0;
        if (_reviving >= 3) Rise(0.4f, 0, "O squad levantou o herói.");
        // Sem socorro, acorda no intervalo seguinte, atordoado.
        else if (_wave > 0 && !WaveActive && !near) Rise(0.25f, 3, "O herói acordou, fraco e atordoado.");
    }

    private void Rise(float health, float stun, string text)
    {
        var at = Hero.Pos;
        _post.Remove(Hero);
        Hero = Put("hero", 0, at);
        Hero.Hp = Hero.Def.MaxHp * health;
        (_stun, _reviving, _destination) = (stun, 0, null);
        Say(text);
    }

    private void Teleport()
    {
        if (HeroDown || Hero.Hp < _lastHeroHp)
        {
            _channel = 0;
            Say("Retorno interrompido!");
            return;
        }
        _lastHeroHp = Hero.Hp;
        if ((_channel -= Dt) > 0) return;
        _channel = 0;
        var from = Hero.Pos;
        // Só alguns estoques passam; o resto fica no lugar, esperando.
        while (Carried.Count > Rules.ChannelCrates)
        {
            _crates.Add(new Crate { Pos = from + new Vec2(_rng.Range(-2, 2), _rng.Range(-2, 2)), Value = Carried[^1] });
            Carried.RemoveAt(Carried.Count - 1);
        }
        int k = 0;
        foreach (var u in Squad.Where(u => (u.Pos - from).Length < Leash + 4).Append(Hero).ToArray())
        {
            u.Pos = u.PrevPos = Core.Pos + new Vec2((k % 4 - 1.5f) * 2, 9 + k / 4 * 2);
            u.Target = null;
            u.Waypoint = default;
            k++;
        }
        _destination = null;
        if (Holding) ToggleHold();
        Say("De volta à base.");
    }

    protected override bool Obey(Unit u)
    {
        if (u == Hero)
        {
            if (_stun > 0 || _channel > 0) return true;
            if (_destination is not { } goal) return false;
            if ((goal - u.Pos).Length < 1) { _destination = null; return false; }
            Walk(u, goal, _order);
            return true;
        }
        if (_loot.ContainsKey(u))
        {
            Walk(u, _post[u], _flee);
            return true;
        }
        // Quem ficou para trás corre até o herói antes de lutar.
        if (_squad.Contains(u) && !Holding && !HeroDown && (u.Pos - Hero.Pos).Length > Leash)
        {
            Walk(u, Hero.Pos, _follow);
            return true;
        }
        return false;
    }

    private void Walk(Unit u, Vec2 goal, FlowField field)
    {
        Vec2 way = goal - u.Pos;
        float length = way.Length;
        if (length < 0.05f) return;
        if (u.Def.Flying || field.Clear(u.Pos, goal))
        {
            Vec2 dir = way * (1 / length);
            Turn(u, dir);
            Stride(u, dir, length, length);
            return;
        }
        u.Target = null;
        Follow(u, field);
    }

    protected override Unit? ChooseTarget(Unit u)
    {
        if (u.Def.Damage <= 0) return null;
        float sight = u.Team == 1 ? EnemySight : IsBuilding(u) ? u.Def.Range + u.Def.Radius + 1 : u.Def.Range + Sight;
        Unit? best = null;
        float bestDist = sight * sight;
        foreach (var other in _units)
        {
            if (!other.Alive || other.Team == u.Team) continue;
            float d = (other.Pos - u.Pos).LengthSquared;
            if (other.Def.Id == "wall")
            {
                // Muralha só vira alvo de quem encosta nela.
                if (!u.Def.Flying && MathF.Sqrt(d) - other.Def.Radius - u.Def.Radius <= 1.5f) return other;
                continue;
            }
            // Quem está no chão não alcança quem voa de perto.
            if (u.Def.Melee && other.Def.Flying) continue;
            if (other.Def.Id == "nest") d += 80; // primeiro os guardas
            if (d < bestDist) { bestDist = d; best = other; }
        }
        // Saqueador só quer o estoque.
        return u.Def.Id == "looter" ? null : best;
    }

    /// <summary>Não salta por cima de muralha ou rocha: o caminho até a beirada do alvo tem de estar livre.</summary>
    protected override bool CanPounce(Unit u, Unit target) =>
        base.CanPounce(u, target) && (u.Team != 1
            || _home.Clear(u.Pos, u.Pos + Toward(u, target) * MathF.Max(0, (target.Pos - u.Pos).Length - target.Def.Radius - u.Def.Radius)));

    protected override void Approach(Unit u, Unit target, float distance)
    {
        if (IsBuilding(u)) return;
        if (_squad.Contains(u) && Holding) return;
        if (u.Def.Id == "guard" && (target.Pos - _post[u]).Length > u.Def.Range + GuardLeash) return;
        if (u.Team == 1 && !u.Def.Flying && target != Core && !_home.Clear(u.Pos, target.Pos)) return;
        if (u.Team == 1 && !u.Def.Flying && target == Core && !_home.Clear(u.Pos, u.Pos + Toward(u, target) * MathF.Min(distance, 8)))
            Follow(u, _home);
        else base.Approach(u, target, distance);
    }

    protected override void Advance(Unit u)
    {
        if (IsBuilding(u)) return;
        if (u == Hero) return;
        if (_squad.Contains(u))
        {
            if (Holding || HeroDown)
            {
                var spot = HeroDown && !Holding ? Hero.Pos : _post[u];
                if ((spot - u.Pos).Length > 2) Walk(u, spot, _follow);
                return;
            }
            // Cada um tem o seu lugar em volta do herói.
            float angle = u.Id * 2.4f;
            var slot = Hero.Pos + new Vec2(MathF.Cos(angle), MathF.Sin(angle)) * 3.2f;
            if ((slot - u.Pos).Length > 1.5f) Walk(u, slot, _follow);
            return;
        }
        if (_raiders.Contains(u))
        {
            if (u.Def.Id == "looter") { Loot(u); return; }
            if (u.Def.Flying) Walk(u, Core.Pos, _home);
            else Follow(u, _home);
            return;
        }
        if ((_post[u] - u.Pos).Length > 1.5f) Walk(u, _post[u], _follow);
    }

    private void Loot(Unit u)
    {
        if ((Core.Pos - u.Pos).Length - Core.Def.Radius - u.Def.Radius > 1.5f)
        {
            Follow(u, _home);
            return;
        }
        int taken = Math.Min(Money, 40);
        Money -= taken;
        _loot[u] = taken;
        if (taken > 0) Say($"Saqueador levou {taken}! Mate antes que fuja.");
    }

    /// <summary>Ninguém atravessa rocha, construção nem a borda do vale.</summary>
    protected override void Constrain()
    {
        var buildings = _units.Where(u => u.Alive && IsBuilding(u)).ToArray();
        foreach (var u in _units)
        {
            if (!u.Alive || IsBuilding(u)) continue;
            float r = u.Def.Radius;
            if (!u.Def.Flying)
            {
                foreach (var o in _ground.Obstacles) Push(u, o.Pos, o.Radius + r);
                foreach (var b in buildings) Push(u, b.Pos, b.Def.Radius + r);
            }
            float fromCenter = u.Pos.Length;
            if (fromCenter > _ground.Radius - r) u.Pos *= (_ground.Radius - r) / fromCenter;
        }

        static void Push(Unit u, Vec2 from, float min)
        {
            Vec2 d = u.Pos - from;
            float distSq = d.LengthSquared;
            if (distSq >= min * min) return;
            float dist = MathF.Sqrt(distSq);
            u.Pos = from + (dist > 0.001f ? d * (min / dist) : new Vec2(0, min));
        }
    }

    protected override void CheckEnd()
    {
        bool rebuild = false;
        foreach (var e in Events)
        {
            if (e.Kind != BattleEventKind.Died) continue;
            if (IsBuilding(e.Unit)) rebuild = true;
            if (e.Unit == Hero) { _destination = null; _channel = 0; Say("O herói caiu! O squad pode levantá-lo."); }
            if (_squad.Contains(e.Unit)) Say($"{e.Unit.Def.Name} morreu.");
        }
        // Recompensas, inclusive de quem morreu pela granada.
        foreach (var u in _units)
        {
            if (u.Alive || u.Team != 1 || !_paid.Add(u)) continue;
            Money += Rules.Bounty.GetValueOrDefault(u.Def.Id);
            if (_loot.Remove(u, out int stolen) && stolen > 0) { Money += stolen; Say($"Recurso recuperado: +{stolen}"); }
            if (u.Def.Id == "nest") Say($"Ninho de {NameOfNest(u)} destruído! +1 vaga no squad.");
        }
        foreach (var (looter, _) in _loot.ToArray())
            if ((looter.Pos - _post[looter]).Length < 4)
            {
                looter.Alive = false;
                _paid.Add(looter);
                _loot.Remove(looter);
                Say("Um saqueador escapou.");
            }
        if (rebuild) Rebuild();
        if (!Core.Alive) End(1);
        else if (Nests.All(n => !n.Alive) || (_wave == Rules.Waves.Length && !WaveActive)) End(0);
    }

    private void End(int winner) => (Finished, Winner) = (true, winner);
}
