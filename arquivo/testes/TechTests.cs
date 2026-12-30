using IronGambit.Sim;
using Xunit;

namespace IronGambit.Tests;

public class TechTests
{
    private static string Data(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, file));

    [Fact]
    public void EveryRobotHasTechnologiesToChooseFrom()
    {
        var units = UnitDef.ParseAll(Data("units.json"));
        var techs = TechDef.ParseAll(Data("techs.json"));
        Assert.All(techs, t => Assert.True(units.ContainsKey(t.Unit), t.Id));
        Assert.All(units.Keys, id => Assert.True(techs.Count(t => t.Unit == id) > TechDef.Slots, id));
        Assert.Equal(techs.Length, techs.Select(t => t.Id).Distinct().Count());
    }

    [Fact]
    public void ATechnologyChangesOnlyWhatItSays()
    {
        var spider = UnitDef.ParseAll(Data("units.json"))["spider"];
        var tuned = new TechDef("x", "spider", "X", "", Hp: 1.5f, Cooldown: 0.5f).Apply(spider);
        Assert.Equal(spider.MaxHp * 1.5f, tuned.MaxHp);
        Assert.Equal(spider.CooldownTicks / 2, tuned.CooldownTicks);
        Assert.Equal(spider with { MaxHp = tuned.MaxHp, CooldownTicks = tuned.CooldownTicks }, tuned);
    }
}
