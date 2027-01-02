using IronGambit.Sim;
using Xunit;
using Xunit.Abstractions;

namespace IronGambit.Tests;

public class CombatTests(ITestOutputHelper output)
{
    [Fact]
    public void ArmorReducesEachHitButNeverBlocksIt()
    {
        UnitDef rifleman = TestUnits.All["atirador"], wasp = TestUnits.All["voador"];
        Assert.Equal(wasp.Damage - rifleman.Armor, wasp.DamageTo(rifleman));
        Assert.Equal(1, (wasp with { Damage = 2 }).DamageTo(rifleman));
    }

    [Fact]
    public void SlowTurnerOnlyShootsAfterFacingTheTarget()
    {
        var b = new Battle(1);
        var slow = b.AddUnit(TestUnits.All["atirador"] with { TurnSpeed = 90 }, 0, default);
        b.AddUnit(TestUnits.All["atirador"] with { Speed = 0, Damage = 0, MaxHp = 100000 }, 1, new Vec2(-8, 0)); // nas costas
        int first = 0;
        for (int i = 0; i < 120 && first == 0; i++)
        {
            b.Step();
            if (b.Events.Any(e => e.Kind == BattleEventKind.Fired && e.Unit == slow)) first = b.Tick;
        }
        // 170 graus a 90 por segundo (30 passos) pedem 57 passos; dentro de 10 graus já pode atirar.
        Assert.InRange(first, 57, 80);
        Assert.Equal(default, slow.Pos);
    }

    [Fact]
    public void AFlyerChargesBeforeEveryShot()
    {
        var b = new Battle(1);
        var def = TestUnits.All["voador"];
        var flyer = b.AddUnit(def, 0, default);
        b.AddUnit(TestUnits.All["atirador"] with { Speed = 0, Damage = 0, MaxHp = 100000 }, 1, new Vec2(6, 0));
        var shots = new List<int>();
        for (int i = 0; i < 400; i++)
        {
            int charge = flyer.Windup;
            b.Step();
            if (!b.Events.Any(e => e.Kind == BattleEventKind.Fired && e.Unit == flyer)) continue;
            Assert.Equal(def.WindupTicks, charge);
            shots.Add(b.Tick);
        }
        Assert.True(shots.Count >= 4);
        Assert.All(shots.Zip(shots.Skip(1)), p => Assert.Equal(def.ShotTicks, p.Second - p.First));
    }

    [Fact]
    public void FlyersShootOnTheMoveAndSpreadOut()
    {
        var b = new Battle(1);
        var def = TestUnits.All["voador"];
        for (int i = 0; i < 6; i++) b.AddUnit(def, 0, new Vec2(-20, i * 1.5f));
        b.AddUnit(TestUnits.All["atirador"] with { Speed = 0, Damage = 0, MaxHp = 100000 }, 1, default);
        var flyers = b.Units.Where(u => u.Def == def).ToArray();
        int shots = 0, moving = 0;
        float closest = float.MaxValue;
        var speeds = new List<float>();
        int samples = 0, fast = 0, floating = 0;
        for (int i = 0; i < 1500; i++)
        {
            b.Step();
            foreach (var e in b.Events.Where(e => e.Kind == BattleEventKind.Fired && e.Unit.Def == def))
            {
                shots++;
                if ((e.Unit.Pos - e.Unit.PrevPos).Length > 0.01f) moving++;
            }
            if (i < 600) continue;
            Assert.All(flyers, u => Assert.True(u.Pos.Length < def.Range + 2));
            samples += flyers.Length;
            fast += flyers.Count(u => (u.Pos - u.PrevPos).Length / Battle.Dt > def.Speed * 0.6f);
            floating += flyers.Count(u => (u.Pos - u.PrevPos).Length / Battle.Dt < def.Speed * 0.4f);
            speeds.Add(flyers.Average(u => (u.Pos - u.PrevPos).Length) / Battle.Dt);
            closest = MathF.Min(closest, flyers.SelectMany(u => flyers.Where(o => o.Id > u.Id).Select(o => (o.Pos - u.Pos).Length)).Min());
        }
        output.WriteLine($"{moving} de {shots} tiros em movimento, {speeds.Average():F1} m/s em combate, distância mínima {closest:F1}, {100 * fast / samples}% em arrancada, {100 * floating / samples}% pairando");
        Assert.True(shots > 80 && moving >= shots * 0.95f);
        Assert.True(speeds.Average() > 0.9f);
        Assert.True(fast > samples / 5 && floating > samples / 5, "deve alternar arrancadas e pausas");
        Assert.True(closest > 1);
    }
}
