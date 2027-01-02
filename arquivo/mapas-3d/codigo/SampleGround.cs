using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>
/// Cenário da amostra: a área em volta da base. Cada peça marca o chão onde encosta (sujeira, mato, queimado), o chão sobe
/// no pé dela, e ela recebe de volta a cor do chão. Tudo tem função visível: base, estrada iluminada, muralha com portão, campo de luta e ninho.
/// </summary>
public partial class SampleGround : Node3D
{
    private float Half = 100;
    private int Cells = 400, Pixels = 1024;
    private const string Models = "res://assets/cenario/deserto/";
    private Vector2 Plaza = new(-24, -6);
    private readonly Vector2 Road = new(0.966f, 0.259f);

    private readonly SampleMap _map;
    private readonly TeamLook _look;
    private readonly Random _random = new(12);
    private readonly FastNoiseLite _bumps = new() { Seed = 5, Frequency = 0.05f, FractalOctaves = 4 }, _fine = new() { Seed = 8, Frequency = 0.35f, FractalOctaves = 2 };
    private byte[] _marks = [];
    /// <summary>Os conjuntos de rochas: os do arquivo ou, no mapa das rotas, os da beira dos caminhos.</summary>
    private float[][] _rocks = [];
    private readonly Dictionary<(Mesh, Material), List<(Transform3D At, float Shade)>> _pieces = [];
    private readonly Dictionary<string, ShaderMaterial> _scans = [];
    private NoiseTexture2D _noise = null!;
    private ImageTexture _heights = null!, _marked = null!;

    public SampleGround(SampleMap map, TeamLook look) => (_map, _look) = (map, look);

    private float Range(float min, float max) => min + (max - min) * _random.NextSingle();
    private T Pick<T>(IReadOnlyList<T> list) => list[_random.Next(list.Count)];
    private static Vector2 At(float[] p) => new(p[0], p[1]);

    public override void _Ready()
    {
        _noise = new NoiseTexture2D
        {
            Width = 512, Height = 512, Seamless = true, GenerateMipmaps = true, Normalize = true,
            Noise = new FastNoiseLite { Seed = 3, Frequency = 0.012f, FractalOctaves = 5 },
        };
        _rocks = _land == null ? _map.Rocks : LandRocks();
        _marks = new byte[Pixels * Pixels * 4];
        PaintMarks();
        if (_land == null) BuildGround();
        else BuildLand();
        foreach (float[] rock in _rocks) BuildCluster(At(rock), rock[2]);
        if (_land == null) BuildRidge();
        ScatterRubble();
        if (_land == null) BuildGrass();
        else LandGrass();
        BuildTrees();
        Flush();
        BuildBase();
        BuildWalls();
        BuildCables();
        BuildLights();
        BuildNest();
        if (_land != null)
        {
            BuildLandmarks();
            BuildDetails();
            Flush();
        }
        if (_land == null) BuildAir();
        else BuildLandAir();
    }

    // ---- O que cada peça deixa no chão ----

    private enum Mark { Contact, Trail, Grass, Burnt }

    /// <summary>Pinta em volta de um ponto; <paramref name="distance"/> é negativa dentro da peça.</summary>
    private void Stamp(Mark mark, Vector2 center, float reach, float fade, float strength, Func<Vector2, float> distance)
    {
        int Pixel(float v) => Mathf.Clamp((int)((v / (Half * 2) + 0.5f) * Pixels), 0, Pixels - 1);
        int left = Pixel(center.X - reach), right = Pixel(center.X + reach), top = Pixel(center.Y - reach), bottom = Pixel(center.Y + reach);
        void Row(int y)
        {
            for (int x = left; x <= right; x++)
            {
                var p = new Vector2((x + 0.5f) / Pixels - 0.5f, (y + 0.5f) / Pixels - 0.5f) * Half * 2;
                float d = distance(p) + _bumps.GetNoise2D(p.X * 4, p.Y * 4) * fade * 0.9f;
                float value = strength * (1 - Mathf.SmoothStep(0, fade, d));
                ref byte old = ref _marks[(y * Pixels + x) * 4 + (int)mark];
                old = Math.Max(old, (byte)(Mathf.Clamp(value, 0, 1) * 255));
            }
        }
        // No território são milhões de pontos: uma fileira por núcleo, senão a abertura do mapa leva dez segundos a mais.
        if (bottom - top < 24) for (int y = top; y <= bottom; y++) Row(y);
        else System.Threading.Tasks.Parallel.For(top, bottom + 1, Row);
    }

    private static float Box(Vector2 p, Vector2 center, Vector2 half)
    {
        Vector2 d = (p - center).Abs() - half;
        return d.Max(Vector2.Zero).Length() + Mathf.Min(0, Mathf.Max(d.X, d.Y));
    }

