using IronGambit.Sim;
using Xunit;
using Xunit.Abstractions;

namespace IronGambit.Tests;

public abstract class SiegeTestBase(ITestOutputHelper output)
{
    protected readonly ITestOutputHelper output = output;

    protected static string Data(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, file));

    protected static readonly Dictionary<string, UnitDef> Troops = UnitDef.ParseAll(Data("units.json"));
    protected static readonly StructureDef[] Structures = StructureDef.ParseAll(Data("structures.json"));
    protected static readonly MapDef Village = MapDef.Parse(Data("village.json"));

    protected static Siege Create(ulong seed = 1, IEnumerable<StructureDef>? structures = null) =>
        new(Village, Troops, structures ?? Structures, seed);

    protected static void Step(Siege s, float seconds)
    {
        for (int i = 0; i < seconds * Battle.TicksPerSecond && !s.Finished; i++) s.Step();
    }

    protected static Siege BotMatch(ulong seed, int maxTicks = int.MaxValue)
    {
        var s = Create(seed);
        Commander[] bots = [new(0, seed * 2), new(1, seed * 2 + 1)];
        while (!s.Finished && s.Tick < maxTicks)
        {
            foreach (var bot in bots) bot.Think(s);
            s.Step();
        }
        return s;
    }

    /// <summary>Construções de graça, para montar situações sem depender da economia.</summary>
    protected static IEnumerable<StructureDef> Free => Structures.Select(s => s with { Cost = 0, BuildSeconds = 0 });

    protected static void Build(Siege s, int team, string id, float x, float y)
    {
        var def = s.Structure(id);
        Vec2 pos = Siege.Snap(def, new Vec2(x, y));
        Assert.Equal(BuildCheck.Ok, s.CanBuild(team, def, pos));
        s.Issue(new Order(team, OrderKind.Build, id, pos));
        s.Step();
        Assert.Equal(id, s.StructureAt(pos)?.Structure?.Id);
    }
}

// Uma classe por assunto: o xUnit roda classes diferentes ao mesmo tempo.
public class SiegeRuleTests(ITestOutputHelper output) : SiegeTestBase(output)
{
    [Fact]
    public void BuildingCostsMoneyAndRespectsTheRules()
    {
        var s = Create();
        var hive = s.Structure("hive");
        Vec2 pos = Siege.Snap(hive, new Vec2(-54, 18));
        Assert.Equal(BuildCheck.Ok, s.CanBuild(0, hive, pos));
        Assert.Equal(BuildCheck.OutOfZone, s.CanBuild(1, hive, pos));
        Assert.Equal(BuildCheck.OutOfZone, s.CanBuild(0, hive, new Vec2(-10, 0)));
        Assert.Equal(BuildCheck.Occupied, s.CanBuild(0, hive, new Vec2(-70, 0)));
        Assert.Equal(BuildCheck.Occupied, s.CanBuild(0, hive, new Vec2(-36, 27)));
        s.Issue(new Order(0, OrderKind.Build, "hive", pos));
        s.Step();
        Assert.Equal(Siege.StartMoney - hive.Cost, s.Money(0));
        Assert.Equal(BuildCheck.Occupied, s.CanBuild(0, hive, pos));

        s.Issue(new Order(1, OrderKind.Sell, "", pos)); // não é dele
        s.Step();
        Assert.NotNull(s.StructureAt(pos));
        s.Issue(new Order(0, OrderKind.Sell, "", pos));
        s.Step();
        Assert.Null(s.StructureAt(pos));
        Assert.Equal(Siege.StartMoney - hive.Cost + (int)(hive.Cost * Siege.SellRefund), s.Money(0));
    }

    [Fact]
    public void WallsCannotCloseTheWayOut()
    {
        var s = Create(1, Free);
        var wall = s.Structure("wall");
        int refused = 0;
        for (float y = -Village.HalfY + 1; y < Village.HalfY; y += 2)
        {
            Vec2 pos = Siege.Snap(wall, new Vec2(-31, y));
            var check = s.CanBuild(0, wall, pos);
            if (check == BuildCheck.BlocksPath) refused++;
            if (check != BuildCheck.Ok) continue;
            s.Issue(new Order(0, OrderKind.Build, "wall", pos));
            s.Step();
        }
        Assert.True(refused > 0);
    }

    [Fact]
    public void SameSeedAndOrdersGiveTheSameMatch() =>
        Assert.Equal(BotMatch(5, 6000).StateHash(), BotMatch(5, 6000).StateHash());
}

