using System.Text.Json;

namespace IronGambit.Sim;

public enum StructureKind { Core, Factory, Refinery, Tower, Bunker, Wall, Generator, Pylon, Depot }

/// <summary>Construção. SizeX é a medida na direção do inimigo; as duas são múltiplas de <see cref="Siege.BuildCell"/>.</summary>
public sealed record StructureDef(
    string Id, string Name, string Hint, StructureKind Kind, int Cost, float SizeX, float SizeY, float MaxHp, float BuildSeconds,
    float Damage = 0, float Range = 0, int CooldownTicks = 30, float ProjectileSpeed = 40, float SplashRadius = 0,
    string? StrongAgainst = null, float StrongFactor = 1,
    string? Produces = null, int Count = 0, int Income = 0, int Limit = 0,
    // Só na Sobrevivência: energia (positiva produz, negativa consome), alcance da rede, vagas, coletores e produção contínua.
    int Energy = 0, float PowerRadius = 0, int Slots = 0, int Collectors = 0, float ProduceSeconds = 0, int UnitCost = 0)
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        RespectRequiredConstructorParameters = true,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
    };

    /// <summary>A construção vista pelo combate.</summary>
    public UnitDef Body { get; } = new(Id, Name, MaxHp, Damage, Range, 0, MathF.Min(SizeX, SizeY) / 2,
        CooldownTicks, ProjectileSpeed, SplashRadius, StrongAgainst, StrongFactor);
    public bool Armed => Damage > 0;

    public static StructureDef[] ParseAll(string json) => JsonSerializer.Deserialize<StructureDef[]>(json, Options)!;
}