    private static float Segment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        return p.DistanceTo(a + ab * Mathf.Clamp((p - a).Dot(ab) / ab.LengthSquared(), 0, 1));
    }

    private static Vector2 HalfOf(SampleMap.Building b) => Vector2.One * (b.Size / 2);

    private void PaintMarks()
    {
        foreach (float[] r in _rocks)
        {
            Vector2 at = At(r);
            float radius = r[2];
            Stamp(Mark.Contact, at, radius + 5, 3.4f, 0.95f, p => p.DistanceTo(at) - radius);
            Stamp(Mark.Grass, at, radius + 11, 8, 1, p => p.DistanceTo(at) - radius);
        }
        foreach (var b in _map.Buildings)
        {
            Vector2 at = At(b.At), half = HalfOf(b);
            float size = half.X, skirt = 1.6f + size * 0.22f;
            Stamp(Mark.Contact, at, size + skirt + 3, skirt, 1, p => Box(p, at, half));
            Stamp(Mark.Grass, at, size + 6, 3, 0.55f, p => Box(p, at, half) - 1);
            // Quem entra e sai pela frente abre uma trilha até a estrada.
            Vector2 door = at + At(b.Facing) * (size + 1), join = Plaza + Road * Mathf.Max(22, (door - Plaza).Dot(Road) + 5);
            if (b.Id is not "core") Stamp(Mark.Trail, (door + join) / 2, door.DistanceTo(join) / 2 + 6, 3, 0.8f, p => Segment(p, door, join) - 0.8f);
        }
        if (_land == null)
        {
        // A estrada e a clareira, pisadas por todo mundo.
        Vector2 from = Plaza + Road * 14, to = Plaza + Road * 95;
        Stamp(Mark.Trail, (from + to) / 2, 50, 4.5f, 0.75f, p => Segment(p, from, to) - 2);
        Vector2 clearing = new(19, 5);
        Stamp(Mark.Trail, clearing, 24, 11, 0.6f, p => p.DistanceTo(clearing) - 8);
        }
        else PaintLand();
        foreach (float[] c in _map.Craters)
        {
            Vector2 at = At(c);
            float radius = c[2];
            // Fundo escuro, borda clara de terra revirada e riscos do que voou para fora.
            Stamp(Mark.Burnt, at, radius * 1.4f, radius * 0.5f, 0.9f, p => p.DistanceTo(at) - radius * 0.35f);
            Stamp(Mark.Trail, at, radius * 2.2f + 2, radius * 0.35f, 1, p => Mathf.Abs(p.DistanceTo(at) - radius * 1.12f) - radius * 0.16f);
            for (int i = 0; i < 9; i++)
            {
                Vector2 way = Vector2.FromAngle((i + Range(-0.3f, 0.3f)) * Mathf.Tau / 9), start = at + way * radius * 1.1f, end = at + way * radius * Range(1.6f, 2.5f);
                Stamp(Mark.Burnt, at, radius * 2.6f + 1, 0.55f, 0.45f, p => Segment(p, start, end) - 0.1f);
            }
        }
        foreach (float[] w in _map.Walls)
        {
            Vector2 at = At(w);
            Stamp(Mark.Contact, at, 4, 1.5f, 0.9f, p => Box(p, at, Vector2.One));
        }
        foreach (float[] n in _map.Nest)
        {
            Vector2 at = At(n);
            Stamp(Mark.Contact, at, n[2] + 5, 3.5f, 0.9f, p => p.DistanceTo(at) - n[2]);
        }
        foreach (float[] tree in _map.Trees)
        {
            Vector2 at = At(tree);
            Stamp(Mark.Contact, at, 4, 1.8f, 0.7f, p => p.DistanceTo(at) - 0.5f);
            Stamp(Mark.Grass, at, 8, 5, 0.9f, p => p.DistanceTo(at) - 1);
        }
        // Marcas de tiro, só do lado de fora da muralha, onde se luta.
        for (int i = 0; _land == null && i < 7; i++)
        {
            Vector2 at = new(Range(20, 44), Range(-8, 22));
            float radius = Range(0.3f, 1);
            Stamp(Mark.Burnt, at, 5, Range(1, 2.4f), Range(0.35f, 0.7f), p => p.DistanceTo(at) - radius);
        }
        foreach (float[] l in _map.Lamps)
        {
            Vector2 at = At(l);
            Stamp(Mark.Contact, at, 3, 1.1f, 0.8f, p => p.DistanceTo(at) - 0.4f);
        }

        var bytes = _marks;
        var image = Image.CreateFromData(Pixels, Pixels, false, Image.Format.Rgba8, bytes);
        image.GenerateMipmaps();
        _marked = ImageTexture.CreateFromImage(image);
    }

    private float Marked(Mark mark, Vector2 p)
    {
        int x = Mathf.Clamp((int)((p.X / (Half * 2) + 0.5f) * Pixels), 0, Pixels - 1), y = Mathf.Clamp((int)((p.Y / (Half * 2) + 0.5f) * Pixels), 0, Pixels - 1);
        return _marks[(y * Pixels + x) * 4 + (int)mark] / 255f;
    }

    // ---- Relevo ----

    /// <summary>Plano onde se anda; sobe no pé de cada peça e nas encostas da borda.</summary>
    public float HeightAt(float x, float z)
    {
        var p = new Vector2(x, z);
        float bump = _bumps.GetNoise2D(x, z), fine = _fine.GetNoise2D(x, z);
        float height = -0.05f + fine * 0.05f;
        float edge = _land == null ? (p / new Vector2(_map.HalfX + 3, _map.HalfY)).Length() : 0;
        height += Mathf.SmoothStep(0.98f, 1.5f, edge + bump * 0.1f) * (11 + bump * 9);
        if (_land != null) height += Rise(p, bump);
        foreach (float[] r in _land == null ? _rocks : [])
        {
            float d = p.DistanceTo(At(r)) / r[2];
            if (d < 1.25f) height += (1 - Mathf.SmoothStep(0.45f, 1.25f, d + bump * 0.25f)) * r[2] * 0.2f;
        }
        foreach (var b in _map.Buildings)
        {
            // Terra que o vento encostou na laje: cobre a borda reta em alguns pontos.
            float d = Box(p, At(b.At), HalfOf(b));
            if (d is > -1.2f and < 3) height += (1 - Mathf.SmoothStep(0, 2.6f, d + bump * 0.8f)) * (0.24f + Mathf.Max(0, bump + 0.2f) * 1.5f) * Mathf.SmoothStep(-1.2f, -0.2f, d);
        }
        foreach (float[] c in _map.Craters)
        {
            float d = p.DistanceTo(At(c)) / c[2] + fine * 0.12f;
            if (d < 1.6f) height += d < 1 ? (d * d - 1) * c[2] * 0.36f + c[2] * 0.2f : c[2] * 0.2f * (1 - Mathf.SmoothStep(1, 1.6f, d));
        }
        return height;
    }

    private static Texture2D Texture(string name) => GD.Load<Texture2D>($"res://assets/texturas/{name}.jpg");

    private ShaderMaterial Shaded(string shader)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>($"res://game/mapa/{shader}.gdshader") };
        material.SetShaderParameter("noise", _noise);
        material.SetShaderParameter("heights", _heights);
        material.SetShaderParameter("marks", _marked);
        material.SetShaderParameter("half_size", Half);
        if (_land != null)
        {
            // Sem penumbra no meio do mapa: aqui o palco é o vale inteiro.
            LandShading(material);
        }
        return material;
    }

    private void BuildGround()
    {
        int row = Cells + 1;
        var vertices = new Vector3[row * row];
        System.Threading.Tasks.Parallel.For(0, row, i =>
        {
            for (int j = 0; j < row; j++)
            {
                float x = (j / (float)Cells * 2 - 1) * Half, z = (i / (float)Cells * 2 - 1) * Half;
                vertices[i * row + j] = new Vector3(x, HeightAt(x, z), z);
            }
        });
        var normals = new Vector3[row * row];
        var heights = new byte[row * row * 4];
        for (int i = 0; i < row; i++)
            for (int j = 0; j < row; j++)
            {
                Vector3 across = vertices[i * row + Math.Min(j + 1, Cells)] - vertices[i * row + Math.Max(j - 1, 0)];
                Vector3 along = vertices[Math.Min(i + 1, Cells) * row + j] - vertices[Math.Max(i - 1, 0) * row + j];
                normals[i * row + j] = along.Cross(across).Normalized();
                BitConverter.TryWriteBytes(heights.AsSpan((i * row + j) * 4), vertices[i * row + j].Y);
            }
        _heights = ImageTexture.CreateFromImage(Image.CreateFromData(row, row, false, Image.Format.Rf, heights));
        var indices = new int[Cells * Cells * 6];
        int next = 0;
        for (int i = 0; i < Cells; i++)
            for (int j = 0; j < Cells; j++)
            {
                int a = i * row + j, b = a + 1, c = a + row, d = c + 1;
                foreach (int index in (ReadOnlySpan<int>)[a, b, c, b, d, c]) indices[next++] = index;
            }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.Index] = indices;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = GroundMaterial() });
    }

    private ShaderMaterial GroundMaterial()
    {
        var material = Shaded("amostra_chao");
        foreach (var (name, file) in ((string, string)[])[("soil", "gravelly_sand"), ("stone", "large_sandstone_blocks")])
        {
            material.SetShaderParameter($"{name}_map", Texture($"{file}_diffuse"));
            material.SetShaderParameter($"{name}_normal", Texture($"{file}_nor_gl"));
        }
        // A pedra lisa das placas: o desenho das juntas é do shader.
        material.SetShaderParameter("stone_map", Texture("rock_boulder_dry_diffuse"));
        material.SetShaderParameter("stone_normal", Texture("rock_boulder_dry_nor_gl"));
        material.SetShaderParameter("rock_map", Texture("rock_face_03_diffuse"));
        material.SetShaderParameter("plaza", Plaza);
        material.SetShaderParameter("road", Road);
        if (_land != null) Pave(material);
        return material;
    }

    // ---- Peças ----

    private static Mesh Model(string name) => GD.Load<Mesh>($"{Models}{name}.res");

    private ShaderMaterial Scan(string name, float soil = 0.7f, float rooted = 1.5f, string tint = "")
    {
        string key = $"{name}:{soil}:{rooted}:{tint}";
        if (_scans.TryGetValue(key, out var found)) return found;
        var material = Shaded("amostra_peca");
        material.SetShaderParameter("albedo_map", GD.Load<Texture2D>($"{Models}{name}_diff_1k.jpg"));
        material.SetShaderParameter("normal_map", GD.Load<Texture2D>($"{Models}{name}_nor_gl_1k.jpg"));
        material.SetShaderParameter("arm_map", GD.Load<Texture2D>($"{Models}{name}_arm_1k.jpg"));
        if (ResourceLoader.Exists($"{Models}{name}_alpha_1k.png")) material.SetShaderParameter("alpha_map", GD.Load<Texture2D>($"{Models}{name}_alpha_1k.png"));
        material.SetShaderParameter("soil_on_top", soil);
        material.SetShaderParameter("rooted", rooted);
        if (tint != "")
        {
            Color c = new Color(tint).SrgbToLinear();
            material.SetShaderParameter("tint", new Vector3(c.R, c.G, c.B));
        }
        return _scans[key] = material;
    }

    /// <summary>Assenta uma cópia no chão, com a largura pedida em metros e parte dela enterrada.</summary>
    private void Set(Mesh mesh, Material material, Vector2 at, float width, float sunk, float tilt = 0.12f, float tall = 1, float shade = 1, float? yaw = null)
    {
        Aabb box = mesh.GetAabb();
        float scale = width / Mathf.Max(box.Size.X, box.Size.Z);
        var basis = new Basis(Vector3.Up, yaw ?? Range(0, Mathf.Tau)) * new Basis(Vector3.Right, Range(-tilt, tilt)) * new Basis(Vector3.Back, Range(-tilt, tilt))
            * Basis.FromScale(new Vector3(1, tall, 1) * scale);
        Vector3 foot = box.GetCenter() with { Y = box.Position.Y + box.Size.Y * sunk };
        if (!_pieces.TryGetValue((mesh, material), out var list)) _pieces[(mesh, material)] = list = [];
        list.Add((new Transform3D(basis, new Vector3(at.X, HeightAt(at.X, at.Y), at.Y) - basis * foot), shade));
    }

    private void Flush()
    {
        foreach (var (mesh, material, copies) in _pieces.SelectMany(piece => piece.Value
            .GroupBy(c => new Vector2I(Mathf.FloorToInt(c.At.Origin.X / 80), Mathf.FloorToInt(c.At.Origin.Z / 80)))
            .Select(region => (piece.Key.Item1, piece.Key.Item2, region.ToList()))))
        {
            var middle = copies.Aggregate(Vector3.Zero, (sum, c) => sum + c.At.Origin) / copies.Count;
            var multi = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = mesh, InstanceCount = copies.Count };
            for (int i = 0; i < copies.Count; i++)
            {
                multi.SetInstanceTransform(i, copies[i].At.Translated(-middle));
                multi.SetInstanceColor(i, new Color(copies[i].Shade, 1, 1));
            }
            AddChild(new MultiMeshInstance3D { Multimesh = multi, MaterialOverride = material, Position = middle, VisibilityRangeEnd = FadeAt(mesh, copies[0].At) });
        }
        _pieces.Clear();
    }

    private bool Blocked(Vector2 p, float margin) =>
        _map.Buildings.Any(b => Box(p, At(b.At), HalfOf(b)) < margin) || _map.Walls.Any(w => Box(p, At(w), Vector2.One) < margin) || _map.Craters.Concat(_map.Nest).Any(c => p.DistanceTo(At(c)) < c[2] + margin);

    /// <summary>Um conjunto de rochas: uma dominante, companheiras encostadas nela e o que se soltou, cada vez menor e mais raro para fora.</summary>
    private void BuildCluster(Vector2 at, float radius)
    {
        string[] kinds = ["namaqualand_boulder_02", "namaqualand_boulder_03", "namaqualand_boulder_05"];
        string kind = Pick(kinds);
        float shade = Range(0.85f, 1.1f), lean = Range(0, Mathf.Tau), rooted = 0.6f + radius * 0.16f;
        // Bem enterrada: pedra que aflora do chão, não equilibrada em cima dele.
        Set(Model(kind), Scan(kind, 0.75f, rooted), at, radius * 2, 0.34f, 0.08f, Range(0.95f, 1.2f), shade);
        for (int i = 0; i < 4; i++)
        {
            // As companheiras ficam de um lado só: um monte com direção, não um círculo.
            var side = at + Vector2.FromAngle(lean + Range(-1.1f, 1.1f)) * radius * Range(0.5f, 0.85f);
            string other = Pick(kinds);
            Set(Model(other), Scan(other, 0.75f, rooted), side, radius * Range(0.55f, 0.95f), 0.36f, 0.2f, 1, shade * Range(0.88f, 1.08f));
        }
        Mesh[] medium = [Model("namaqualand_rocks_01_a"), Model("namaqualand_rocks_01_b")];
        Mesh[] little = [.. "abcd".Select(c => Model($"namaqualand_rocks_02_{c}"))];
        for (int i = 0; i < radius * (_land == null ? 5 : 2); i++)
        {
            float away = 0.82f + 0.75f * Mathf.Pow(_random.NextSingle(), 2.2f);
            var spot = at + Vector2.FromAngle(lean + Range(-2.3f, 2.3f)) * radius * away;
            if (Blocked(spot, 0.5f)) continue;
            float size = Range(0.35f, 1.5f) * (1.75f - away);
            if (size > 0.8f) Set(Pick(medium), Scan("namaqualand_boulders_01", 0.6f, 0.5f), spot, size * 1.4f, 0.25f, 0.4f, 1, shade);
            else Set(Pick(little), Scan("namaqualand_rocks_01", 0.4f, 0.25f), spot, size, 0.2f, 0.4f, 1, shade * 0.95f);
        }
    }

    /// <summary>Fundo: as mesmas rochas, maiores, subindo as encostas da borda.</summary>
    private void BuildRidge()
    {
        string[] kinds = ["namaqualand_boulder_02", "namaqualand_boulder_03", "namaqualand_boulder_05"];
        int count = 90;
        for (int i = 0; i < count; i++)
        {
            float angle = Mathf.Tau * (i + Range(0, 1)) / count, out_ = Range(1.14f, 1.42f);
            Vector2 at = new Vector2(Mathf.Cos(angle) * (_map.HalfX + 3), Mathf.Sin(angle) * _map.HalfY) * out_;
            string kind = Pick(kinds);
            Set(Model(kind), Scan(kind, 0.75f, 2.4f), at, Range(8, 17), 0.22f, 0.2f, Range(0.9f, 1.4f), Range(0.7f, 0.95f));
        }
    }

    /// <summary>Entulho só onde faz sentido: na beira das crateras, no pé das construções e nas bordas do piso.</summary>
    private void ScatterRubble()
    {
        Mesh[] little = [.. "abcd".Select(c => Model($"namaqualand_rocks_02_{c}"))];
        var stone = Scan("namaqualand_rocks_01", 0.35f, 0.2f);
        foreach (float[] c in _map.Craters)
            for (int i = 0; i < 26; i++)
                Set(Pick(little), stone, At(c) + Vector2.FromAngle(Range(0, Mathf.Tau)) * c[2] * Range(0.85f, 1.7f), Range(0.18f, 0.7f), 0.2f, 0.5f, 1, Range(0.5f, 0.85f));
        foreach (var b in _map.Buildings)
        {
            Vector2 half = HalfOf(b);
            for (int i = 0; i < half.X * 5; i++)
            {
                Vector2 way = Vector2.FromAngle(Range(0, Mathf.Tau));
                float reach = 1 / Mathf.Max(Mathf.Abs(way.X) / half.X, Mathf.Abs(way.Y) / half.Y);
                Set(Pick(little), stone, At(b.At) + way * (reach + Mathf.Pow(_random.NextSingle(), 2) * 2.4f), Range(0.15f, 0.55f), 0.3f, 0.5f, 1, Range(0.7f, 1));
            }
        }
        for (int i = 0; i < 150; i++)
        {
            Vector2 at = Plaza + Vector2.FromAngle(Range(0, Mathf.Tau)) * (29 + Range(-3, 4));
            if (Mathf.Abs(at.X) < _map.HalfX && Mathf.Abs(at.Y) < _map.HalfY - 4 && !Blocked(at, 0.6f) && Marked(Mark.Trail, at) < 0.4f)
                Set(Pick(little), stone, at, Range(0.2f, 0.75f), 0.3f, 0.4f, 0.7f, Range(0.8f, 1.05f));
        }
    }

    /// <summary>Capim em moitas onde a pintura diz que há mato, nunca na trilha nem na clareira.</summary>
    private void BuildGrass()
    {
        Mesh[] tufts = [Tuft(), Tuft(), Tuft()];
        var material = Shaded("amostra_capim");
        for (int i = 0; i < 5200; i++)
        {
            var center = new Vector2(Range(-Half, Half) * 0.85f, Range(-Half, Half) * 0.6f);
            float wanted = Marked(Mark.Grass, center) * (0.5f + _bumps.GetNoise2D(center.X * 1.6f + 90, center.Y * 1.6f)) * 1.4f;
            if (_random.NextSingle() > wanted) continue;
            for (int j = _random.Next(3, 9); j > 0; j--)
            {
                var at = center + Vector2.FromAngle(Range(0, Mathf.Tau)) * Range(0, 1.3f);
                if (Marked(Mark.Trail, at) > 0.35f || Marked(Mark.Burnt, at) > 0.2f || Blocked(at, 0.15f)) continue;
                Set(Pick(tufts), material, at, Range(0.5f, 1.15f), 0, 0.1f, Range(0.8f, 1.3f), Range(0, 1));
            }
        }
    }

    private Mesh Tuft()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i < 18; i++)
        {
            float a = Range(0, Mathf.Tau), lean = Range(0.15f, 0.6f), tall = Range(0.4f, 0.9f);
            Vector3 outward = new(Mathf.Cos(a), 0, Mathf.Sin(a)), wide = new Vector3(-outward.Z, 0, outward.X) * 0.028f, root = outward * Range(0, 0.18f);
            Vector3 middle = root + outward * lean * 0.4f * tall + Vector3.Up * tall * 0.6f, tip = root + outward * lean * 1.3f * tall + Vector3.Up * tall * 0.9f;
            foreach (var (p, v) in ((Vector3, float)[])[(root - wide, 0), (root + wide, 0), (middle + wide, 0.6f), (root - wide, 0), (middle + wide, 0.6f), (middle - wide, 0.6f), (middle - wide, 0.6f), (middle + wide, 0.6f), (tip, 1)])
            {
                st.SetNormal(Vector3.Up);
                st.SetUV(new Vector2(0, v));
                st.AddVertex(p);
            }
        }
        return st.Commit();
    }

    /// <summary>Palmeiras em grupos de duas ou três, junto das rochas, e arbustos no pé delas.</summary>
    private void BuildTrees()
    {
        Mesh palm = Model("quiver_tree_02");
        Vector3 box = palm.GetAabb().Size;
        var bark = Scan("quiver_tree_02", 0, 0.5f, "8a8a5c");
        bark.SetShaderParameter("own_color", 0.8f);
        foreach (float[] tree in _map.Trees) Set(palm, bark, At(tree), tree[2] * Mathf.Max(box.X, box.Z) / box.Y, 0.03f, 0.07f);
        for (int i = 0; i < (_land == null ? 60 : 900); i++)
        {
            float[] near = Pick(i % 2 == 0 ? _rocks : _map.Trees);
            var at = At(near) + Vector2.FromAngle(Range(0, Mathf.Tau)) * ((i % 2 == 0 ? near[2] : 1) + Range(0.3f, 2.2f));
            if (Blocked(at, 1) || Marked(Mark.Trail, at) > 0.3f) continue;
            Set(Model($"wild_rooibos_bush_{Pick("abcd".ToCharArray())}"), Scan("wild_rooibos_bush", 0, 0.5f, "7d7048"), at, Range(1.2f, 2.2f), 0.02f, 0.1f);
        }
    }

    /// <summary>A muralha do jogo fecha a frente da base; a estrada passa pelo portão, no meio.</summary>
    /// <summary>Os prédios da base: só cenário.</summary>
    private void BuildBase()
    {
        foreach (var b in _map.Buildings)
        {
            var model = StructureModels.Get(b.Id, b.Size);
            var facing = At(b.Facing);
            float yaw = Motion.Yaw(new Vector3(facing.X, 0, facing.Y));
            var holder = new Node3D { Position = On(At(b.At), 0) with { Y = 0 }, Scale = Vector3.One * model.Scale };
            AddChild(holder);
            var paint = b.Id == "barracks" ? _look.Vorrak : _look.Structure;
            holder.AddChild(new MeshInstance3D { Mesh = model.Body, MaterialOverride = paint, Rotation = new Vector3(0, yaw, 0) });
            if (model.Turret != null)
                holder.AddChild(new MeshInstance3D { Mesh = model.Turret, MaterialOverride = _look.Structure, Position = model.Mount.Rotated(Vector3.Up, yaw), Rotation = new Vector3(0, yaw, 0) });
        }
    }

    private void BuildWalls()
    {
        Mesh wall = StructureModels.Get("wall", 2).Body;
        foreach (float[] w in _map.Walls)
            AddChild(new MeshInstance3D { Mesh = wall, MaterialOverride = _look.Structure, Position = On(At(w), -0.1f), RotationDegrees = new Vector3(0, w.Length > 2 ? w[2] : 90, 0) });
    }

    private Vector3 On(Vector2 p, float lift = 0) => new(p.X, HeightAt(p.X, p.Y) + lift, p.Y);

    /// <summary>Cabos no chão ligam o núcleo ao que usa a energia dele.</summary>
    private void BuildCables()
    {
        var builder = new HullBuilder();
        Vector2 core = At(_map.Buildings[0].At);
        var fed = new List<Vector2>();
        foreach (var end in _map.Buildings.Skip(1).Select(b => At(b.At)).OrderBy(p => p.DistanceTo(core)))
        {
            // Do ponto já ligado mais próximo: um ramal, não um feixe saindo do núcleo.
            Vector2 gate = core + (end - core) * (12.6f / Mathf.Max(Mathf.Abs(end.X - core.X), Mathf.Abs(end.Y - core.Y)));
            Vector2 start = fed.Append(gate).MinBy(p => p.DistanceTo(end)), way = (end - start).Normalized(), side = new(-way.Y, way.X);
            fed.Add(end);
            float bend = Range(-0.1f, 0.1f) * start.DistanceTo(end);
            var path = new Vector3[14];
            for (int i = 0; i < path.Length; i++)
            {
                float t = i / (path.Length - 1f);
                path[i] = On(start.Lerp(end, t) + side * (Mathf.Sin(t * Mathf.Pi) * bend + Mathf.Sin(t * 9 + bend) * 0.5f), 0.02f);
            }
            builder.Cable(HullBuilder.Paint.Metal, 0.09f, path);
        }
        AddChild(new MeshInstance3D { Mesh = builder.Build(), MaterialOverride = _look.Structure });
    }

    // ---- Luz e ar ----

    private void Light(Vector3 at, Color color, float energy, float range) =>
        // No território as luzes longe se apagam, e não acendem a névoa do que ainda não foi visto.
        AddChild(new OmniLight3D { Position = at, LightColor = color, LightEnergy = energy, OmniRange = range, OmniAttenuation = 1.3f, LightSpecular = 0.4f, LightVolumetricFogEnergy = _land == null ? 1.4f : 0, DistanceFadeEnabled = _land != null, DistanceFadeBegin = 260, DistanceFadeLength = 60 });

    /// <summary>A cor de cada lado banha o chão em volta: a do time na base, a ácida onde os Nhar'ek nascem.</summary>
    private void BuildLights()
    {
        Color team = _look.Color.Lightened(0.15f), acid = new("a8e048");
        Vector2 core = At(_map.Buildings[0].At);
        foreach (var (x, z) in ((float, float)[])[(-13.5f, 9), (13.5f, 11), (13.5f, -10), (0, 15)]) Light(On(core + new Vector2(x, z), 2.2f), team, 5, 13);
        foreach (var b in _map.Buildings.Skip(1)) Light(On(At(b.At) + At(b.Facing) * (HalfOf(b).X + 1.2f), 1.8f), b.Id == "barracks" ? new Color("ff5a3a") : team, 3, 9);
        foreach (float[] l in _map.Lamps)
        {
            // Poste de rua: o braço leva a lâmpada para cima da estrada.
            Vector2 at = At(l), foot = _land == null ? Plaza + Road * (at - Plaza).Dot(Road) : OnPath(at), inward = (foot - at).Normalized();
            var post = new HullBuilder();
            post.Rod(HullBuilder.Paint.Armor, Vector3.Zero, Vector3.Up * 0.5f, 0.42f, 0.3f, 8);
            post.Rod(HullBuilder.Paint.Metal, Vector3.Up * 0.4f, Vector3.Up * 4.6f, 0.14f, 0.1f, 8);
            post.Rod(HullBuilder.Paint.Metal, Vector3.Up * 4.5f, new Vector3(0, 4.8f, -1.7f), 0.09f, 0.08f, 8);
            post.Hull(HullBuilder.Paint.Armor, 0.05f, [.. new[] { -0.28f, 0.28f }.SelectMany(x => new[] { -2.5f, -1.4f }.SelectMany(z => new[] { new Vector3(x, 4.72f, z), new Vector3(x * 0.7f, 4.95f, z) }))]);
            post.Hull(HullBuilder.Paint.Glow, 0.02f, [.. new[] { -0.2f, 0.2f }.SelectMany(x => new[] { -2.4f, -1.5f }.SelectMany(z => new[] { new Vector3(x, 4.62f, z), new Vector3(x, 4.74f, z) }))]);
            post.Rod(HullBuilder.Paint.Glow, new Vector3(0, 4.98f, -2.35f), new Vector3(0, 4.98f, -1.55f), 0.13f, 0.13f, 6);
            var stand = new MeshInstance3D { Mesh = post.Build(), MaterialOverride = _look.Structure, Position = On(at, -0.05f), Rotation = new Vector3(0, Mathf.Atan2(-inward.X, -inward.Y), 0) };
            AddChild(stand);
            if (_land != null) _posts.Add((stand, at));
            Light(On(at + inward * 2, 3.8f), team, 11, 10);
        }
        foreach (float[] n in _map.Nest) Light(On(At(n), n[2] * 1.1f), acid, 1.8f, n[2] * 3.2f);
    }

    // ---- Ninho ----

    /// <summary>De onde os Nhar'ek saem: montes com uma boca acesa, cercados de garras de osso, com ovos e raízes que se espalham.</summary>
    private void BuildNest()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        int count = 0;
        foreach (float[] n in _map.Nest)
        {
            Vector2 at = At(n);
            float r = n[2], turn = Range(0, Mathf.Tau);
            // Perfil do monte: pé largo, borda erguida e a boca que desce.
            (float Out, float Up, float Lit)[] profile = [(1.25f, -0.06f, 0), (1, 0.1f, 0), (0.78f, 0.34f, 0), (0.56f, 0.62f, 0), (0.42f, 0.72f, 0), (0.33f, 0.64f, 0.25f), (0.27f, 0.42f, 0.8f), (0.02f, 0.3f, 1)];
            Grid(profile.Length, 84, (i, j) =>
            {
                float a = Mathf.Tau * j / 84, rib = 1 + 0.07f * Mathf.Cos(a * 7 + turn) * Mathf.Min(1, profile[i].Up * 3 + 0.4f);
                Vector2 p = at + Vector2.FromAngle(a) * r * profile[i].Out * rib * (1 + _bumps.GetNoise2D(at.X + Mathf.Cos(a) * 9, at.Y + Mathf.Sin(a) * 9) * 0.25f);
                return (On(p, 0) with { Y = HeightAt(at.X, at.Y) + r * profile[i].Up * rib }, new Color(profile[i].Lit, 0, 0), 0);
            });
            int claws = 5 + (int)r;
            for (int i = 0; i < claws; i++)
            {
                Vector2 way = Vector2.FromAngle(turn + Mathf.Tau * (i + Range(-0.2f, 0.2f)) / claws);
                float tall = r * Range(0.9f, 1.35f);
                Vector3 foot = On(at + way * r * 0.95f, -0.2f), outward = new(way.X, 0, way.Y);
                Tube([foot, foot + outward * r * 0.22f + Vector3.Up * tall * 0.45f, foot + outward * r * 0.1f + Vector3.Up * tall * 0.85f, foot - outward * r * 0.28f + Vector3.Up * tall * 1.08f],
                    r * 0.10f, 0.02f, t => new Color(0, Mathf.SmoothStep(0.15f, 0.8f, t), 0), 0);
            }
            for (int i = 0; i < 9; i++)
            {
                // Ovos em cachos de três, no pé do monte.
                Vector2 way = Vector2.FromAngle(turn + 0.5f + i / 3 * 2.1f + i % 3 * 0.2f);
                float egg = Range(0.32f, 0.55f);
                Vector3 center = On(at + way * r * (1.15f + i % 3 * 0.12f), egg * 0.55f);
                Grid(9, 14, (k, j) =>
                {
                    float down = Mathf.Pi * k / 8, a = Mathf.Tau * j / 14;
                    return (center + new Vector3(Mathf.Sin(down) * Mathf.Cos(a), Mathf.Cos(down) * 1.35f, Mathf.Sin(down) * Mathf.Sin(a)) * egg, new Color(0.35f * Mathf.SmoothStep(0.2f, 1, Mathf.Cos(down) * 0.5f + 0.5f), 0.55f, 0), 0);
                });
            }
            for (int i = 0; i < 6; i++) Root(at + Vector2.FromAngle(turn + i * Mathf.Tau / 6) * r * 0.8f, turn + i * Mathf.Tau / 6, r * Range(2.4f, 4), r * 0.085f, 0);
        }
        st.GenerateNormals();
        AddChild(new MeshInstance3D { Mesh = st.Commit(), MaterialOverride = Shaded("amostra_ninho") });

        // Raiz rente ao chão, que serpenteia, afina e se divide.
        void Root(Vector2 from, float heading, float length, float thick, float start)
        {
            int steps = Math.Max(5, (int)(length / 0.8f));
            var path = new Vector3[steps];
            float step = length / steps;
            for (int i = 0; i < steps; i++)
            {
                path[i] = On(from, 0.02f);
                heading += Range(-0.38f, 0.38f);
                from += Vector2.FromAngle(heading) * step;
                if (i > 2 && i % 5 == 3 && length > 5) Root(from, heading + (_random.Next(2) == 0 ? 0.8f : -0.8f), length * 0.45f, thick * (1 - i / (float)steps) * 0.8f, start + i * step);
            }
            Tube(path, thick, 0.03f, t => new Color(0.42f * t, 0, 0), start);
        }

        void Tube(Vector3[] path, float from, float to, Func<float, Color> paint, float start)
        {
            // Amacia os pontos dados.
            Vector3 Point(float t)
            {
                float at = Mathf.Clamp(t, 0, 1) * (path.Length - 1);
                int i = Math.Min((int)at, path.Length - 2);
                return path[i].CubicInterpolate(path[i + 1], path[Math.Max(i - 1, 0)], path[Math.Min(i + 2, path.Length - 1)], at - i);
            }
            int rings = path.Length * 3;
            float length = Enumerable.Range(1, path.Length - 1).Sum(i => path[i].DistanceTo(path[i - 1]));
            Grid(rings, 8, (i, j) =>
            {
                float t = i / (rings - 1f), a = Mathf.Tau * j / 8;
                Vector3 along = (Point(t + 0.02f) - Point(t - 0.02f)).Normalized(), side = along.Cross(Mathf.Abs(along.Y) > 0.9f ? Vector3.Right : Vector3.Up).Normalized();
                return (Point(t) + (side * Mathf.Cos(a) + side.Cross(along) * Mathf.Sin(a)) * Mathf.Lerp(from, to, t), paint(t), start + t * length);
            });
        }

        // Superfície de anéis fechados, com as normais lisas.
        void Grid(int rings, int sides, Func<int, int, (Vector3 At, Color Paint, float Far)> point)
        {
            for (int i = 0; i < rings; i++)
                for (int j = 0; j < sides; j++)
                {
                    var (at, paint, far) = point(i, j);
                    st.SetColor(paint);
                    st.SetUV(new Vector2(0, far));
                    st.AddVertex(at);
                }
            for (int i = 0; i < rings - 1; i++)
                for (int j = 0; j < sides; j++)
                {
                    int a = count + i * sides + j, b = count + i * sides + (j + 1) % sides, c = a + sides, d = b + sides;
                    foreach (int index in (ReadOnlySpan<int>)[a, b, c, b, d, c]) st.AddIndex(index);
                }
            count += rings * sides;
        }
    }

    private void BuildAir()
    {
        // Névoa rasa que corre pela borda e esconde o fim do cenário, e poeira fina na clareira.
        AddChild(Drift(60, 16, new Vector3(0, 1.4f, -36), new Vector3(75, 0.8f, 9), new Vector2(26, 8), new Color("7b7064"), 0.17f, new Vector3(1, 0, 0.1f), 1));
        AddChild(Drift(50, 16, new Vector3(0, 1.4f, 40), new Vector3(75, 0.8f, 7), new Vector2(24, 7), new Color("7b7064"), 0.13f, new Vector3(1, 0, -0.1f), 1));
        AddChild(Drift(40, 12, new Vector3(0, 0.7f, 2), new Vector3(60, 0.4f, 26), new Vector2(12, 3.5f), new Color("8a7a66"), 0.09f, new Vector3(1, 0.02f, 0.2f), 2.2f));
        AddChild(Drift(26, 10, new Vector3(56, 0.8f, 11), new Vector3(12, 0.4f, 13), new Vector2(9, 4), new Color("7d9a45"), 0.12f, new Vector3(-1, 0.05f, 0), 0.7f));
    }

    private static ImageTexture? _puff;

    private static GpuParticles3D Drift(int amount, float life, Vector3 at, Vector3 spread, Vector2 size, Color color, float alpha, Vector3 way, float speed)
    {
        var fade = new Curve();
        fade.AddPoint(Vector2.Zero);
        fade.AddPoint(new Vector2(0.3f, 1));
        fade.AddPoint(new Vector2(0.65f, 1));
        fade.AddPoint(new Vector2(1, 0));
        return new GpuParticles3D
        {
            Amount = amount, Lifetime = life, Preprocess = life, Position = at, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            VisibilityAabb = new Aabb(-spread - Vector3.One * 30, spread * 2 + Vector3.One * 60),
            ProcessMaterial = new ParticleProcessMaterial
            {
                EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box, EmissionBoxExtents = spread, Direction = way, Spread = 10, Gravity = Vector3.Zero,
                InitialVelocityMin = speed * 0.6f, InitialVelocityMax = speed * 1.2f, ScaleMin = 0.6f, ScaleMax = 1.4f, AlphaCurve = new CurveTexture { Curve = fade },
            },
            DrawPass1 = new QuadMesh
            {
                Size = size,
                Material = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    AlbedoTexture = _puff ??= Puff(), AlbedoColor = color with { A = alpha }, VertexColorUseAsAlbedo = true,
                    BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, ProximityFadeEnabled = true, ProximityFadeDistance = Mathf.Min(4, size.Y * 0.5f),
                },
            },
        };
    }

    private static ImageTexture Puff()
    {
        const int size = 128;
        var noise = new FastNoiseLite { Seed = 77, Frequency = 0.028f, FractalOctaves = 4 };
        var image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float r = new Vector2(x - size / 2f, y - size / 2f).Length() / (size / 2f);
                image.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp((1 - Mathf.SmoothStep(0.15f, 1, r)) * (0.75f + noise.GetNoise2D(x, y) * 1.3f), 0, 1)));
            }
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }
}