public class SiegeMarchTests(ITestOutputHelper output) : SiegeTestBase(output)
{
    [Theory]
    [InlineData("hive")]
    [InlineData("nest")]
    [InlineData("forge")]
    public void TroopsCrossTheMapAndDestroyAnUndefendedCore(string factory)
    {
        foreach (int team in (int[])[0, 1])
        {
            var s = Create(1, Free);
            float side = team == 0 ? -1 : 1;
            foreach (float y in (float[])[-14, -8, 12]) Build(s, team, factory, side * 54, y);
            Step(s, 600);
            output.WriteLine($"{factory} time {team}: {s.Tick * Battle.Dt:F0}s, vencedor {s.Winner}, tropas {s.TroopCount(team)}");
            Assert.True(s.Finished);
            Assert.Equal(team, s.Winner);
        }
    }

    [Fact]
    public void TroopsBreakThroughWallsInTheWay()
    {
        var s = Create(1, Free);
        for (float y = -Village.HalfY + 1; y < Village.HalfY; y += 2)
        {
            Vec2 pos = Siege.Snap(s.Structure("wall"), new Vec2(31, y));
            if (s.CanBuild(1, s.Structure("wall"), pos) != BuildCheck.Ok) continue;
            s.Issue(new Order(1, OrderKind.Build, "wall", pos));
            s.Step();
        }
        Build(s, 0, "forge", -54, -14);
        Build(s, 0, "hive", -54, 12);
        Step(s, 600);
        Assert.Equal(0, s.Winner);
    }
}

public class SiegeCounterTests(ITestOutputHelper output) : SiegeTestBase(output)
{
    /// <summary>Mesmo valor em fábricas dos dois lados, sem defesas.</summary>
    [Theory]
    [InlineData("hive", "nest")]
    [InlineData("nest", "forge")]
    [InlineData("forge", "hive")]
    public void EachTroopBeatsTheOneItCounters(string winner, string loser)
    {
        int wins = 0;
        for (ulong seed = 1; seed <= 6; seed++)
        {
            int team = (int)(seed % 2);
            // Quantidade proporcional ao custo: 720 de cada lado por onda.
            var defs = Structures.Select(d => d.Kind == StructureKind.Factory
                ? d with { Cost = 0, BuildSeconds = 0, Count = (int)MathF.Round(d.Count * 720f / d.Cost) } : d);
            var s = Create(seed, defs);
            Build(s, team, winner, team == 0 ? -54 : 54, 12);
            Build(s, 1 - team, loser, team == 0 ? 54 : -54, 12);
            Step(s, 1200);
            if (s.Winner == team) wins++;
            output.WriteLine($"{winner} x {loser}: {(s.Winner == team ? "ok" : "PERDEU")} {s.Tick * Battle.Dt:F0}s, núcleo {s.Core(team).Hp:F0} x {s.Core(1 - team).Hp:F0}");
        }
        Assert.True(wins >= 5, $"{wins} de 6");
    }
}

public class SiegeBotTests(ITestOutputHelper output) : SiegeTestBase(output)
{
    [Fact]
    public void BotMatchesEndAndBothSidesCanWin()
    {
        var results = Enumerable.Range(1, 16).AsParallel().AsOrdered().Select(i => BotMatch((ulong)i)).ToArray();
        foreach (var s in results)
            output.WriteLine($"{s.Tick * Battle.Dt / 60:F1} min, vencedor {s.Winner}, onda {s.Wave}, tropas {s.TroopCount(0)} x {s.TroopCount(1)}, "
                + $"metal {s.Money(0)} x {s.Money(1)}, núcleo {s.Core(0).Hp:F0} x {s.Core(1).Hp:F0}, "
                + string.Join(" | ", Enumerable.Range(0, 2).Select(t => string.Join(" ", s.Structures.Select(d => $"{d.Id}{s.CountOf(t, d)}")))));
        Assert.All(results, s => Assert.True(s.Tick < Siege.TimeLimit));
        Assert.InRange(results.Count(s => s.Winner == 0), 4, 12);
    }
}

public class SiegeMovementTests(ITestOutputHelper output) : SiegeTestBase(output)
{
    /// <summary>Tropa andando não pode ficar indo e voltando, o que na tela parece tremor.</summary>
    [Fact]
    public void TroopsDoNotJitter()
    {
        var s = Create(3);
        Commander[] bots = [new(0, 6), new(1, 7)];
        var last = new Dictionary<int, Vec2>();
        int moves = 0, reversals = 0;
        while (!s.Finished && s.Tick < 7000)
        {
            foreach (var bot in bots) bot.Think(s);
            s.Step();
            foreach (var u in s.Units)
            {
                if (!u.Alive || u.Structure != null) continue;
                Vec2 d = u.Pos - u.PrevPos;
                if (d.Length < 0.02f) continue;
                if (last.TryGetValue(u.Id, out var before))
                {
                    moves++;
                    if (d.X * before.X + d.Y * before.Y < 0) reversals++;
                }
                last[u.Id] = d;
            }
        }
        output.WriteLine($"TREMOR {reversals} de {moves} ({100.0 * reversals / moves:F2}%)");
        Assert.True(reversals < moves * 0.02, $"{reversals} de {moves}");
    }
}
