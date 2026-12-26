using IronGambit.Sim;
using Xunit;
using Xunit.Abstractions;

namespace IronGambit.Tests;

public class SurvivalTests(ITestOutputHelper output)
{
    private static string Data(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, file));
    private static readonly Dictionary<string, UnitDef> Troops = UnitDef.ParseAll(Data("units.json"));
    private static readonly StructureDef[] Structures = StructureDef.ParseAll(Data("survival.json"));

    private static Survival Create(bool free = false) =>
        new(Troops, free ? Structures.Select(s => s with { Cost = 0, BuildSeconds = 0, UnitCost = 0 }) : Structures, 1);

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
                Vec2 pos = Siege.Snap(def, new Vec2(x + r * MathF.Cos(a), y + r * MathF.Sin(a)));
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
    public void EnergyOnlyReachesWhatIsConnected()
    {
        var s = Create(free: true);
        var near = Build(s, "hive", 16, 0);
        var far = Build(s, "tower", -52 + 16, 0);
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
        var bunker = Build(s, "bunker", 14, -10);
        Build(s, "hive", 14, 8);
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
        Build(s, "generator", -12, 0);
        Build(s, "tower", 12, 10);
        Build(s, "tower", -12, 12);
        Build(s, "tower", 0, -14);
        Step(s, 250);
        Assert.False(s.Finished);
        Assert.True(s.Wave >= 3);
        output.WriteLine($"onda {s.Wave}, núcleo {s.Core.Hp:F0}, metal {s.Metal}, inimigos {s.EnemiesLeft}");
    }
}
