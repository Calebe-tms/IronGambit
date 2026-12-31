using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>
/// A receita da amostra num território inteiro: o chão em blocos, a rocha onde a simulação barra, a base, os ninhos
/// e, por cima, a névoa de guerra. Os marcos dos lugares ficam em SampleGround.Landmarks.cs.
/// </summary>
public partial class SampleGround
{
    private const float Chunk = 95;
    private const int ChunkCells = 64, HeightPixels = 1024;

    private readonly Territory? _land;
    private readonly Territory.Point? _hive;
    private ImageTexture _fog = null!, _biome = null!;

    public SampleGround(Territory land, Territory.Point hive, TeamLook look) : this(Scenery(land, hive), look)
    {
        (_land, _hive) = (land, hive);
        (Half, Pixels, Plaza) = (Territory.Half, 4096, V(land.Base));
        _fog = ImageTexture.CreateFromImage(Image.CreateEmpty(Explore.FogSize, Explore.FogSize, false, Image.Format.L8));
    }

    private static Vector2 V(Vec2 p) => new(p.X, p.Y);
    private static Vec2 S(Vector2 p) => new(p.X, p.Y);

    /// <summary>Escurece o chão e o que nasce dele: preto onde nunca se viu, penumbra onde já se passou.</summary>
    /// <summary>Postes de fora da vista: peças que não escurecem sozinhas na névoa.</summary>
    private readonly List<(Node3D Node, Vector2 At)> _posts = [];

    public void SetFog(IReadOnlyList<byte> fog)
    {
        var bytes = new byte[fog.Count];
        for (int i = 0; i < bytes.Length; i++) bytes[i] = fog[i] switch { Explore.Unseen => 0, Explore.Explored => 105, _ => 255 };
        _fog.Update(Image.CreateFromData(Explore.FogSize, Explore.FogSize, false, Image.Format.L8, bytes));
        int Index(float v) => Math.Clamp((int)((v + Territory.Half) / Explore.FogCell), 0, Explore.FogSize - 1);
        foreach (var (node, at) in _posts) node.Visible = bytes[Index(at.Y) * Explore.FogSize + Index(at.X)] > 0;
    }

    /// <summary>O que há no chão do território, no formato da amostra.</summary>
    private static SampleMap Scenery(Territory land, Territory.Point hive)
    {
        var random = new Random(7);
        float Range(float min, float max) => min + (max - min) * random.NextSingle();
        Vector2 Around(Vector2 at, float near, float far) => at + Vector2.FromAngle(Range(0, Mathf.Tau)) * Range(near, far);
        float[] Spot(Vector2 p, float size) => [p.X, p.Y, size];
        Vector2 home = V(land.Base);

        List<float[]> craters = [], nests = [], trees = [], lamps = [];
        foreach (var patch in land.Patches.Where(p => p.Kind == "naves"))
            for (int i = 0; i < 12; i++) craters.Add(Spot(Around(V(patch.At), 10, patch.Radius * 0.8f), Range(2, 4.5f)));
        foreach (var spawner in land.Spawners)
        {
            Vector2 at = V(spawner.At) + new Vector2(0, -9);
            nests.Add(Spot(at, 4.4f));
            for (int i = 0; i < 2; i++) nests.Add(Spot(Around(at, 8, 12), Range(2, 3)));
            for (int i = 0; i < 3; i++) craters.Add(Spot(Around(at, 16, 40), Range(1.6f, 3)));
        }
        Vector2 heart = V(hive.At) + new Vector2(0, -14);
        nests.Add(Spot(heart, 9));
        for (int i = 0; i < 6; i++) nests.Add(Spot(heart + Vector2.FromAngle(i * Mathf.Tau / 6) * Range(13, 18), Range(2.6f, 4)));

        for (int group = 0; group < 260; group++)
        {
            var at = new Vector2(Range(-700, 700), Range(-700, 700));
            // Palmeiras nascem na beira da rocha, fora da base e dos caminhos.
            if (land.Depth(S(at)) is < 1 or > 5 || at.DistanceTo(home) < land.BaseRadius + 20) continue;
            for (int i = random.Next(1, 4); i > 0; i--) trees.Add(Spot(Around(at, 0, 3.5f), Range(4.4f, 6.4f)));
        }
        // Postes ao longo das estradas, nos primeiros metros para fora da muralha.
        foreach (var road in land.Paths.Where(p => p.IsRoad))
        {
            float walked = 0;
            for (int i = 1; i < road.Points.Length; i++)
            {
                Vector2 a = V(road.Points[i - 1]), b = V(road.Points[i]);
                walked += a.DistanceTo(b);
                float far = b.DistanceTo(home);
                if (walked < 26 || far < land.BaseRadius + 8 || far > land.BaseRadius + 120) continue;
                walked = 0;
                lamps.Add([.. new[] { b.X, b.Y }.Zip(new[] { -(b - a).Normalized().Y, (b - a).Normalized().X }, (p, side) => p + side * 7)]);
            }
        }
        return new SampleMap(Territory.Half, Territory.Half, [], [.. craters],
            [.. land.Buildings.Select(b => new SampleMap.Building(b.Id, b.Size, [b.At.X, b.At.Y], [b.Facing.X, b.Facing.Y]))],
            [.. lamps], [.. land.Walls.Select(w => new[] { w.At.X, w.At.Y, w.Yaw })], [.. trees], [.. nests]);
    }

