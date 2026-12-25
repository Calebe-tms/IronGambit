using System.Text.Json;

namespace IronGambit.Sim;

public sealed record UnitDef(
    string Id, string Name, float MaxHp, float Damage, float Range, float Speed,
    float Radius, int CooldownTicks, float ProjectileSpeed, float SplashRadius)
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        RespectRequiredConstructorParameters = true,
    };

    public static Dictionary<string, UnitDef> ParseAll(string json) =>
        JsonSerializer.Deserialize<UnitDef[]>(json, Options)!.ToDictionary(d => d.Id);
}
