using System.Text.Json;

namespace IronGambit.Sim;

/// <summary>Tecnologia que se instala em um robô. Os fatores multiplicam os atributos; Splash soma metros de área.</summary>
public sealed record TechDef(
    string Id, string Unit, string Name, string Hint,
    float Hp = 1, float Damage = 1, float Range = 1, float Speed = 1, float Cooldown = 1, float Splash = 0)
{
    /// <summary>Quantas cabem em um robô.</summary>
    public const int Slots = 2;

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        RespectRequiredConstructorParameters = true,
    };

    public static TechDef[] ParseAll(string json) => JsonSerializer.Deserialize<TechDef[]>(json, Options)!;

    public UnitDef Apply(UnitDef def) => def with
    {
        MaxHp = def.MaxHp * Hp,
        Damage = def.Damage * Damage,
        Range = def.Range * Range,
        Speed = def.Speed * Speed,
        CooldownTicks = Math.Max(1, (int)MathF.Round(def.CooldownTicks * Cooldown)),
        SplashRadius = def.SplashRadius + Splash,
    };
}
