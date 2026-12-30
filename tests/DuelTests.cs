using IronGambit.Sim;
using Xunit;
using Xunit.Abstractions;

namespace IronGambit.Tests;

public class DuelTests(ITestOutputHelper output)
{
    private static string Data(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, file));
    private static readonly Dictionary<string, UnitDef> Units = UnitDef.ParseAll(Data("units.json"));

    private static (MapDef Map, Vec2 Center) Field(string id)
    {
        if (id == "deserto")
        {
            var layout = DesertLayout.Parse(Data("deserto.json"));
            return (layout.Field(), layout.Base);
        }
        if (id == "base") return (SampleMap.Parse(Data("amostra.json")).Field(), new Vec2(19, 5));
        return (new MapDef("Liso", 34, 24, []), default);
    }

    private static Duel Create(string map, string a, int countA, string b, int countB, ulong seed)
    {
        var (field, center) = Field(map);
        return new Duel(field, new Side(Units[a], countA), new Side(Units[b], countB), center, seed);
    }

    public static TheoryData<string, string, string> Fights()
    {
        var data = new TheoryData<string, string, string>();
        foreach (string map in (string[])["liso", "base", "deserto"])
            foreach (var (a, b) in ((string, string)[])[("rifleman", "rifleman"), ("rifleman", "stingwing"), ("stingwing", "rifleman"), ("stingwing", "stingwing")])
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
        Assert.NotEqual(Battle.Draw, duel.Winner);
    }

    [Fact]
    public void TheSameSeedRepeatsTheFight()
    {
        Duel a = Create("base", "rifleman", 5, "stingwing", 9, 3), b = Create("base", "rifleman", 5, "stingwing", 9, 3);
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
        foreach (string map in (string[])["liso", "base", "deserto"])
            Assert.Equal(80, Create(map, "rifleman", 40, "stingwing", 40, 1).Units.Count);
    }
}
