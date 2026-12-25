using IronGambit.Sim;
using Xunit;
using Xunit.Abstractions;

namespace IronGambit.Tests;

public class BattleTests(ITestOutputHelper output)
{
    private static readonly Dictionary<string, UnitDef> Defs = UnitDef.ParseAll(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "units.json")));

    private static Battle Run(Battle b)
    {
        while (!b.Finished) b.Step();
        return b;
    }

    [Fact]
    public void SameSeedGivesIdenticalStateEveryTick()
    {
        var a = Scenarios.SwarmVsGiants(Defs, 7);
        var b = Scenarios.SwarmVsGiants(Defs, 7);
        while (!a.Finished)
        {
            a.Step();
            b.Step();
            Assert.Equal(a.StateHash(), b.StateHash());
        }
        Assert.True(b.Finished);
        Assert.Equal(a.Winner, b.Winner);
    }

    [Fact]
    public void LargeBattleIsDeterministicAndFinishesBeforeTheTimeLimit()
    {
        var a = Scenarios.LargeBattle(Defs, 3);
        Assert.True(a.Units.Count > 200);
        Run(a);
        output.WriteLine($"{a.Tick * Battle.Dt:F1}s, vencedor {a.Winner}, vivos {a.AliveCount(0)} x {a.AliveCount(1)}");
        Assert.True(a.Tick < Battle.MaxTicks);
        Assert.Equal(a.StateHash(), Run(Scenarios.LargeBattle(Defs, 3)).StateHash());
    }

    [Fact]
    public void DifferentSeedsDiverge() =>
        Assert.NotEqual(Run(Scenarios.SwarmVsGiants(Defs, 1)).StateHash(),
                        Run(Scenarios.SwarmVsGiants(Defs, 2)).StateHash());

    public static TheoryData<string, float> Contested => new() { { "SwarmVsGiants", 35 }, { "SpidersVsMixed", 45 } };

    [Theory]
    [MemberData(nameof(Contested))]
    public void ScenarioEndsWithAWinnerInReasonableTime(string scenario, float maxSeconds)
    {
        var wins = new int[2];
        for (ulong seed = 1; seed <= 20; seed++)
        {
            var b = Run(scenario == "SwarmVsGiants" ? Scenarios.SwarmVsGiants(Defs, seed) : Scenarios.SpidersVsMixed(Defs, seed));
            float seconds = b.Tick * Battle.Dt;
            output.WriteLine($"seed {seed}: time {b.Winner}, {seconds:F1}s, vivos {b.AliveCount(0)} x {b.AliveCount(1)}");
            Assert.NotEqual(Battle.Draw, b.Winner);
            Assert.InRange(seconds, 12, maxSeconds);
            wins[b.Winner]++;
        }
        // A cena deve ser disputada: os dois lados precisam poder vencer.
        Assert.All(wins, w => Assert.InRange(w, 3, 17));
    }

    [Fact]
    public void UnitWalksIntoRangeBeforeFiring()
    {
        var b = new Battle(1);
        var u = b.AddUnit(Defs["swarm"], 0, new Vec2(-10, 0));
        var enemy = b.AddUnit(Defs["giant"] with { Speed = 0, Damage = 0 }, 1, new Vec2(10, 0));
        while (!b.Events.Any(e => e.Kind == BattleEventKind.Fired && e.Unit == u))
        {
            b.Step();
            Assert.False(b.Finished);
        }
        float gap = (enemy.Pos - u.Pos).Length - u.Def.Radius - enemy.Def.Radius;
        Assert.InRange(gap, u.Def.Range - 0.5f, u.Def.Range);
        // Para com folga: no limite exato, um empurrão bastaria para impedir o tiro.
        for (int i = 0; i < 30; i++) b.Step();
        gap = (enemy.Pos - u.Pos).Length - u.Def.Radius - enemy.Def.Radius;
        Assert.True(gap < u.Def.Range - 0.1f, $"folga insuficiente: {gap}");
    }

    [Fact]
    public void SplashHitsNeighboursButNotAlliesOrDistantUnits()
    {
        var still = Defs["swarm"] with { Speed = 0, Damage = 0 };
        var b = new Battle(1);
        b.AddUnit(Defs["giant"] with { Speed = 0 }, 0, new Vec2(0, 0));
        var ally = b.AddUnit(still, 0, new Vec2(9, 1));
        var target = b.AddUnit(still, 1, new Vec2(9, 0));
        var near = b.AddUnit(still, 1, new Vec2(10, 0));
        var far = b.AddUnit(still, 1, new Vec2(20, 0));
        while (!b.Events.Any(e => e.Kind == BattleEventKind.Impact && e.Unit.Id == 0)) b.Step();
        Assert.True(target.Hp < still.MaxHp);
        Assert.True(near.Hp < still.MaxHp);
        Assert.Equal(still.MaxHp, far.Hp);
        Assert.Equal(still.MaxHp, ally.Hp);
    }

    [Fact]
    public void HarmlessArmiesEndInDrawAtTimeLimit()
    {
        var harmless = Defs["swarm"] with { Damage = 0 };
        var b = new Battle(1);
        b.AddUnit(harmless, 0, new Vec2(-3, 0));
        b.AddUnit(harmless, 1, new Vec2(3, 0));
        Run(b);
        Assert.Equal(Battle.MaxTicks, b.Tick);
        Assert.Equal(Battle.Draw, b.Winner);
    }
}
