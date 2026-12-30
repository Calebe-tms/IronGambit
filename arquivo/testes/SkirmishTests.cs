using IronGambit.Sim;
using Xunit;

namespace IronGambit.Tests;

public class SkirmishTests
{
    private static string Data(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, file));
    private static readonly SampleMap Map = SampleMap.Parse(Data("amostra.json"));

    private static Skirmish Create(int mode) =>
        Map.Create(mode, UnitDef.ParseAll(Data("units.json"), Data("civ_units.json")), StructureDef.ParseAll(Data("survival.json")), 1);

    public static TheoryData<int> Modes => [.. Enumerable.Range(0, Map.Modes.Length)];

    [Theory, MemberData(nameof(Modes))]
    public void TheFightNeverEndsAndNobodyWalksThroughRocksOrBuildings(int mode)
    {
        var a = Create(mode);
        var b = Create(mode);
        int buildings = Map.Buildings.Length, fell = 0, entered = 0, last = a.Units.Max(u => u.Id);
        for (int tick = 0; tick < 90 * Battle.TicksPerSecond; tick++)
        {
            a.Step();
            b.Step();
            Assert.False(a.Finished);
            fell += a.Events.Count(e => e.Kind == BattleEventKind.Died);
            entered += a.Units.Count(u => u.Id > last);
            last = Math.Max(last, a.Units.Max(u => u.Id));
            Assert.Equal(buildings, a.Units.Count(u => u is { Alive: true, Structure: not null }));
            foreach (var u in a.Units.Where(u => u.Alive && u.Structure == null && !u.Def.Flying))
                Assert.DoesNotContain(a.Map.Obstacles, o => (o.Pos - u.Pos).Length < o.Radius + u.Def.Radius - 0.5f);
        }
        Assert.Equal(a.StateHash(), b.StateHash());
        bool fight = Map.Modes[mode].Squads.Any(s => s.Team == 1);
        Assert.Equal(fight, fell > 10);
        Assert.Equal(fight, entered > 10);
    }

    [Fact]
    public void WithoutEnemiesEveryoneStaysAtTheirPost()
    {
        int mode = Array.FindIndex(Map.Modes, m => m.Squads.Length > 0 && m.Squads.All(s => s.Team == 0));
        var battle = Create(mode);
        for (int i = 0; i < 20 * Battle.TicksPerSecond; i++) battle.Step();
        foreach (var u in battle.Units.Where(u => u.Structure == null))
            Assert.Contains(Map.Modes[mode].Squads, s => s.Unit == u.Def.Id && (new Vec2(s.Post[0], s.Post[1]) - u.Pos).Length < 8);
    }
}