    private bool NearLandmark(Vec2 p, float reach) => _land!.Places.Any(x => (p - Territory.LandmarkAt(x)).LengthSquared < reach * reach);

    /// <summary>Na base o que barra são os prédios; só o rochedo do leste é pedra.</summary>
    private bool BuiltGround(Vec2 p, float margin)
    {
        Vec2 d = p - _land!.Base;
        float far = d.Length;
        if (far > _land.BaseRadius + margin) return false;
        float angle = Mathf.RadToDeg(MathF.Atan2(d.Y, d.X));
        return !(far > _land.BaseRadius - 8 && angle is > -15 and < 34);
    }

    /// <summary>Quanto o chão sobe dentro da rocha; para além da borda, os paredões sobem mais.</summary>
    private float Rise(Vector2 p, float bump)
    {
        Vec2 at = S(p);
        float depth = _land!.Depth(at);
        if (depth <= 0 || BuiltGround(at, 12) || NearLandmark(at, 14)) return 0;
        return Mathf.SmoothStep(0.5f, 9, depth + bump * 2.5f) * (3.2f + bump * 2.6f) + Mathf.SmoothStep(9, 26, depth) * 2.5f + Mathf.SmoothStep(14, 80, depth) * 9;
    }

    /// <summary>Conjuntos de rochas encostados uns nos outros na beira do que barra, e maiores no miolo.</summary>
    private float[][] LandRocks()
    {
        const float bucket = 14;
        var rocks = new List<float[]>();
        var near = new Dictionary<(int, int), List<float[]>>();
        void Try(Vector2 at, float radius)
        {
            if (BuiltGround(S(at), 14) || NearLandmark(S(at), 14 + radius)) return;
            int x = Mathf.FloorToInt(at.X / bucket), y = Mathf.FloorToInt(at.Y / bucket);
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                    if (near.TryGetValue((x + i, y + j), out var list) && list.Any(r => at.DistanceTo(new Vector2(r[0], r[1])) < (r[2] + radius) * 0.95f)) return;
            float[] rock = [at.X, at.Y, radius];
            rocks.Add(rock);
            if (!near.TryGetValue((x, y), out var here)) near[(x, y)] = here = [];
            here.Add(rock);
        }
        var edge = new List<Vector2>();
        for (int cell = 0; cell < Territory.Size * Territory.Size; cell++)
        {
            if (!_land!.BlockedCell(cell)) continue;
            Vec2 p = Territory.Center(cell);
            if (_land.Depth(p) is > 2 and < 5.5f) edge.Add(V(p));
        }
        // A beira primeiro: a face da rocha fica onde a simulação passa a barrar.
        foreach (var at in edge.OrderBy(_ => _random.Next()))
        {
            float radius = Range(2.4f, 4.6f);
            if (_land!.Depth(S(at)) >= radius * 0.7f) Try(at, radius);
        }
        // O miolo dos maciços, fechado por pedras grandes.
        var core = new List<Vector2>();
        for (int cell = 0; cell < Territory.Size * Territory.Size; cell += 5)
            if (_land!.BlockedCell(cell) && _land.Depth(Territory.Center(cell)) is >= 5.5f and < 30 && _land.Inside(Territory.Center(cell))) core.Add(V(Territory.Center(cell)));
        foreach (var at in core.OrderBy(_ => _random.Next())) Try(at, Range(3.2f, 6));
        for (int i = 0; i < 9000; i++)
        {
            var at = new Vector2(Range(-690, 690), Range(-690, 690));
            float depth = _land!.Depth(S(at));
            // No miolo, poucas e grandes; para além da borda, o horizonte.
            if (depth > 9 && depth < 90) Try(at, _land.Inside(S(at)) ? Range(3.5f, 6.5f) : Range(6, 11));
        }
        return [.. rocks];
    }

