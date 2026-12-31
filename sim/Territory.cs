using System.Text.Json;

namespace IronGambit.Sim;

/// <summary>
/// Um território, lido de data/territorio.json (o mesmo arquivo que desenha a planta): borda, caminhos, maciços de rocha,
/// a base e os pontos. O chão é uma grade de células: cada uma é livre ou barrada.
/// </summary>
public sealed class Territory
{
    /// <summary>Meio lado da grade, em metros; passa da borda.</summary>
    public const float Half = 760;
    public const float Cell = 2;
    public const int Size = (int)(Half * 2 / Cell);
    private const float Road = 16, Trail = 9;

    public sealed record Point(string Id, string Kind, string Name, Vec2 At, bool Active);
    public sealed record Patch(string Kind, Vec2 At, float Radius);
    public sealed record Building(string Id, float Size, Vec2 At, Vec2 Facing);
    /// <summary>Uma curva entre dois pontos, já em trechos retos.</summary>
    public sealed record Path(bool IsRoad, float Width, Vec2[] Points);
    /// <summary>Um pedaço de muralha; Yaw em graus.</summary>
    public readonly record struct Wall(Vec2 At, float Yaw);

    public Vec2 Base { get; }
    public float BaseRadius { get; }
    public Vec2[] Gates { get; }
    public Vec2[] Border { get; }
    public Path[] Paths { get; }
    public Patch[] Patches { get; }
    public Point[] Spawners { get; }
    public Point[] Places { get; }
    public Point[] Hives { get; }
    public Building[] Buildings { get; }
    public Wall[] Walls { get; }
    /// <summary>Pilhas de carga no pátio da base.</summary>
    public Vec2[] Cargo { get; }

    private readonly bool[] _blocked = new bool[Size * Size];
    /// <summary>Metros até o chão livre mais próximo; 0 no chão livre.</summary>
    private readonly float[] _depth = new float[Size * Size];

    public Territory(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var home = root.GetProperty("base");
        (Base, BaseRadius) = (Read(home.GetProperty("at")), home.GetProperty("raio").GetSingle());
        Gates = [.. home.GetProperty("entradas").EnumerateArray().Select(Read)];
        Patches = [.. List("manchas").Select(m => new Patch(m.GetProperty("tipo").GetString()!, Read(m.GetProperty("at")), m.GetProperty("raio").GetSingle()))];
        Spawners = Points("spawners", "spawner");
        Places = Points("lugares", "lugar");
        Hives = Points("colmeia", "colmeia");
        Buildings = [.. List("predios").Select(b => new Building(b.GetProperty("id").GetString()!, b.GetProperty("size").GetSingle(),
            Read(b.GetProperty("at")), Read(b.GetProperty("facing"))))];
        Cargo = [.. root.GetProperty("cargas").EnumerateArray().Select(Read)];
        Paths = ReadPaths(root);
        Border = [.. root.GetProperty("contorno").EnumerateArray().Select(Read)];
        Walls = [.. new (int From, int To)[] { (-68, -13), (58, 162), (198, 250) }.SelectMany(arc =>
            Enumerable.Range(0, (int)((arc.To - arc.From) * MathF.PI / 180 * BaseRadius / 2.1f) + 1).Select(i =>
            {
                float angle = arc.From + i * 2.1f / BaseRadius * 180 / MathF.PI;
                return new Wall(Base + Way(angle) * BaseRadius, 90 - angle);
            }))];
        Carve();

        JsonElement[] List(string name) => [.. root.GetProperty(name).EnumerateArray()];
        Point[] Points(string list, string kind) => [.. List(list).Select(p => new Point(
            p.GetProperty("id").GetString()!,
            p.TryGetProperty("tipo", out var t) ? t.GetString()! : kind,
            p.TryGetProperty("nome", out var n) ? n.GetString()! : p.GetProperty("id").GetString()!,
            Read(p.GetProperty("at")),
            p.TryGetProperty("ativo", out var a) && a.GetBoolean()))];
    }

    private static Vec2 Read(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle());
    private static Vec2 Way(float degrees) => new(MathF.Cos(degrees * MathF.PI / 180), MathF.Sin(degrees * MathF.PI / 180));

