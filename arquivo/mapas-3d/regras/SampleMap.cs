using System.Text.Json;

namespace IronGambit.Sim;

/// <summary>O mapa da base, lido de data/amostra.json: o que há no chão.</summary>
public sealed record SampleMap(float HalfX, float HalfY, float[][] Rocks, float[][] Craters, SampleMap.Building[] Buildings,
    float[][] Lamps, float[][] Walls, float[][] Trees, float[][] Nest)
{
    /// <summary>Prédio de cenário. Size é o lado do terreno que ocupa.</summary>
    public sealed record Building(string Id, float Size, float[] At, float[] Facing);

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { RespectRequiredConstructorParameters = true };

    public static SampleMap Parse(string json) => JsonSerializer.Deserialize<SampleMap>(json, Options)!;

    public MapDef Field() => new("Base", HalfX, HalfY,
    [
        .. Rocks.Concat(Craters).Concat(Nest).Select(r => Block(r[0], r[1], r[2])),
        .. Walls.Select(w => Block(w[0], w[1], 1.2f)),
        .. Buildings.Select(b => Block(b.At[0], b.At[1], b.Size / 2)),
    ]);

    private static Obstacle Block(float x, float y, float radius) => new(ObstacleKind.Rubble, x, y, radius);
}
