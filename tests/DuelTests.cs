using IronGambit.Sim;
using Xunit;
using Xunit.Abstractions;

namespace IronGambit.Tests;

public class DuelTests(ITestOutputHelper output)
{
    private static (MapDef Map, Vec2 Center) Field(string id)
    {
        if (id == "pedras") return (new MapDef("Pedras", 34, 24, [new Obstacle(ObstacleKind.Rubble, 0, 0, 4), new Obstacle(ObstacleKind.Rubble, -6, 9, 3), new Obstacle(ObstacleKind.Rubble, 7, -8, 3)]), default);
        return (new MapDef("Liso", 34, 24, []), default);
    }

    private static Duel Create(string map, string a, int countA, string b, int countB, ulong seed)
    {
        var (field, center) = Field(map);
        return new Duel(field, new Side(TestUnits.All[a], countA), new Side(TestUnits.All[b], countB), center, seed);
    }

    public static TheoryData<string, string, string> Fights()
    {
        var data = new TheoryData<string, string, string>();
        foreach (string map in (string[])["liso", "pedras"])
            foreach (var (a, b) in ((string, string)[])[("atirador", "atirador"), ("atirador", "voador"), ("voador", "atirador"), ("voador", "voador")])
                data.Add(map, a, b);
        return data;
    }

    [Theory]
    [MemberData(nameof(Fights))]
    public void EveryMatchupEndsWithAWinnerAndNobodyWalksThroughRocks(string map, string a, string b)
    {
        var duel = Create(map, a, 6, b, 6, 1);
        var (field, _) = Field(map);
        while (!duel.Finished)
        {
            duel.Step();
            foreach (var u in duel.Units.Where(u => u.Alive && !u.Def.Flying))
                Assert.All(field.Obstacles, o => Assert.True((u.Pos - o.Pos).Length > o.Radius - 0.3f, $"{u.Def.Id} entrou em uma rocha em {u.Pos}"));
        }
        output.WriteLine($"{duel.Tick * Battle.Dt:F1}s, vencedor {duel.Winner}, {duel.AliveCount(0)} x {duel.AliveCount(1)}");
        // A luta termina com um lado no chão; sem sorte no combate, dois iguais podem cair juntos.
        Assert.True(duel.AliveCount(0) == 0 || duel.AliveCount(1) == 0);
        if (a != b) Assert.NotEqual(Battle.Draw, duel.Winner);
    }

    [Fact]
    public void TheSameSeedRepeatsTheFight()
    {
        Duel a = Create("pedras", "atirador", 5, "voador", 9, 3), b = Create("pedras", "atirador", 5, "voador", 9, 3);
        while (!a.Finished)
        {
            a.Step();
            b.Step();
            Assert.Equal(a.StateHash(), b.StateHash());
        }
        Assert.Equal(a.Winner, b.Winner);
    }

    [Fact]
    public void TheLargestSidesFitOnEveryMap()
    {
        foreach (string map in (string[])["liso", "pedras"])
            Assert.Equal(80, Create(map, "atirador", 40, "voador", 40, 1).Units.Count);
    }
}
