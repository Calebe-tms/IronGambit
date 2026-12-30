using System.Text.Json;

namespace IronGambit.Sim;

/// <summary>A amostra de cenário do Lab, lida de data/amostra.json: o que há no chão e as lutas para observar.</summary>
public sealed record SampleMap(float HalfX, float HalfY, float[][] Rocks, float[][] Craters, SampleMap.Building[] Buildings,
    float[][] Lamps, float[][] Walls, float[][] Trees, float[][] Nest, float[] Wreck, SampleMap.Mode[] Modes)
{
    public sealed record Building(string Id, float[] At, float[] Facing);
    public sealed record Mode(string Name, Group[] Squads);
    public sealed record Group(string Unit, int Team, int Count, float[] Entry, float[] Post, bool Hunts = false);

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { RespectRequiredConstructorParameters = true };

    public static SampleMap Parse(string json) => JsonSerializer.Deserialize<SampleMap>(json, Options)!;

    private static Vec2 Point(float[] p) => new(p[0], p[1]);

    public MapDef Field() => new("Amostra", HalfX, HalfY,
        [.. Rocks.Concat(Craters).Concat(Nest).Concat(Walls.Select(w => new[] { w[0], w[1], 1.2f })).Append([.. Wreck, 2.4f]).Select(r => new Obstacle(ObstacleKind.Rubble, r[0], r[1], r[2]))]);

    public Skirmish Create(int mode, IReadOnlyDictionary<string, UnitDef> units, IEnumerable<StructureDef> structures, ulong seed)
    {
        var defs = structures.ToDictionary(s => s.Id, s => s with { BuildSeconds = 0 });
        return new Skirmish(Field(), Buildings.Select(b => (defs[b.Id], Point(b.At), Point(b.Facing))),
            [.. Modes[mode].Squads.Select(s => new Squad(units[s.Unit], s.Team, s.Count, Point(s.Entry), Point(s.Post)) { Hunts = s.Hunts })], seed);
    }
}