    private void PaintLand()
    {
        foreach (var path in _land!.Paths)
            for (int i = 1; i < path.Points.Length; i++)
            {
                Vector2 a = V(path.Points[i - 1]), b = V(path.Points[i]);
                float wide = path.IsRoad ? 4.5f : 2.2f;
                Stamp(Mark.Trail, (a + b) / 2, a.DistanceTo(b) / 2 + wide + 5, 4, 0.75f, p => Segment(p, a, b) - wide);
            }
        foreach (var point in _land.Places.Concat(_land.Spawners))
        {
            Vector2 at = V(point.At), mark = V(Territory.LandmarkAt(point));
            Stamp(Mark.Trail, at, 18, 8, 0.6f, p => p.DistanceTo(at) - 7);
            if (point.Kind != "spawner") Stamp(Mark.Contact, mark, 16, 4, 0.8f, p => p.DistanceTo(mark) - 7);
        }
    }

    private void LandShading(ShaderMaterial material)
    {
        material.SetShaderParameter("stage", new Vector4(0, 0, Half * 4, Half * 4));
        material.SetShaderParameter("fog_map", _fog);
        material.SetShaderParameter("fog_half", Half);
        material.SetShaderParameter("biome", _biome);
        material.SetShaderParameter("biome_on", 1f);
        var blights = _land!.Spawners.Append(_hive!).Select(s => V(s.At) + new Vector2(0, -9)).ToArray();
        material.SetShaderParameter("blights", blights);
        material.SetShaderParameter("blight_count", blights.Length);
    }

    /// <summary>A cor de cada canto do território: manchas que se misturam, sem fronteira.</summary>
    private void PaintBiome()
    {
        const int pixels = 384;
        var bytes = new byte[pixels * pixels * 4];
        System.Threading.Tasks.Parallel.For(0, pixels, y =>
        {
            for (int x = 0; x < pixels; x++)
            {
                var p = new Vector2((x + 0.5f) / pixels - 0.5f, (y + 0.5f) / pixels - 0.5f) * Half * 2;
                float wobble = _bumps.GetNoise2D(p.X * 0.25f, p.Y * 0.25f) * 70, total = 0, strongest = 0;
                var tone = Vector3.Zero;
                foreach (var patch in _land!.Patches)
                {
                    float weight = 1 - Mathf.SmoothStep(patch.Radius * 0.25f, patch.Radius * 1.25f, p.DistanceTo(V(patch.At)) + wobble);
                    if (weight <= 0) continue;
                    tone += weight * patch.Kind switch
                    {
                        "naves" => new Vector3(0.048f, 0.060f, 0.074f),
                        "mina" => new Vector3(0.190f, 0.130f, 0.045f),
                        "ruinas" => new Vector3(0.200f, 0.072f, 0.038f),
                        _ => new Vector3(0.055f, 0.045f, 0.040f),
                    };
                    total += weight;
                    strongest = Mathf.Max(strongest, weight);
                }
                if (total > 0) tone /= total;
                int i = (y * pixels + x) * 4;
                (bytes[i], bytes[i + 1], bytes[i + 2], bytes[i + 3]) = ((byte)(tone.X * 255), (byte)(tone.Y * 255), (byte)(tone.Z * 255), (byte)(strongest * 215));
            }
        });
        _biome = ImageTexture.CreateFromImage(Image.CreateFromData(pixels, pixels, false, Image.Format.Rgba8, bytes));
    }