    /// <summary>Os caminhos da planta, com a mesma curva de tools/planta.ps1.</summary>
    private Path[] ReadPaths(JsonElement root)
    {
        var at = root.GetProperty("nos").EnumerateObject().ToDictionary(n => n.Name, n => Read(n.Value));
        var links = new List<(string A, string B, bool IsRoad)>();
        foreach (var (name, road) in new[] { ("estradas", true), ("trilhas", false) })
            foreach (var e in root.GetProperty(name).EnumerateArray())
                links.Add((e[0].GetString()!, e[1].GetString()!, road));
        foreach (var name in new[] { "spawners", "lugares", "colmeia" })
            foreach (var p in root.GetProperty(name).EnumerateArray())
            {
                string id = p.GetProperty("id").GetString()!, to = p.GetProperty("liga").GetString()!;
                at[id] = Read(p.GetProperty("at"));
                if (!links.Any(l => (l.A == id && l.B == to) || (l.A == to && l.B == id))) links.Add((to, id, false));
            }
        return [.. links.Select((link, i) =>
        {
            Vec2 a = at[link.A], b = at[link.B], d = b - a;
            float length = d.Length;
            Vec2 control = (a + b) * 0.5f + new Vec2(-d.Y, d.X) * (0.22f * MathF.Sin((i + 1) * 2.4f));
            int steps = Math.Max(2, (int)(length / 8));
            var points = new Vec2[steps + 1];
            for (int s = 0; s <= steps; s++)
            {
                float t = s / (float)steps;
                points[s] = a * ((1 - t) * (1 - t)) + control * (2 * t * (1 - t)) + b * (t * t);
            }
            return new Path(link.IsRoad, link.IsRoad ? Road : Trail, points);
        })];
    }

    /// <summary>Onde fica o marco de um lugar: ao norte do ponto, para o herói parar na frente dele.</summary>
    public static Vec2 LandmarkAt(Point place) => place.At + new Vec2(0, -14);

    public bool Inside(Vec2 p)
    {
        bool inside = false;
        for (int i = 0, j = Border.Length - 1; i < Border.Length; j = i++)
        {
            Vec2 a = Border[i], b = Border[j];
            if ((a.Y > p.Y) != (b.Y > p.Y) && p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X) inside = !inside;
        }
        return inside;
    }

    public static Vec2 Center(int cell) => new((cell % Size + 0.5f) * Cell - Half, (cell / Size + 0.5f) * Cell - Half);
    public static int CellAt(Vec2 p) =>
        Math.Clamp((int)((p.Y + Half) / Cell), 0, Size - 1) * Size + Math.Clamp((int)((p.X + Half) / Cell), 0, Size - 1);

    public bool Blocked(Vec2 p) => _blocked[CellAt(p)];
    public bool BlockedCell(int cell) => _blocked[cell];

    /// <summary>Metros para dentro da rocha (ou para fora da borda), com interpolação; 0 no chão livre.</summary>
    public float Depth(Vec2 p)
    {
        float x = Math.Clamp((p.X + Half) / Cell - 0.5f, 0, Size - 1.001f), y = Math.Clamp((p.Y + Half) / Cell - 0.5f, 0, Size - 1.001f);
        int i = (int)x, j = (int)y, at = j * Size + i;
        float u = x - i, v = y - j;
        return (_depth[at] * (1 - u) + _depth[at + 1] * u) * (1 - v) + (_depth[at + Size] * (1 - u) + _depth[at + Size + 1] * u) * v;
    }

    private static void Around(Vec2 at, float reach, Action<int, float> visit)
    {
        int first = CellAt(at - new Vec2(reach, reach)), last = CellAt(at + new Vec2(reach, reach));
        for (int row = first / Size; row <= last / Size; row++)
            for (int column = first % Size; column <= last % Size; column++)
            {
                int cell = row * Size + column;
                float distance = (Center(cell) - at).Length;
                if (distance <= reach) visit(cell, distance);
            }
    }

