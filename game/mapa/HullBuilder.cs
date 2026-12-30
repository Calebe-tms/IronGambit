using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace IronGambit;

/// <summary>Monta malhas de máquina somando chapas chanfradas, peças torneadas, placas curvas e cabos.</summary>
public sealed class HullBuilder
{
    /// <summary>Blindagem grafite, estrutura escura, aço polido, pintura do time, luz e brasa (luz fraca).</summary>
    public enum Paint { Armor, Metal, Steel, Accent, Glow, Ember }

    private const float Epsilon = 0.0005f;

    private readonly List<Vector3> _vertices = [], _normals = [];
    private readonly List<float> _tangents = [];
    private readonly List<Vector2> _uvs = [], _edges = [];
    private readonly List<Color> _colors = [];

    /// <summary>Nada foi somado; o Godot não aceita uma malha vazia.</summary>
    public bool IsEmpty => _vertices.Count == 0;

    /// <summary>Ponto da malha. Edge: distância até a borda da chapa e a maior distância possível nela.</summary>
    private readonly record struct Point(Vector3 P, Vector3 N, Vector2 Edge = default);

    /// <summary>Menor peça convexa que contém os pontos, com as quinas arredondadas.</summary>
    public HullBuilder Hull(Paint paint, float bevel, params Vector3[] points)
    {
        points = [.. points.Distinct()];
        var faces = new List<(Vector3 Normal, HashSet<Vector3> Corners)>();
        for (int a = 0; a < points.Length; a++)
            for (int b = a + 1; b < points.Length; b++)
                for (int c = b + 1; c < points.Length; c++)
                {
                    Vector3 cross = (points[b] - points[a]).Cross(points[c] - points[a]);
                    if (cross.LengthSquared() < 1e-10f) continue;
                    var normal = cross.Normalized();
                    var plane = new Plane(normal, normal.Dot(points[a]));
                    if (points.Any(p => plane.DistanceTo(p) > Epsilon)) plane = new Plane(-plane.Normal, -plane.D);
                    if (points.Any(p => plane.DistanceTo(p) > Epsilon)) continue;
                    HashSet<Vector3> corners = [.. points.Where(p => Mathf.Abs(plane.DistanceTo(p)) <= Epsilon)];
                    // Compara os cantos, não a direção: chapas vizinhas podem ser quase paralelas.
                    if (faces.Any(f => corners.IsSubsetOf(f.Corners))) continue;
                    faces.Add((plane.Normal, corners));
                }

        // Cada face encolhe um pouco; tiras ligam as faces vizinhas e polígonos fecham os cantos.
        var edges = new Dictionary<(Vector3, Vector3), (Point A, Point B)>();
        var tips = new Dictionary<Vector3, List<Point>>();
        foreach (var (n, corners) in faces)
        {
            Vector3 middle = Average(corners);
            Vector3 u = Side(n), v = n.Cross(u);
            Vector3[] ring = [.. corners.OrderBy(p => Mathf.Atan2((p - middle).Dot(v), (p - middle).Dot(u)))];
            Vector3[] inner = Inset(ring, n, bevel);
            Fan(paint, n, inner);
            for (int i = 0; i < ring.Length; i++)
            {
                int j = (i + 1) % ring.Length;
                Point a = new(inner[i], n), b = new(inner[j], n);
                if (!tips.TryGetValue(ring[i], out var tip)) tips[ring[i]] = tip = [];
                tip.Add(a);
                if (edges.TryGetValue((ring[j], ring[i]), out var other)) Quad(paint, Wear(n, other.A.N), a, b, other.A, other.B);
                else edges[(ring[i], ring[j])] = (a, b);
            }
        }
        foreach (var tip in tips.Values.Where(t => t.Count > 2))
        {
            Vector3 n = Average(tip.Select(p => p.N)).Normalized(), middle = Average(tip.Select(p => p.P));
            Vector3 u = Side(n), v = n.Cross(u);
            Point[] ring = [.. tip.OrderBy(p => Mathf.Atan2((p.P - middle).Dot(v), (p.P - middle).Dot(u)))];
            float wear = tip.Max(p => Wear(p.N, n));
            for (int i = 2; i < ring.Length; i++) Triangle(paint, wear, ring[0], ring[i - 1], ring[i]);
        }
        return this;
    }