    /// <summary>O chão em blocos: só o que aparece na tela é desenhado.</summary>
    private void BuildLand()
    {
        var heights = new float[HeightPixels * HeightPixels];
        System.Threading.Tasks.Parallel.For(0, HeightPixels, y =>
        {
            for (int x = 0; x < HeightPixels; x++)
                heights[y * HeightPixels + x] = HeightAt(((x + 0.5f) / HeightPixels - 0.5f) * Half * 2, ((y + 0.5f) / HeightPixels - 0.5f) * Half * 2);
        });
        var raw = new byte[heights.Length * 4];
        Buffer.BlockCopy(heights, 0, raw, 0, raw.Length);
        _heights = ImageTexture.CreateFromImage(Image.CreateFromData(HeightPixels, HeightPixels, false, Image.Format.Rf, raw));
        PaintBiome();
        var material = GroundMaterial();

        int across = Mathf.CeilToInt(Half * 2 / Chunk);
        float step = Chunk / ChunkCells;
        const int row = ChunkCells + 1;
        var indices = new int[ChunkCells * ChunkCells * 6];
        for (int i = 0, next = 0; i < ChunkCells; i++)
            for (int j = 0; j < ChunkCells; j++)
            {
                int a = i * row + j, b = a + 1, c = a + row, d = c + 1;
                foreach (int index in (ReadOnlySpan<int>)[a, b, c, b, d, c]) indices[next++] = index;
            }
        var blocks = new (Vector3[] Vertices, Vector3[] Normals)[across * across];
        System.Threading.Tasks.Parallel.For(0, blocks.Length, n =>
        {
            float left = -Half + n % across * Chunk, top = -Half + n / across * Chunk;
            // Uma fileira a mais em volta, para as normais emendarem entre os blocos.
            var around = new float[(row + 2) * (row + 2)];
            for (int i = 0; i < row + 2; i++)
                for (int j = 0; j < row + 2; j++)
                    around[i * (row + 2) + j] = HeightAt(left + (j - 1) * step, top + (i - 1) * step);
            var vertices = new Vector3[row * row];
            var normals = new Vector3[row * row];
            for (int i = 0; i < row; i++)
                for (int j = 0; j < row; j++)
                {
                    int at = (i + 1) * (row + 2) + j + 1;
                    vertices[i * row + j] = new Vector3(left + j * step, around[at], top + i * step);
                    normals[i * row + j] = new Vector3(around[at - 1] - around[at + 1], step * 2, around[at - row - 2] - around[at + row + 2]).Normalized();
                }
            blocks[n] = (vertices, normals);
        });
        foreach (var (vertices, normals) in blocks)
        {
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = vertices;
            arrays[(int)Mesh.ArrayType.Normal] = normals;
            arrays[(int)Mesh.ArrayType.Index] = indices;
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = material });
        }
    }

    /// <summary>As estradas saem da base calçadas; mais longe são terra pisada.</summary>
    private void Pave(ShaderMaterial material)
    {
        var lanes = new List<Vector4>();
        foreach (var road in _land!.Paths.Where(p => p.IsRoad))
            for (int i = 0; i + 1 < road.Points.Length; i += 2)
            {
                Vec2 a = road.Points[i], b = road.Points[Math.Min(i + 2, road.Points.Length - 1)];
                float far = ((a + b) * 0.5f - _land.Base).Length;
                if (far < 185 && lanes.Count < 48) lanes.Add(new Vector4(a.X, a.Y, b.X, b.Y));
            }
        material.SetShaderParameter("lanes", lanes.ToArray());
        material.SetShaderParameter("lane_count", lanes.Count);
        material.SetShaderParameter("plaza_radius", 44f);
    }

    private Vector2 OnPath(Vector2 p)
    {
        var best = Vector2.Zero;
        float distance = float.MaxValue;
        foreach (var path in _land!.Paths.Where(x => x.IsRoad))
            foreach (var point in path.Points)
                if (p.DistanceTo(V(point)) - 3 < distance) (best, distance) = (V(point), p.DistanceTo(V(point)) - 3);
        return best;
    }

    /// <summary>Capim em volta das rochas e algumas moitas soltas no campo.</summary>
    private void LandGrass()
    {
        Mesh[] tufts = [Tuft(), Tuft(), Tuft()];
        var material = Shaded("amostra_capim");
        void Clump(Vector2 center)
        {
            for (int j = _random.Next(3, 8); j > 0; j--)
            {
                var at = center + Vector2.FromAngle(Range(0, Mathf.Tau)) * Range(0, 1.4f);
                if (Marked(Mark.Trail, at) > 0.35f || Marked(Mark.Burnt, at) > 0.2f || BuiltGround(S(at), 2)) continue;
                Set(Pick(tufts), material, at, Range(0.5f, 1.15f), 0, 0.1f, Range(0.8f, 1.3f), Range(0, 1));
            }
        }
        foreach (float[] rock in _rocks)
            for (int i = 0; i < 2; i++) Clump(At(rock) + Vector2.FromAngle(Range(0, Mathf.Tau)) * (rock[2] + Range(0.4f, 5)));
        for (int i = 0; i < 9000; i++)
        {
            var at = new Vector2(Range(-700, 700), Range(-700, 700));
            if (_bumps.GetNoise2D(at.X * 0.6f + 90, at.Y * 0.6f) > 0.05f) Clump(at);
        }
    }

    /// <summary>De longe, o miúdo some: não vale o que custa desenhar.</summary>
    private float FadeAt(Mesh mesh, Transform3D sample)
    {
        if (_land == null) return 0;
        Vector3 size = mesh.GetAabb().Size * sample.Basis.Scale;
        float wide = Mathf.Max(size.X, size.Z);
        return wide < 1.7f ? 190 : wide < 3.5f ? 320 : 0;
    }

    private void BuildLandAir()
    {
        foreach (var spawner in _land!.Spawners.Append(_hive!))
        {
            var smoke = Drift(14, 10, new Vector3(spawner.At.X, 0.8f, spawner.At.Y - 9), new Vector3(12, 0.4f, 12), new Vector2(9, 4), new Color("7d9a45"), 0.1f, new Vector3(-1, 0.05f, 0), 0.7f);
            smoke.VisibilityRangeEnd = 260;
            AddChild(smoke);
        }
    }
}
