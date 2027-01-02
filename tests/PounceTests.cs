using IronGambit.Sim;
using Xunit;

namespace IronGambit.Tests;

/// <summary>Corrida e bote do Corredor.</summary>
public class PounceTests
{
    private static readonly Dictionary<string, UnitDef> Troops =
        UnitDef.ParseAll(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "units.json")));
    private static UnitDef Runner => Troops["corredor"];
    private static UnitDef Dummy => TestUnits.All["atirador"] with { Speed = 0.001f, Damage = 0, MaxHp = 100000, Armor = 0, TurnSpeed = 0 };

    [Fact]
    public void RunnerOutrunsAShooterAndEachOneDiffers()
    {
        var b = new Battle(1);
        var pack = Enumerable.Range(0, 20).Select(i => b.AddUnit(Runner, 0, new Vec2(0, i * 3))).ToArray();
        var speeds = pack.Select(Battle.SpeedOf).ToArray();
        Assert.All(speeds, s => Assert.InRange(s, Runner.Speed * 0.88f, Runner.Speed * 1.12f));
        Assert.True(speeds.Max() - speeds.Min() > Runner.Speed * 0.12f);
        Assert.True(speeds.Min() > TestUnits.All["atirador"].Speed);
    }

    [Fact]
    public void LeapsWithoutStoppingAndHurtsOnlyOnContact()
    {
        var b = new Battle(1);
        var runner = b.AddUnit(Runner with { Weave = 0 }, 0, default);
        var target = b.AddUnit(Dummy, 1, new Vec2(12, 0));
        bool leapt = false, slammed = false;
        var path = new List<float>();
        for (int i = 0; i < 90 && !slammed; i++)
        {
            b.Step();
            path.Add(runner.Pos.X);
            leapt |= b.Events.Any(e => e.Kind == BattleEventKind.Leapt);
            slammed = b.Events.Any(e => e.Kind == BattleEventKind.Slammed);
            if (!slammed) Assert.Equal(target.Def.MaxHp, target.Hp);
        }
        Assert.True(leapt && slammed);
        Assert.All(path.Zip(path.Skip(1)), p => Assert.True(p.Second > p.First)); // nunca para antes do golpe
        Assert.Equal(target.Def.MaxHp - Runner.Damage, target.Hp);
        Assert.Equal(0, runner.PounceCooldown); // sem recarga: o bote é um só
    }

    [Fact]
    public void TheFirstStrikeIsALeapEvenWhenAlreadyClose()
    {
        var drill = new AttackDrill(Runner, 1, Dummy, default, 2, fightsBack: false);
        var first = new List<BattleEventKind>();
        for (int i = 0; i < 90; i++)
        {
            drill.Step();
            first.AddRange(drill.Events.Where(e => e.Kind is BattleEventKind.Slammed or BattleEventKind.Fired).Select(e => e.Kind));
        }
        Assert.Equal(BattleEventKind.Slammed, first[0]);
        Assert.All(first.Skip(1), kind => Assert.Equal(BattleEventKind.Fired, kind)); // depois, de perto, morde
        Assert.True(first.Count > 2);
    }

    [Fact]
    public void PounceShovesTheLightMoreThanTheHeavy()
    {
        float Pushed(float mass)
        {
            var b = new Battle(1);
            b.AddUnit(Runner with { Weave = 0, Knockback = 0.5f }, 0, default); // a regra do empurrão, que o Corredor hoje não usa
            var target = b.AddUnit(Dummy with { Mass = mass, Speed = 0.001f }, 1, new Vec2(6, 0));
            bool hit = false;
            int after = 0;
            for (int i = 0; i < 120 && after < 8; i++)
            {
                b.Step();
                hit |= b.Events.Any(e => e.Kind == BattleEventKind.Slammed);
                if (hit) after++;
            }
            return target.Pos.X - 6;
        }
        float light = Pushed(60), heavy = Pushed(600);
        Assert.True(light > 0.35f, $"leve andou {light}");
        Assert.True(heavy < light * 0.4f, $"pesado andou {heavy}, leve {light}");
    }

    [Fact]
    public void AfterThePounceItBitesWithAShortWindup()
    {
        var b = new Battle(1);
        var runner = b.AddUnit(Runner with { Weave = 0 }, 0, default);
        b.AddUnit(Dummy, 1, new Vec2(6, 0));
        int windup = 0, bites = 0;
        for (int i = 0; i < 150; i++)
        {
            int charge = runner.Windup;
            b.Step();
            if (!b.Events.Any(e => e.Kind == BattleEventKind.Fired && e.Unit == runner)) continue; // o boneco de treino também atira
            windup = charge;
            bites++;
        }
        Assert.True(bites >= 2);
        Assert.Equal(Runner.WindupTicks, windup);
    }

    [Fact]
    public void LeapsOnlyOnceEvenWithANewTargetFarAway()
    {
        var b = new Battle(1);
        var runner = b.AddUnit(Runner with { Weave = 0 }, 0, default);
        b.AddUnit(Dummy with { MaxHp = 30 }, 1, new Vec2(6, 0)); // morre logo, e sobra o de longe
        var far = b.AddUnit(Dummy, 1, new Vec2(20, 0));
        int leaps = 0;
        for (int i = 0; i < 300; i++)
        {
            b.Step();
            leaps += b.Events.Count(e => e.Kind == BattleEventKind.Leapt && e.Unit == runner);
        }
        Assert.Equal(1, leaps);
        Assert.True(far.Hp < far.Def.MaxHp);
    }

    [Fact]
    public void PackWeavesButStaysDeterministic()
    {
        Battle Run()
        {
            var b = new Battle(7);
            b.AddGroup(Runner, 0, default, 3, 4, 2);
            b.AddGroup(Dummy, 1, new Vec2(20, 0), 1, 3, 2);
            for (int i = 0; i < 60; i++) b.Step();
            return b;
        }
        Battle first = Run();
        Assert.Equal(first.StateHash(), Run().StateHash());
        Assert.Contains(first.Units.Where(u => u.Team == 0), u => MathF.Abs(u.Facing.Y) > 0.01f);
    }
}
