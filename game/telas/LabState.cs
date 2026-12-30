using System.Text.Json;

namespace IronGambit;

/// <summary>Onde o usuário estava no Lab, para a janela do Lab ao vivo reabrir no mesmo lugar. Nulo: a tela não foi aberta.</summary>
public sealed record LabState
{
    public sealed record HangarState(string Unit, int Act, float[] View, bool AutoTurn);
    public sealed record Piece(string Unit, int Team, float X, float Y);
    /// <param name="Scene">Batalha pronta, ou -1 no campo montado à mão.</param>
    public sealed record ArenaState(int Scene, bool Editing, float Speed, float[] View, Piece[] Pieces);
    public sealed record MapState(float[] View, bool Robots);
    public sealed record SampleState(int Mode, float Speed, bool United, float[] View);

    public string Tab { get; init; } = "";
    public HangarState? Hangar { get; init; }
    public ArenaState? Arena { get; init; }
    public MapState? Map { get; init; }
    public SampleState? Sample { get; init; }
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
