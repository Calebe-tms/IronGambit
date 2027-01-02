using IronGambit.Sim;

namespace IronGambit.Tests;

/// <summary>Bonecos de mentira, só para testar regras que o Corredor não usa: tiro, blindagem e voo. Não fazem parte do jogo.</summary>
internal static class TestUnits
{
    public static readonly Dictionary<string, UnitDef> All = UnitDef.ParseAll("""
        [
          { "id": "atirador", "name": "Atirador de teste", "maxHp": 500, "damage": 22, "range": 10, "speed": 4.5, "turnSpeed": 240,
            "radius": 0.6, "cooldownTicks": 20, "projectileSpeed": 36, "splashRadius": 0, "armor": 3 },
          { "id": "voador", "name": "Voador de teste", "maxHp": 220, "damage": 30, "range": 9, "speed": 8, "turnSpeed": 300,
            "radius": 0.6, "cooldownTicks": 48, "windupTicks": 27, "projectileSpeed": 11, "splashRadius": 0, "flying": true }
        ]
        """);
}
