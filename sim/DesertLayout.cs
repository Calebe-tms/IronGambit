using System.Text.Json;

namespace IronGambit.Sim;

/// <summary>
/// Vale redondo do deserto, lido de um arquivo (data/deserto.json). O cenário lê daqui tudo o que barra o caminho.
/// </summary>
public sealed class DesertLayout
{
    // Colunas, postes e o que há de rocha em cada lugar marcante acompanham o desenho do cenário, por isso ficam no código.
    public float[] Poles { get; }
    public const float PoleOffset = 7.2f;

    public string Name { get; }
    /// <summary>Metade do lado do mapa e o raio em que se anda e constrói.</summary>
    public float Half { get; }
    public float Radius { get; }
    /// <summary>Lugares marcantes. Y negativo é o norte.</summary>
    public Vec2 Temple { get; }
    public Vec2 Ship { get; }
    public Vec2 Outpost { get; }
    public Vec2 Gambit { get; }
    /// <summary>Centro da clareira.</summary>
    public Vec2 Base { get; }
    /// <summary>Mesetas e pontas do paredão: rocha alta, que barra tiro e passagem.</summary>
    public Obstacle[] Mesas { get; }
    /// <summary>Montes de pedra: barram a passagem, mas não o tiro.</summary>
    public Obstacle[] Boulders { get; }
    public Obstacle[] Craters { get; }

    private DesertLayout(JsonElement root)
    {
        Name = root.GetProperty("name").GetString()!;
        Half = root.GetProperty("half").GetSingle();
        Radius = root.GetProperty("radius").GetSingle();
        Temple = Point(root.GetProperty("temple"));
        Ship = Point(root.GetProperty("ship"));
        Outpost = Point(root.GetProperty("outpost"));
        Gambit = Point(root.GetProperty("gambit"));
        Base = root.TryGetProperty("base", out var home) ? Point(home) : default;
        Mesas = Circles("mesas", ObstacleKind.Building);
        Boulders = Circles("boulders", ObstacleKind.Rubble);
        Craters = Circles("craters", ObstacleKind.Rubble);
        // A estrada vai da base ao desfiladeiro, qualquer que seja o tamanho do vale.
        Poles = [.. Enumerable.Range(0, (int)((Reach + 15) / 21)).Select(i => 44 + i * 21f)];
        _all = Solids();

        Obstacle[] Circles(string name, ObstacleKind kind) => [.. root.GetProperty(name).EnumerateArray()
            .Select(c => new Obstacle(kind, c[0].GetSingle(), c[1].GetSingle(), c[2].GetSingle()))];
    }

    /// <summary>Onde começa o paredão, a partir do centro.</summary>
    public float Reach => Radius + 6;
    /// <summary>Quantas vezes o vale é maior que o primeiro que foi desenhado.</summary>
    public float Grow => Reach / 240;

    private static Vec2 Point(JsonElement p) => new(p[0].GetSingle(), p[1].GetSingle());

    public static DesertLayout Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        return new DesertLayout(document.RootElement);
    }

    /// <summary>Tudo o que barra o caminho: as rochas do arquivo e o que há de sólido no cenário.</summary>
    private Obstacle[] Solids()
    {
        List<Obstacle> all = [.. Mesas, .. Boulders, .. Craters];
        void Block(ObstacleKind kind, Vec2 at, float x, float y, float r) => all.Add(new Obstacle(kind, at.X + x, at.Y + y, r));
        foreach (float x in (float[])[-14, -5, 5, 14]) Block(ObstacleKind.Building, Temple, x, -57, 11);
        // Colunas da praça do templo: sete de cada lado.
        for (int i = 0; i < 14; i++) Block(ObstacleKind.Rubble, Temple + new Vec2(i % 2 == 0 ? -14.6f : 14.6f, -37 + i / 2 * 8.4f), 0, 0, 1.2f);
        foreach (float x in (float[])[-21.5f, -17.5f, 17.5f, 21.5f]) Block(ObstacleKind.Rubble, Temple, x, 17.6f, 2);
        foreach (var (along, r) in ((float, float)[])[(16, 3), (11, 3.8f), (6, 4), (-6, 6.5f), (-12, 5)])
            Block(ObstacleKind.Building, Ship, -0.41f * along, -0.91f * along, r);
        foreach (var (x, y, r) in ((float, float, float)[])[(-3, -3, 4), (-8.3f, 5, 4.5f), (1.5f, 8.2f, 3), (5.3f, -3.5f, 4), (-1.5f, 11.5f, 3.2f), (-5.5f, -9.5f, 4.5f)])
            Block(ObstacleKind.Rubble, Outpost, x, y, r);
        Block(ObstacleKind.Rubble, Gambit, 0, 0, 6);
        foreach (float y in Poles) Block(ObstacleKind.Rubble, new Vec2(RoadX(y) + PoleOffset, y), 0, 0, 0.6f);
        return [.. all];
    }

    /// <summary>Eixo da estrada em cada y: sai da base, passa pelo posto e deixa o vale pelo desfiladeiro, ao sul.</summary>
    public float RoadX(float y) => Road(y / Grow);

    private static float Road(float y) =>
        MathF.Sin((y - 235) * 0.035f) * 14 * Smooth(235, 262, y) - 41 * Smooth(40, 139, y) * (1 - Smooth(139, 225, y));

    private static float Smooth(float from, float to, float v)
    {
        float t = Math.Clamp((v - from) / (to - from), 0, 1);
        return t * t * (3 - 2 * t);
    }

    /// <summary>O campo de batalha.</summary>
    public MapDef Field() => new(Name, Half, Half, _all) { Radius = Radius };

    private readonly Obstacle[] _all;
}
