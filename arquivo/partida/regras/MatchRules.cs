using System.Text.Json;

namespace IronGambit.Sim;

/// <summary>Os números de uma partida de teste, lidos de data/partida.json.</summary>
public sealed record MatchRules(
    int StartMoney, float FirstWave, float WaveInterval, float WaveGrowth, float WaveSpawnDistance,
    int Slots, float ChannelSeconds, int ChannelCrates, int CrateValue,
    int RecruitRifleman, int RecruitMedic, int GuardCost, int TowerCost, int WallCost, int RepairCost, float RepairAmount,
    float GrenadeDamage, float GrenadeRadius, float GrenadeRange, float GrenadeCooldown,
    MatchRules.Wave[] Waves, MatchRules.Nest[] Nests, Dictionary<string, int> Bounty, float[][] Walls, float[][] Towers, float[][] Guards, UnitDef[] Units)
{
    public sealed record Wave(int Skitterling, int Stingwing, int Shield, int Looter);
    /// <summary>Um ninho: onde fica, quem o guarda e onde há estoques em volta.</summary>
    public sealed record Nest(string Name, float[] At, int Skitterling, int Stingwing, int Shield, float[][] Crates);

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { RespectRequiredConstructorParameters = true };

    public static MatchRules Parse(string json) => JsonSerializer.Deserialize<MatchRules>(json, Options)!;
}
