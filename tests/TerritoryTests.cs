using IronGambit.Sim;
using Xunit;

namespace IronGambit.Sim.Tests;

public class TerritoryTests
{
    private static string Data(string name)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir!.FullName, "data", name))) dir = dir.Parent;
        return File.ReadAllText(Path.Combine(dir.FullName, "data", name));
    }

    private static readonly Territory Land = new(Data("territorio.json"));
    private static readonly UnitDef Walker = UnitDef.ParseAll(Data("units.json"))["corredor"];

    private static void Walk(Explore walk, Vec2 goal)
    {
        walk.MoveTo(goal);
        for (int i = 0; i < 400 * Battle.TicksPerSecond && walk.Walking; i++)
        {
            walk.Step();
            Assert.False(Land.Blocked(walk.Hero.Pos), $"herói dentro da rocha em {walk.Hero.Pos}");
        }
    }

    [Fact]
    public void HeroReachesEveryPoint()
    {
        foreach (var point in Land.Spawners.Concat(Land.Places).Concat(Land.Hives))
        {
            var walk = new Explore(Walker, Land);
            Walk(walk, point.At);
            Assert.True((walk.Hero.Pos - point.At).Length < 4, $"não chegou a {point.Name}: parou em {walk.Hero.Pos}");
        }
    }

    [Fact]
    public void PathsStayOpen()
    {
        foreach (var path in Land.Paths)
            foreach (var p in path.Points)
                // Na base os prédios ficam no meio das linhas da planta.
                // Junto de um lugar, o marco dele fica no meio das linhas.
                if ((p - Land.Base).Length > Land.BaseRadius + 14 && Land.Places.All(x => (p - x.At).Length > 24)) Assert.False(Land.Blocked(p), $"caminho barrado em {p}");
    }

    [Fact]
    public void BorderStopsTheHero()
    {
        var walk = new Explore(Walker, Land);
        var outside = new Vec2(-720, 0);
        Assert.True(Land.Blocked(outside));
        Walk(walk, outside);
        Assert.False(Land.Blocked(walk.Hero.Pos));
        Assert.True((walk.Hero.Pos - outside).Length > 60);
    }

    [Fact]
    public void FogRemembersWhereTheHeroWas()
    {
        var walk = new Explore(Walker, Land);
        var far = Land.Places[0].At;
        Assert.Equal(Explore.Unseen, walk.SeenAt(far));
        Walk(walk, far);
        Assert.Equal(Explore.Visible, walk.SeenAt(far));
        Walk(walk, Land.Base);
        Assert.Equal(Explore.Explored, walk.SeenAt(far));
        Assert.Equal(Explore.Visible, walk.SeenAt(Land.Base));
    }

    [Fact]
    public void HiveChangesWithTheSeed() =>
        Assert.Equal(Land.Hives.Length, Enumerable.Range(0, 20).Select(seed => new Explore(Walker, Land, (ulong)seed).Hive.Id).Distinct().Count());
}
