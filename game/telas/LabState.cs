using System.Text.Json;

namespace IronGambit;

/// <summary>Onde o usuário estava no Lab, para a janela do Lab ao vivo reabrir no mesmo lugar. Nulo: a tela não foi aberta.</summary>
public sealed record LabState
{
    public sealed record HangarState(string Unit, int Act, float[] View, bool AutoTurn, string Clip = "", string Other = "", string Panel = "");
    public sealed record FieldState(string UnitA, int CountA, string UnitB, int CountB, bool Fighting, float[] View);

    public string Tab { get; init; } = "";
    public HangarState? Hangar { get; init; }
    public FieldState? Field { get; init; }
    /// <summary>x, y, largura e altura da janela.</summary>
    public int[] Window { get; init; } = [];
    public string WindowMode { get; init; } = "";

    public string ToJson() => JsonSerializer.Serialize(this);

    public static LabState Parse(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<LabState>(json) ?? new LabState();
        }
        catch (JsonException)
        {
            return new LabState();
        }
    }
}
