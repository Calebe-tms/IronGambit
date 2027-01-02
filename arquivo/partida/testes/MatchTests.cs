using IronGambit.Sim;
using Xunit;
using Xunit.Abstractions;

namespace IronGambit.Tests;

public class MatchTests(ITestOutputHelper output)
{
    private static string Data(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, file));
    private static readonly MatchRules Rules = MatchRules.Parse(Data("partida.json"));
    private static readonly MapDef Ground = DesertLayout.Parse(Data("vale.json")).Field();

    private static Match Create(MatchRules? rules = null, ulong seed = 1) => new(rules ?? Rules, Ground, seed);

    private static void Run(Match m, float seconds, Action<Match>? each = null)
    {
        for (int i = 0; i < seconds * Battle.TicksPerSecond && !m.Finished; i++)
        {
            each?.Invoke(m);
            m.Step();
        }
    }

    private string Report(Match m) =>
        $"t={m.Tick * Battle.Dt:F0}s onda={m.WavesSent} núcleo={m.Core.Hp:F0} dinheiro={m.Money} squad={m.SlotsUsed} herói={(m.HeroDown ? "caído" : m.Hero.Hp.ToString("F0"))} ninhos={m.Nests.Count(n => n.Alive)} fim={m.Finished}/{m.Winner}";

    [Fact]
    public void NothingStartsInsideRock()
    {
        var m = Create();
        foreach (var u in m.Units.Where(u => !u.Def.Flying))
            Assert.All(Ground.Obstacles, o => Assert.True((o.Pos - u.Pos).Length > o.Radius, $"{u.Def.Id} em rocha em {u.Pos}"));
        Assert.All(m.Crates, c => Assert.All(Ground.Obstacles, o => Assert.True((o.Pos - c.Pos).Length > o.Radius, $"estoque em rocha em {c.Pos}")));
    }

    [Fact]
    public void DoingNothingLosesTheCore()
    {
        var m = Create();
        Run(m, 900);
        output.WriteLine(Report(m));
        Assert.True(m.Finished);
        Assert.Equal(1, m.Winner);
    }

    [Fact]
    public void TheHeroWalksToEveryNest()
    {
        foreach (int n in (int[])[0, 1, 2])
        {
            var m = Create(Rules with { Units = [.. Rules.Units.Select(u => u.Id == "hero" ? u with { MaxHp = 100000 } : u)] });
            var goal = m.Nests[n].Pos;
            m.MoveTo(goal);
            Run(m, 120);
            output.WriteLine($"ninho {n}: parou a {(m.Hero.Pos - goal).Length:F0} m, {Report(m)}");
            Assert.True((m.Hero.Pos - goal).Length < 20);
        }
    }

    [Fact]
    public void BuildingSpendsAndRespectsTheGround()
    {
        var m = Create();
        var rock = Ground.Obstacles[0].Pos;
        Assert.False(m.Place(Build.Tower, rock));
        Assert.True(m.Place(Build.Tower, new Vec2(30, 30)));
        Assert.Equal(Rules.StartMoney - Rules.TowerCost, m.Money);
        Assert.False(m.Place(Build.Tower, new Vec2(30, 30)));
        Assert.False(m.Recruit("rifleman")); // sem vaga
    }

    [Fact]
    public void ReturningTakesTimeAndBringsTheSquad()
    {
        var m = Create();
        m.MoveTo(new Vec2(0, 60));
        Run(m, 15);
        Assert.False(m.AtBase);
        m.Return();
        Run(m, Rules.ChannelSeconds + 1);
        Assert.True(m.AtBase);
        Assert.All(m.Squad, u => Assert.True((u.Pos - m.Core.Pos).Length < 24));
    }

    /// <summary>Um jogador simples: volta para cada onda e, no intervalo, vai limpar o ninho mais próximo.</summary>
    [Fact]
    public void APlayerWhoDefendsAndExploresCanWin()
    {
        int wins = 0;
        for (ulong seed = 1; seed <= 3; seed++)
        {
            var m = Create(seed: seed);
            int waves = 0;
            Run(m, 1200, g =>
            {
                if (g.WavesSent != waves)
                {
                    waves = g.WavesSent;
                    output.WriteLine(Report(g));
                }
                if (g.Tick % 30 != 0 || g.HeroDown) return;
                if (g.AtBase)
                {
                    if (g.Core.Hp < 1800) g.Repair();
                    if (g.SlotsUsed < g.Slots) g.Recruit(g.Squad.Any(u => u.Def.Id == "medic") ? "rifleman" : "medic");
                    else if (g.Money >= 120) g.Place(Build.Tower, new Vec2(-20 + g.Money % 41, -24 - g.Money % 7));
                }
                bool defend = g.WaveActive || g.WaveIn < 25 || g.Hero.Hp < 350;
                var nest = g.Nests.Where(n => n.Alive).OrderBy(n => (n.Pos - g.Core.Pos).Length).FirstOrDefault();
                if (defend)
                {
                    if ((g.Hero.Pos - g.Core.Pos).Length > 45) g.Return();
                    else g.MoveTo(new Vec2(0, -12));
                }
                else if (nest != null && g.Channel <= 0) g.MoveTo(nest.Pos + new Vec2(0, 9));
                var close = g.Units.FirstOrDefault(u => u.Alive && u.Team == 1 && (u.Pos - g.Hero.Pos).Length < 12);
                if (close != null) g.Grenade(close.Pos);
            });
            output.WriteLine($"semente {seed}: {Report(m)}");
            if (m.Finished && m.Winner == 0) wins++;
        }
        Assert.True(wins >= 2, $"venceu {wins} de 3");
    }

    [Fact]
    public void TheSameSeedRepeatsTheMatch()
    {
        Match a = Create(seed: 5), b = Create(seed: 5);
        a.MoveTo(new Vec2(40, 40));
        b.MoveTo(new Vec2(40, 40));
        for (int i = 0; i < 200 * Battle.TicksPerSecond; i++)
        {
            a.Step();
            b.Step();
        }
        Assert.Equal(a.StateHash(), b.StateHash());
    }
}