    /// <summary>Como <see cref="Hull"/>, repetindo cada ponto do outro lado do plano X = 0.</summary>
    public HullBuilder Symmetric(Paint paint, float bevel, params Vector3[] points) =>
        Hull(paint, bevel, [.. points, .. points.Select(p => p with { X = -p.X })]);

    /// <summary>Hexágono partido dos Vorrak, deitado: cinco lados acesos de um anel.</summary>
    public HullBuilder BrokenHexagon(Vector3 center, float radius, float thickness)
    {
        for (int i = 0; i < 5; i++)
        {
            Vector3 a = Corner(i, radius), b = Corner(i + 1, radius), c = Corner(i, radius * 0.66f), d = Corner(i + 1, radius * 0.66f);
            Vector3 up = Vector3.Up * thickness;
            Hull(Paint.Glow, thickness * 0.2f, a, b, c, d, a + up, b + up, c + up, d + up);
        }
        return this;

        Vector3 Corner(int i, float r) => center + new Vector3(Mathf.Cos(i * Mathf.Tau / 6), 0, Mathf.Sin(i * Mathf.Tau / 6)) * r;
    }

    /// <summary>Chapa com o contorno convexo dado em XY, espessura em Z e bordas chanfradas.</summary>
    public HullBuilder Slab(Paint paint, float halfWidth, float chamfer, params Vector2[] outline)
    {
        Vector3[] ring = [.. outline.Select(p => new Vector3(p.X, p.Y, 0))];
        float area = 0;
        for (int i = 0; i < ring.Length; i++) area += ring[i].Cross(ring[(i + 1) % ring.Length]).Z;
        Vector3[] inner = Inset(ring, area > 0 ? Vector3.Back : Vector3.Forward, chamfer);
        Vector3 outside = new(0, 0, halfWidth - chamfer), top = new(0, 0, halfWidth);
        return Hull(paint, Mathf.Min(0.008f, chamfer * 0.4f),
            [.. ring.SelectMany(p => (Vector3[])[p + outside, p - outside]), .. inner.SelectMany(p => (Vector3[])[p + top, p - top])]);
    }

    /// <summary>Peça torneada: cada ponto do perfil é a posição ao longo do eixo e o raio ali.</summary>
    public HullBuilder Lathe(Paint paint, Vector3 origin, Vector3 axis, int sides, params Vector2[] profile)
    {
        axis = axis.Normalized();
        Vector3 u = Side(axis), v = axis.Cross(u);
        // Cada quina do perfil vira um pequeno chanfro.
        var rings = new List<(Vector2 At, Vector2 Normal)>();
        float widest = profile.Max(p => p.Y);
        for (int i = 1; i < profile.Length; i++)
        {
            Vector2 a = profile[i - 1], b = profile[i], d = (b - a).Normalized(), n = new(-d.Y, d.X);
            float cut = Mathf.Min(0.006f, a.DistanceTo(b) * 0.25f);
            rings.Add((i == 1 ? a : a + d * cut, n));
            rings.Add((i == profile.Length - 1 ? b : b - d * cut, n));
        }
        for (int r = 1; r < rings.Count; r++)
        {
            float wear = r % 2 == 0 ? Wear3(rings[r - 1].Normal, rings[r].Normal) : 0;
            for (int s = 0; s < sides; s++)
                Quad(paint, wear, At(r - 1, s), At(r - 1, s + 1), At(r, s), At(r, s + 1));
        }
        return this;

        static float Wear3(Vector2 a, Vector2 b) => Wear(new(a.X, a.Y, 0), new(b.X, b.Y, 0));
        Point At(int ring, int side)
        {
            var (sin, cos) = MathF.SinCos(Mathf.Tau * (side % sides) / sides);
            Vector3 dir = u * cos + v * sin;
            var (at, n) = rings[ring];
            return new(origin + axis * at.X + dir * at.Y, (axis * n.X + dir * n.Y).Normalized(),
                paint is Paint.Glow or Paint.Ember ? new(at.Y, widest) : new(0.05f, 0.05f)); // na luz, a distância até o centro
        }
    }

