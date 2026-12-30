using IronGambit.Sim;
using Xunit;
using Xunit.Abstractions;

namespace IronGambit.Tests;

public class SurvivalTests(ITestOutputHelper output)
{
    private static string Data(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, file));
    private static readonly Dictionary<string, UnitDef> Troops = UnitDef.ParseAll(Data("units.json"), Data("civ_units.json"));
    private static readonly StructureDef[] Structures = StructureDef.ParseAll(Data("survival.json"));
    private static readonly SurvivalMap Ground = SurvivalMap.Parse(Data("deserto.json"));

    private static Survival Create(bool free = false) =>
        new(Troops, free ? Structures.Select(s => s with { Cost = 0, BuildSeconds = 0, UnitCost = 0 }) : Structures, Ground, 1);

    private static void Step(Survival s, float seconds)
    {
        for (int i = 0; i < seconds * Battle.TicksPerSecond && !s.Finished; i++) s.Step();
    }

    /// <summary>Constrói no primeiro lugar livre perto do ponto pedido.</summary>
    private static Unit Build(Survival s, string id, float x, float y)
    {
        var def = s.Structure(id);
        for (float r = 0; r < 20; r += 2)
            for (int a = 0; a < 16; a++)
            {
                Vec2 pos = Building.Snap(def, new Vec2(x + r * MathF.Cos(a), y + r * MathF.Sin(a)));
                if (s.CanBuild(0, def, pos) != BuildCheck.Ok) continue;
                s.Issue(new Order(0, OrderKind.Build, id, pos));
                s.Step();
                return s.StructureAt(pos)!;
            }
        throw new InvalidOperationException($"Sem lugar para {id}");
    }

    [Fact]
    public void CollectorsBringMetalFromTheNearestDeposit()
    {
        var s = Create();
        int left = s.Deposits.Sum(d => d.Left);
        Step(s, 60);
        Assert.True(s.Metal > Survival.StartMetal + 50, $"metal {s.Metal}");
        Assert.True(s.Deposits.Sum(d => d.Left) < left);
        output.WriteLine($"metal em 60s: {s.Metal - Survival.StartMetal}");
    }

    [Fact]
    public void EveryDepositAndEntryReachesTheBase()
    {
        // Um robô grande sai de cada entrada e um coletor de cada jazida; as pedras não podem fechar nenhum caminho.
        for (ulong seed = 1; seed <= 40; seed++)
        {
            var (map, deposits) = Ground.Create(seed);
            Assert.Equal(26, deposits.Count);
            Assert.All(deposits, d => Assert.True(d.Pos.Length < map.Radius && map.Obstacles.All(o => (o.Pos - d.Pos).Length > o.Radius + 4)));
            Arrives(map, 0.5f, deposits.Select(d => d.Pos));
            if (seed == 1) Arrives(map, 1.65f, Ground.Entries);
        }

        static void Arrives(MapDef map, float radius, IEnumerable<Vec2> starts)
        {
            var field = new FlowField(map, radius);
            field.Compute([default], 0, []);
            foreach (var start in starts)
            {
                Vec2 at = start;
                for (int i = 0; i < 400 && at.Length > 4; i++)
                {
                    at = field.Next(at, out _);
                    Assert.All(map.Obstacles, o => Assert.True((o.Pos - at).Length > o.Radius));
                }
                Assert.True(at.Length <= 4, $"preso em {at}, saindo de {start}");
            }
        }
    }

    [Fact]
    public void EnergyOnlyReachesWhatIsConnected()
    {
        var s = Create(free: true);
        var near = Build(s, "hive", 16, 0);
        var far = Build(s, "tower", -40, 0);
        Step(s, 1);
        Assert.True(s.Powered(near));
        Assert.Equal(20, s.EnergySupply);
        var lonely = Build(s, "tower", far.Pos.X - 30, far.Pos.Y);
        Step(s, 1);
        Assert.False(s.Powered(lonely));
        Assert.Equal(0, lonely.Def.Damage);
    }

    [Fact]
    public void BunkerAbsorbsTroopsAndAddsTheirDamage()
    {
        var s = Create(free: true);
        var bunker = Build(s, "bunker", 22, -12);
        Build(s, "hive", 22, 12);
        Step(s, 45);
        Assert.Equal(bunker.Structure!.Slots, s.SlotsUsed(bunker));
        var drone = Troops["swarm"];
        float each = drone.Damage * bunker.Structure.CooldownTicks / drone.CooldownTicks;
        Assert.Equal(bunker.Structure.Damage + 8 * each, bunker.Def.Damage, 0.01f);

        s.Issue(new Order(0, OrderKind.Toggle, "", bunker.Pos));
        s.Step();
        Assert.Equal(0, s.SlotsUsed(bunker));
        Assert.Equal(bunker.Structure.Damage, bunker.Def.Damage);
    }

    [Fact]
    public void ArmorReducesEachHitButNeverBlocksIt()
    {
        UnitDef rifleman = Troops["rifleman"], bug = Troops["skitterling"];
        Assert.Equal(5, bug.DamageTo(rifleman));
        Assert.Equal(1, (bug with { Damage = 2 }).DamageTo(rifleman));
        Assert.Equal(0, bug.DamageTo(rifleman, 0));
    }

    [Fact]
    public void RiflemanKneelsReachesFartherAndReloads()
    {
        var b = new Battle(1);
        var rifleman = b.AddUnit(Troops["rifleman"], 0, default);
        var target = b.AddUnit(Troops["skitterling"] with { Speed = 0, Damage = 0, MaxHp = 100000 }, 1, new Vec2(13.5f, 0));
        for (int i = 0; i < 90; i++) b.Step(); // ajoelha e dá alguns tiros
        Assert.True(rifleman.Anchored);
        Assert.Equal(default, rifleman.Pos);
        Assert.True(target.Hp < target.Def.MaxHp);

        int reloads = 0;
        for (int i = 0; i < 30 * 40; i++)
        {
            b.Step();
            if (rifleman.Reloading == rifleman.Def.ReloadTicks) reloads++;
        }
        Assert.InRange(reloads, 1, 2);
    }

    [Fact]
    public void FlyersCrossWallsAndCanBeShotDown()
    {
        var s = Create(free: true);
        // Uma linha de muralha entre o Rifleman e a voadora: não segura quem voa.
        var walls = Enumerable.Range(-6, 13).Select(i => Build(s, "wall", 30, i * 2)).ToArray();
        Step(s, 3);
        var flyer = s.AddEnemy("stingwing", new Vec2(36, 0));
        float start = flyer.Pos.X;
        Step(s, 8);
        Assert.True(flyer.Pos.X < 29 && flyer.Pos.X < start, $"parou em {flyer.Pos}");
        Assert.All(walls, w => Assert.Equal(w.Def.MaxHp, w.Hp));
        Assert.True(flyer.Hp < flyer.Def.MaxHp, "ninguém atirou nela");
    }

    [Fact]
    public void StingwingChargesBeforeEveryShot()
    {
        var b = new Battle(1);
        var def = Troops["stingwing"];
        var flyer = b.AddUnit(def, 0, default);
        b.AddUnit(Troops["rifleman"] with { Speed = 0, Damage = 0, MaxHp = 100000 }, 1, new Vec2(6, 0));
        var shots = new List<int>();
        for (int i = 0; i < 400; i++)
        {
            int charge = flyer.Windup;
            b.Step();
            if (!b.Events.Any(e => e.Kind == BattleEventKind.Fired && e.Unit == flyer)) continue;
            Assert.Equal(def.WindupTicks, charge);
            shots.Add(b.Tick);
        }
        Assert.True(shots.Count >= 4);
        Assert.All(shots.Zip(shots.Skip(1)), p => Assert.Equal(def.ShotTicks, p.Second - p.First));
    }

    [Fact]
    public void StingwingsShootOnTheMoveAndSpreadOut()
    {
        var b = new Battle(1);
        var def = Troops["stingwing"];
        for (int i = 0; i < 6; i++) b.AddUnit(def, 0, new Vec2(-20, i * 1.5f));
        b.AddUnit(Troops["rifleman"] with { Speed = 0, Damage = 0, MaxHp = 100000 }, 1, default);
        var flyers = b.Units.Where(u => u.Def == def).ToArray();
        int shots = 0, moving = 0;
        float closest = float.MaxValue;
        var speeds = new List<float>();
        int samples = 0, fast = 0, floating = 0;
        for (int i = 0; i < 1500; i++)
        {
            b.Step();
            foreach (var e in b.Events.Where(e => e.Kind == BattleEventKind.Fired && e.Unit.Def == def))
            {
                shots++;
                if ((e.Unit.Pos - e.Unit.PrevPos).Length > 0.01f) moving++;
            }
            if (i < 600) continue;
            Assert.All(flyers, u => Assert.True(u.Pos.Length < def.Range + 2));
            samples += flyers.Length;
            fast += flyers.Count(u => (u.Pos - u.PrevPos).Length / Battle.Dt > def.Speed * 0.6f);
            floating += flyers.Count(u => (u.Pos - u.PrevPos).Length / Battle.Dt < def.Speed * 0.4f);
            speeds.Add(flyers.Average(u => (u.Pos - u.PrevPos).Length) / Battle.Dt);
            closest = MathF.Min(closest, flyers.SelectMany(u => flyers.Where(o => o.Id > u.Id).Select(o => (o.Pos - u.Pos).Length)).Min());
        }
        output.WriteLine($"{moving} de {shots} tiros em movimento, {speeds.Average():F1} m/s em combate, distância mínima {closest:F1}, {100 * fast / samples}% em arrancada, {100 * floating / samples}% pairando");
        Assert.True(shots > 80 && moving >= shots * 0.95f);
        Assert.True(speeds.Average() > 0.9f);
        Assert.True(fast > samples / 5 && floating > samples / 5, "deve alternar arrancadas e pausas");
        Assert.True(closest > 1);
    }

    [Fact]
    public void BoomstriderBracesThenTramplesEveryoneInLine()
    {
        var b = new Battle(1);
        var def = Troops["boomstrider"];
        var runner = b.AddUnit(def, 0, default);
        var still = Troops["rifleman"] with { Speed = 0, Damage = 0, MaxHp = 1000 };
        Unit near = b.AddUnit(still, 1, new Vec2(14, 0)), behind = b.AddUnit(still, 1, new Vec2(16, 0.4f)), aside = b.AddUnit(still, 1, new Vec2(14, 9));
        for (int i = 0; i < def.ChargeWindupTicks; i++) b.Step();
        Assert.Equal(default, runner.Pos);
        b.Step();
        Assert.True(runner.Charging > 0);
        float fastest = 0;
        while (runner.Charging > 0)
        {
            b.Step();
            fastest = MathF.Max(fastest, (runner.Pos - runner.PrevPos).Length / Battle.Dt);
        }
        Assert.InRange(fastest, def.ChargeSpeed * 0.9f, def.ChargeSpeed * 1.5f);
        Assert.Equal(1000 - (def.ChargeDamage - still.Armor), near.Hp);
        Assert.Equal(near.Hp, behind.Hp);
        Assert.Equal(1000, aside.Hp);
        // Descansa antes de investir de novo.
        for (int i = 0; i < 100; i++)
        {
            b.Step();
            Assert.Equal(0, runner.Bracing + runner.Charging);
        }
    }

    [Fact]
    public void BoomstriderStopsAtBuildings()
    {
        var s = Create(free: true);
        var tower = Build(s, "tower", 30, 0);
        var runner = s.AddEnemy("boomstrider", tower.Pos + new Vec2(15, 0));
        float full = tower.Hp;
        bool charged = false;
        for (int i = 0; i < 120 && tower.Hp == full; i++)
        {
            s.Step();
            charged |= runner.Charging > 0;
        }
        Assert.True(charged, "não investiu");
        Assert.Equal(full - runner.Def.ChargeDamage + tower.Def.Armor, tower.Hp);
        Step(s, 0.2f);
        Assert.Equal(0, runner.Charging);
        Assert.True(runner.Pos.X > tower.Pos.X, "atravessou a torre");
    }

    [Fact]
    public void BarracksProducesRiflemen()
    {
        var s = Create(free: true);
        Build(s, "barracks", 16, 0);
        Step(s, 20);
        Assert.Equal(2, s.Units.Count(u => u.Def.Id == "rifleman"));
    }

    [Fact]
    public void RiflemenWalkIntoBunkers()
    {
        var s = Create(free: true);
        var bunker = Build(s, "bunker", 22, -12);
        Build(s, "barracks", 22, 12);
        Step(s, 40);
        Assert.True(s.SlotsUsed(bunker) > 0);
    }

    [Fact]
    public void AnUndefendedBaseFallsAndTheSameSeedRepeats()
    {
        Survival a = Create(), b = Create();
        Step(a, 1000);
        Step(b, 1000);
        Assert.True(a.Finished);
        Assert.Equal(Survival.Enemy, a.Winner);
        Assert.Equal(a.StateHash(), b.StateHash());
        output.WriteLine($"base caiu em {a.Tick / 30}s, onda {a.Wave}");
    }

    [Fact]
    public void ADefendedBaseHoldsTheFirstWaves()
    {
        var s = Create();
        Build(s, "generator", -22, 0);
        Build(s, "tower", 22, 14);
        Build(s, "tower", -18, 22);
        Build(s, "tower", 0, -26);
        Step(s, 250);
        Assert.False(s.Finished);
        Assert.True(s.Wave >= 3);
        output.WriteLine($"onda {s.Wave}, núcleo {s.Core.Hp:F0}, metal {s.Metal}, inimigos {s.EnemiesLeft}");
    }
}
