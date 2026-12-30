namespace IronGambit.Sim;

public static class Scenarios
{
    /// <summary>Cena de teste: 60 do enxame (time 0) contra 2 gigantes (time 1).</summary>
    public static Battle SwarmVsGiants(IReadOnlyDictionary<string, UnitDef> defs, ulong seed)
    {
        var battle = new Battle(seed);
        battle.AddGroup(defs["swarm"], 0, new Vec2(-20, 0), columns: 5, rows: 12, spacing: 1.8f);
        battle.AddGroup(defs["giant"], 1, new Vec2(20, 0), columns: 1, rows: 2, spacing: 9f);
        return battle;
    }

    /// <summary>Aranhas (time 0) contra um exército misto (time 1).</summary>
    public static Battle SpidersVsMixed(IReadOnlyDictionary<string, UnitDef> defs, ulong seed)
    {
        var battle = new Battle(seed);
        battle.AddGroup(defs["spider"], 0, new Vec2(-20, 0), columns: 1, rows: 5, spacing: 5.8f);
        battle.AddGroup(defs["swarm"], 1, new Vec2(18, 0), columns: 3, rows: 11, spacing: 1.8f);
        battle.AddGroup(defs["giant"], 1, new Vec2(26, 0), columns: 1, rows: 1, spacing: 9f);
        return battle;
    }

    /// <summary>Bastiões (time 0) contra um gigante e o enxame (time 1), para comparar os modelos.</summary>
    public static Battle BastionVsGiants(IReadOnlyDictionary<string, UnitDef> defs, ulong seed)
    {
        var battle = new Battle(seed);
        battle.AddGroup(defs["bastion"], 0, new Vec2(-17, 0), columns: 1, rows: 4, spacing: 6f);
        battle.AddGroup(defs["giant"], 1, new Vec2(17, 0), columns: 1, rows: 1, spacing: 9f);
        battle.AddGroup(defs["swarm"], 1, new Vec2(13, 0), columns: 2, rows: 14, spacing: 1.8f);
        return battle;
    }

    /// <summary>Teste de carga: 104 unidades de cada lado.</summary>
    public static Battle LargeBattle(IReadOnlyDictionary<string, UnitDef> defs, ulong seed)
    {
        var battle = new Battle(seed);
        for (int team = 0; team < 2; team++)
        {
            float side = team == 0 ? -1 : 1;
            battle.AddGroup(defs["swarm"], team, new Vec2(side * 21, 0), columns: 5, rows: 20, spacing: 1.9f);
            battle.AddGroup(defs["giant"], team, new Vec2(side * 32, 0), columns: 1, rows: 4, spacing: 9f);
        }
        return battle;
    }
}