    /// <summary>Cilindro ou cone entre dois pontos, com tampas.</summary>
    public HullBuilder Rod(Paint paint, Vector3 from, Vector3 to, float fromRadius, float toRadius, int sides = 14)
    {
        float length = from.DistanceTo(to);
        return Lathe(paint, from, to - from, sides, new(0, 0), new(0, fromRadius), new(length, toRadius), new(length, 0));
    }

    /// <summary>Cabo liso que passa pelos pontos.</summary>
    public HullBuilder Cable(Paint paint, float radius, params Vector3[] path)
    {
        const int steps = 7, sides = 8;
        var line = new List<Vector3>();
        for (int i = 0; i < path.Length - 1; i++)
            for (int s = 0; s < steps; s++)
                line.Add(path[i].CubicInterpolate(path[i + 1], path[Math.Max(i - 1, 0)], path[Math.Min(i + 2, path.Length - 1)], s / (float)steps));
        line.Add(path[^1]);
        var rings = new List<Point[]>();
        Vector3 u = Side((line[1] - line[0]).Normalized());
        for (int i = 0; i < line.Count; i++)
        {
            Vector3 along = (line[Math.Min(i + 1, line.Count - 1)] - line[Math.Max(i - 1, 0)]).Normalized();
            u = u.Slide(along).Normalized();
            Vector3 v = along.Cross(u), at = line[i];
            rings.Add([.. Enumerable.Range(0, sides + 1).Select(s =>
            {
                var (sin, cos) = MathF.SinCos(Mathf.Tau * s / sides);
                Vector3 n = u * cos + v * sin;
                return new Point(at + n * radius, n);
            })]);
        }
        for (int i = 1; i < rings.Count; i++)
            for (int s = 0; s < sides; s++)
                Quad(paint, 0, rings[i - 1][s], rings[i - 1][s + 1], rings[i][s], rings[i][s + 1]);
        return this;
    }

    /// <summary>
    /// Placa curva de blindagem apoiada na casca: quatro cantos em volta, com folga entre as vizinhas e borda arredondada.
    /// </summary>
    public HullBuilder Plate(Paint paint, Shell shell, float lift, float gap, params Vector3[] corners)
    {
        const int cells = 9;
        const float bevel = 0.012f, thickness = 0.11f, flatness = 0.8f;
        Vector3 Out(float s, float t) => corners[0].Lerp(corners[1], s).Lerp(corners[3].Lerp(corners[2], s), t);
        // Quase plana entre os cantos: a casca fica facetada, com uma leve barriga em cada placa.
        Vector3[] flat = [.. corners.Select(shell.At)];
        Vector3 Surface(float s, float t) => shell.At(Out(s, t)).Lerp(flat[0].Lerp(flat[1], s).Lerp(flat[3].Lerp(flat[2], s), t), flatness);
        Vector3 Normal(float s, float t)
        {
            const float d = 0.02f;
            Vector3 n = (Surface(s + d, t) - Surface(s - d, t)).Cross(Surface(s, t + d) - Surface(s, t - d)).Normalized();
            return n.Dot(shell.Normal(Out(s, t))) < 0 ? -n : n;
        }
        // Medidas da placa, para a folga e a borda terem largura constante.
        float Width(float t) => shell.At(Out(0, t)).DistanceTo(shell.At(Out(0.5f, t))) + shell.At(Out(0.5f, t)).DistanceTo(shell.At(Out(1, t)));
        float Height(float s) => shell.At(Out(s, 0)).DistanceTo(shell.At(Out(s, 0.5f))) + shell.At(Out(s, 0.5f)).DistanceTo(shell.At(Out(s, 1)));
        Point At(float s, float t, float inset, float height)
        {
            float ds = Mathf.Min(0.45f, inset / Width(t)), dt = Mathf.Min(0.45f, inset / Height(s));
            float x = Mathf.Lerp(ds, 1 - ds, s), y = Mathf.Lerp(dt, 1 - dt, t);
            Vector3 n = Normal(x, y);
            float depth = Mathf.Min(Width(0.5f), Height(0.5f)) / 2;
            float edge = Mathf.Min(Mathf.Min(s, 1 - s) * Width(t), Mathf.Min(t, 1 - t) * Height(s));
            return new(Surface(x, y) + n * height, n, new(edge, depth));
        }

        for (int i = 0; i < cells; i++)
            for (int j = 0; j < cells; j++)
                Quad(paint, 0, Top(i, j), Top(i + 1, j), Top(i, j + 1), Top(i + 1, j + 1));
        for (int i = 0; i < cells; i++)
        {
            Border(i, 0, i + 1, 0);
            Border(i, cells, i + 1, cells);
            Border(0, i, 0, i + 1);
            Border(cells, i, cells, i + 1);
        }
        return this;

        Point Top(int i, int j) => At(i / (float)cells, j / (float)cells, gap + bevel, lift);
        void Border(int i0, int j0, int i1, int j1)
        {
            Point a = Top(i0, j0), b = Top(i1, j1);
            Point Low(int i, int j, float height) => At(i / (float)cells, j / (float)cells, gap, height);
            Point c = Low(i0, j0, lift - bevel), d = Low(i1, j1, lift - bevel);
            Vector3 along = (b.P - a.P).Normalized();
            Vector3 side = along.Cross(a.N).Normalized();
            if (side.Dot(c.P - a.P) < 0) side = -side;
            (c, d) = (c with { N = side }, d with { N = side });
            Quad(paint, 1, a, b, c, d);
            Quad(paint, 0, c, d, Low(i0, j0, lift - thickness) with { N = side }, Low(i1, j1, lift - thickness) with { N = side });
        }
    }