    private void Carve()
    {
        // O que fica sempre livre: os caminhos, a base e o entorno de cada ponto.
        var open = new bool[_blocked.Length];
        foreach (var path in Paths)
            for (int i = 1; i < path.Points.Length; i++)
            {
                Vec2 a = path.Points[i - 1], d = path.Points[i] - a;
                float wide = path.Width / 2 + 2;
                Around(a + d * 0.5f, d.Length / 2 + wide, (cell, _) =>
                {
                    Vec2 p = Center(cell) - a;
                    float t = Math.Clamp(Vec2.Dot(p, d) / MathF.Max(d.LengthSquared, 0.0001f), 0, 1);
                    if ((p - d * t).Length < wide) open[cell] = true;
                });
            }
        Around(Base, BaseRadius + 14, (cell, _) => open[cell] = true);
        foreach (var p in Spawners.Concat(Places).Concat(Hives)) Around(p.At, p.Kind == "spawner" ? 22 : 28, (cell, _) => open[cell] = true);

        for (int cell = 0; cell < _blocked.Length; cell++)
        {
            Vec2 p = Center(cell);
            if (!Inside(p)) { _blocked[cell] = true; continue; }
            if (open[cell]) continue;
            float threshold = 0.6f;
            foreach (var patch in Patches)
                if (patch.Kind == "rochas") threshold = MathF.Min(threshold, 0.47f + 0.13f * Math.Clamp((p - patch.At).Length / patch.Radius, 0, 1));
            _blocked[cell] = Noise(p * (1 / 62f)) * 0.7f + Noise(p * (1 / 23f) + new Vec2(31, 7)) * 0.3f > threshold;
        }

        // O rochedo que protege o lado leste da base.
        Around(Base, BaseRadius + 14, (cell, distance) =>
        {
            Vec2 p = Center(cell) - Base;
            float angle = MathF.Atan2(p.Y, p.X) * 180 / MathF.PI;
            if (distance > BaseRadius - 6 && angle is > -13 and < 32) _blocked[cell] = true;
        });
        foreach (var b in Buildings) Around(b.At, b.Size / 2, (cell, _) => _blocked[cell] = true);
        foreach (var p in Places) Around(LandmarkAt(p), 8, (cell, _) => _blocked[cell] = true);
        foreach (var w in Walls) Around(w.At, 1.7f, (cell, _) => _blocked[cell] = true);
        foreach (var c in Cargo) Around(c, 3, (cell, _) => _blocked[cell] = true);

        CloseUnreachable();
        MeasureDepth();
    }

    /// <summary>Bolsão de chão a que ninguém chega vira rocha.</summary>
    private void CloseUnreachable()
    {
        var reached = new bool[_blocked.Length];
        var next = new Stack<int>();
        int start = CellAt(Gates[0]);
        reached[start] = true;
        next.Push(start);
        while (next.TryPop(out int cell))
            foreach (int near in (ReadOnlySpan<int>)[cell - 1, cell + 1, cell - Size, cell + Size])
                if (near >= 0 && near < _blocked.Length && !reached[near] && !_blocked[near])
                {
                    reached[near] = true;
                    next.Push(near);
                }
        for (int i = 0; i < _blocked.Length; i++)
            if (!reached[i]) _blocked[i] = true;
    }

    private void MeasureDepth()
    {
        const float straight = Cell, diagonal = Cell * 1.4142f;
        for (int i = 0; i < _depth.Length; i++) _depth[i] = _blocked[i] ? 10000 : 0;
        for (int y = 1; y < Size - 1; y++)
            for (int x = 1; x < Size - 1; x++)
            {
                int i = y * Size + x;
                _depth[i] = MathF.Min(_depth[i], MathF.Min(
                    MathF.Min(_depth[i - 1] + straight, _depth[i - Size] + straight),
                    MathF.Min(_depth[i - Size - 1] + diagonal, _depth[i - Size + 1] + diagonal)));
            }
        for (int y = Size - 2; y > 0; y--)
            for (int x = Size - 2; x > 0; x--)
            {
                int i = y * Size + x;
                _depth[i] = MathF.Min(_depth[i], MathF.Min(
                    MathF.Min(_depth[i + 1] + straight, _depth[i + Size] + straight),
                    MathF.Min(_depth[i + Size + 1] + diagonal, _depth[i + Size - 1] + diagonal)));
            }
    }

    /// <summary>Ruído suave de 0 a 1, igual em qualquer máquina.</summary>
    private static float Noise(Vec2 p)
    {
        int x = (int)MathF.Floor(p.X), y = (int)MathF.Floor(p.Y);
        float u = p.X - x, v = p.Y - y;
        u = u * u * (3 - 2 * u);
        v = v * v * (3 - 2 * v);
        static float Dice(int x, int y)
        {
            uint h = (uint)x * 374761393u + (uint)y * 668265263u;
            h = (h ^ h >> 13) * 1274126177u;
            return ((h ^ h >> 16) & 0xffff) / 65535f;
        }
        return (Dice(x, y) * (1 - u) + Dice(x + 1, y) * u) * (1 - v) + (Dice(x, y + 1) * (1 - u) + Dice(x + 1, y + 1) * u) * v;
    }
}
