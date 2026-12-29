using System.Text.Json;

namespace IronGambit.Sim;

/// <summary>Jazida de metal. Acaba.</summary>
public sealed class Deposit(Vec2 pos, int amount)
{
    public Vec2 Pos { get; } = pos;
    public int Total { get; } = amount;
    public int Left { get; internal set; } = amount;
}

/// <summary>Anel de jazidas em volta da base: quantas, a que distância e com quanto metal cada uma.</summary>
public readonly record struct DepositRing(int Count, float Near, float Far, int Amount);

/// <summary>
/// Mapa redondo da Sobrevivência, lido de um arquivo (data/deserto.json). Rochas e ruínas ficam sempre no mesmo lugar;
/// a semente só sorteia as jazidas. O cenário lê daqui tudo o que barra o caminho.
/// </summary>
public sealed class SurvivalMap
{
    // Colunas, postes e o que há de rocha em cada lugar marcante acompanham o desenho do cenário, por isso ficam no código.
    public static readonly float[] Poles = [.. Enumerable.Range(0, 12).Select(i => 44 + i * 21f)];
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
    /// <summary>Onde fica o núcleo.</summary>
    public Vec2 Base { get; }
    /// <summary>Metade do lado do núcleo.</summary>
    public const float CoreHalf = 12;
    /// <summary>De onde saem as ondas, em volta da base.</summary>
    public Vec2[] Entries { get; }
    /// <summary>Mesetas e pontas do paredão: rocha alta, que barra tiro e passagem.</summary>
    public Obstacle[] Mesas { get; }
    /// <summary>Montes de pedra: barram a passagem, mas não o tiro.</summary>
    public Obstacle[] Boulders { get; }
    public Obstacle[] Craters { get; }
    public (string Robot, Vec2 Pos)[] Wrecks { get; }
    public DepositRing[] Rings { get; }
    private readonly Obstacle[] _all;

    private SurvivalMap(JsonElement root)
    {
        Name = root.GetProperty("name").GetString()!;
        Half = root.GetProperty("half").GetSingle();
        Radius = root.GetProperty("radius").GetSingle();
        Temple = Point(root.GetProperty("temple"));
        Ship = Point(root.GetProperty("ship"));
        Outpost = Point(root.GetProperty("outpost"));
        Gambit = Point(root.GetProperty("gambit"));
        Base = root.TryGetProperty("base", out var home) ? Point(home) : default;
        Entries = [.. root.GetProperty("entries").EnumerateArray().Select(Point)];
        Mesas = Circles("mesas", ObstacleKind.Building);
        Boulders = Circles("boulders", ObstacleKind.Rubble);
        Craters = Circles("craters", ObstacleKind.Rubble);
        Wrecks = [.. root.GetProperty("wrecks").EnumerateArray().Select(w => (w.GetProperty("robot").GetString()!, Point(w.GetProperty("pos"))))];
        Rings = [.. root.GetProperty("deposits").EnumerateArray().Select(r => new DepositRing(
            r.GetProperty("count").GetInt32(), r.GetProperty("near").GetSingle(), r.GetProperty("far").GetSingle(), r.GetProperty("amount").GetInt32()))];
        _all = Solids();

        Obstacle[] Circles(string name, ObstacleKind kind) => [.. root.GetProperty(name).EnumerateArray()
            .Select(c => new Obstacle(kind, c[0].GetSingle(), c[1].GetSingle(), c[2].GetSingle()))];
    }

    private static Vec2 Point(JsonElement p) => new(p[0].GetSingle(), p[1].GetSingle());

    public static SurvivalMap Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        return new SurvivalMap(document.RootElement);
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
        foreach (var (_, pos) in Wrecks) Block(ObstacleKind.Rubble, pos, 0, 0, 3);
        Block(ObstacleKind.Rubble, Gambit, 0, 0, 6);
        foreach (float y in Poles) Block(ObstacleKind.Rubble, new Vec2(RoadX(y) + PoleOffset, y), 0, 0, 0.6f);
        return [.. all];
    }

    /// <summary>Eixo da estrada em cada y: sai da base, passa pelo posto e deixa o vale pelo desfiladeiro, ao sul.</summary>
    public static float RoadX(float y) =>
        MathF.Sin((y - 235) * 0.035f) * 14 * Smooth(235, 262, y) - 41 * Smooth(40, 139, y) * (1 - Smooth(139, 225, y));

    private static float Smooth(float from, float to, float v)
    {
        float t = Math.Clamp((v - from) / (to - from), 0, 1);
        return t * t * (3 - 2 * t);
    }

    /// <summary>O campo de batalha de uma partida, com as jazidas sorteadas pela semente.</summary>
    public (MapDef Map, List<Deposit> Deposits) Create(ulong seed)
    {
        var rng = new Rng(seed * 31 + 7);
        var deposits = new List<Deposit>();

        // Anéis: quanto mais longe, mais metal. Os primeiros ficam sempre ao alcance da base.
        foreach (var (count, near, far, amount) in Rings)
            for (int i = 0; i < count; i++)
                for (int attempt = 0; attempt < 80; attempt++)
                {
                    float angle = MathF.Tau * (i + rng.Range(0.15f, 0.85f)) / count, distance = rng.Range(near, far);
                    var at = Base + new Vec2(MathF.Cos(angle), MathF.Sin(angle)) * distance;
                    // No último recurso vale qualquer lugar livre da volta, para nunca faltar jazida.
                    if (attempt > 40) at = Base + new Vec2(MathF.Cos(angle + attempt), MathF.Sin(angle + attempt)) * distance;
                    if (at.Length > Radius - 6 || _all.Any(o => (o.Pos - at).Length - o.Radius < 6) || deposits.Exists(d => (d.Pos - at).Length < 14)) continue;
                    deposits.Add(new Deposit(at, amount));
                    break;
                }

        return (Field(), deposits);
    }

    private MapDef Field() => new(Name, Half, Half, _all) { Radius = Radius };
}