    /// <summary>A casca inteira, sem divisões; o miolo que aparece nas frestas.</summary>
    public HullBuilder Core(Paint paint, Shell shell, float lift)
    {
        const int around = 28, up = 14;
        for (int i = 0; i < around; i++)
            for (int j = 0; j < up; j++)
                Quad(paint, 0, At(i, j), At(i + 1, j), At(i, j + 1), At(i + 1, j + 1));
        return this;

        Point At(int i, int j)
        {
            Vector3 dir = Shell.Look(360f * (i % around) / around, 180f * j / up - 90);
            return new(shell.At(dir) + shell.Normal(dir) * lift, shell.Normal(dir));
        }
    }

    /// <summary>Forma entre a elipse e a caixa, que serve de molde para as placas.</summary>
    public readonly record struct Shell(Vector3 Center, Vector3 Radii, float Squareness)
    {
        /// <summary>Direção a partir da frente (-Z): giro para +X e elevação, em graus.</summary>
        public static Vector3 Look(float yaw, float pitch)
        {
            var (sinY, cosY) = MathF.SinCos(Mathf.DegToRad(yaw));
            var (sinP, cosP) = MathF.SinCos(Mathf.DegToRad(pitch));
            return new(sinY * cosP, sinP, -cosY * cosP);
        }

        /// <summary>Direção para a posição ao longo do corpo (-1 frente, 1 verso) e o giro a partir do teto, em graus.</summary>
        public Vector3 Station(float roll, float along)
        {
            var (sin, cos) = MathF.SinCos(Mathf.DegToRad(roll));
            float r = Mathf.Sqrt(1 - along * along);
            return new Vector3(sin * r, cos * r, along) * Radii;
        }

        public Vector3 At(Vector3 dir)
        {
            Vector3 q = (dir / Radii).Abs();
            return Center + dir / Mathf.Pow(Pow(q.X, Squareness) + Pow(q.Y, Squareness) + Pow(q.Z, Squareness), 1 / Squareness);
        }

        public Vector3 Normal(Vector3 dir)
        {
            Vector3 p = (At(dir) - Center) / Radii;
            float k = Squareness - 1;
            return (new Vector3(Mathf.Sign(p.X) * Pow(Mathf.Abs(p.X), k), Mathf.Sign(p.Y) * Pow(Mathf.Abs(p.Y), k),
                Mathf.Sign(p.Z) * Pow(Mathf.Abs(p.Z), k)) / Radii).Normalized();
        }

        private static float Pow(float x, float y) => Mathf.Pow(x, y);
    }

    private static Vector3 Average(IEnumerable<Vector3> points)
    {
        var (sum, count) = (Vector3.Zero, 0);
        foreach (var p in points) (sum, count) = (sum + p, count + 1);
        return sum / count;
    }

    /// <summary>Uma direção qualquer perpendicular a n.</summary>
    private static Vector3 Side(Vector3 n) => (Mathf.Abs(n.Y) > 0.9f ? Vector3.Right : Vector3.Up.Cross(n)).Slide(n).Normalized();

    /// <summary>Quanto a quina entre duas faces perde a tinta; quinas abertas quase não gastam.</summary>
    private static float Wear(Vector3 a, Vector3 b) => Mathf.SmoothStep(0.25f, 0.7f, a.AngleTo(b));

    /// <summary>Encolhe o contorno, em sentido anti-horário visto de n, sem deixar nenhum lado inverter.</summary>
    private static Vector3[] Inset(Vector3[] ring, Vector3 n, float width)
    {
        int count = ring.Length;
        Vector3 Inward(int i) => n.Cross(ring[(i + 1) % count] - ring[i]).Normalized();
        Vector3[] shift = [.. Enumerable.Range(0, count).Select(i =>
        {
            Vector3 a = Inward((i + count - 1) % count), b = Inward(i);
            return (a + b) / Mathf.Max(0.15f, 1 + a.Dot(b));
        })];
        for (int i = 0; i < count; i++)
        {
            Vector3 side = ring[(i + 1) % count] - ring[i];
            float shrink = (shift[i] - shift[(i + 1) % count]).Dot(side.Normalized());
            if (shrink > 0) width = Mathf.Min(width, side.Length() * 0.4f / shrink);
        }
        return [.. ring.Select((p, i) => p + shift[i] * width)];
    }

    private void Fan(Paint paint, Vector3 n, Vector3[] ring)
    {
        Vector3 middle = Average(ring);
        for (int i = 0; i < ring.Length; i++)
        {
            Vector3 a = ring[i], b = ring[(i + 1) % ring.Length];
            float depth = (middle - a).Cross((b - a).Normalized()).Length();
            Triangle(paint, 0, new(middle, n, new(depth, depth)), new(a, n, new(0, depth)), new(b, n, new(0, depth)));
        }
    }

    /// <summary>Quadrado a-b em cima de c-d.</summary>
    private void Quad(Paint paint, float wear, Point a, Point b, Point c, Point d)
    {
        // A tira entre faces guarda os pontos no sentido oposto.
        if (a.P.DistanceSquaredTo(c.P) + b.P.DistanceSquaredTo(d.P) > a.P.DistanceSquaredTo(d.P) + b.P.DistanceSquaredTo(c.P)) (c, d) = (d, c);
        Triangle(paint, wear, a, b, c);
        Triangle(paint, wear, b, d, c);
    }

    private void Triangle(Paint paint, float wear, Point a, Point b, Point c)
    {
        Vector3 cross = (b.P - a.P).Cross(c.P - a.P);
        if (cross.LengthSquared() < 1e-14f) return;
        // Sentido horário visto de fora, como o Godot espera.
        if (cross.Dot(a.N + b.N + c.N) > 0) (b, c) = (c, b);
        Vector3 face = cross.Abs();
        // r: pintura do time, g: luz, b: quina gasta, a: claridade do metal.
        var color = new Color(paint == Paint.Accent ? 1 : 0, paint switch { Paint.Glow => 1, Paint.Ember => 0.25f, _ => 0 }, wear,
            paint switch { Paint.Metal => 0.15f, Paint.Steel => 0.85f, _ => 0.36f });
        foreach (var p in (ReadOnlySpan<Point>)[a, b, c])
        {
            // Textura projetada pelo lado mais próximo, em metros.
            bool top = face.Y >= face.X && face.Y >= face.Z, side = !top && face.X >= face.Z;
            Vector3 u = (side ? Vector3.Back : Vector3.Right).Slide(p.N).Normalized();
            _vertices.Add(p.P);
            _normals.Add(p.N);
            _tangents.AddRange([u.X, u.Y, u.Z, 1]);
            _uvs.Add(top ? new(p.P.X, p.P.Z) : side ? new(p.P.Z, -p.P.Y) : new(p.P.X, -p.P.Y));
            _edges.Add(p.Edge);
            _colors.Add(color);
        }
    }

    /// <summary>Fecha a malha com a origem no ponto onde a peça gira.</summary>
    public ArrayMesh Build(Vector3 pivot = default)
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = _vertices.Select(v => v - pivot).ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
        arrays[(int)Mesh.ArrayType.Tangent] = _tangents.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = _uvs.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV2] = _edges.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = _colors.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
