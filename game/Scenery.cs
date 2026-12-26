using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronGambit.Sim;
using static IronGambit.HullBuilder;

namespace IronGambit;

/// <summary>
/// Cenário do campo: estradas e pátios pintados no chão, linha de energia, ferrovia, palmeiras, arbustos, ruínas e cargas.
/// Só o que está em <see cref="MapDef.Obstacles"/> atrapalha as tropas; o resto é baixo ou fica fora da área de jogo.
/// </summary>
public partial class Scenery : Node3D
{
    private const float Margin = 16;
    private readonly MapDef _map;
    private readonly Random _random = new(8);

    public Scenery(MapDef map) => _map = map;

    public override void _Ready()
    {
        AddPowerLines();
        AddRailway();
        AddVegetation();
        AddVillages();
        AddCargo();
    }

    private static (Vector2 A, Vector2 B) Rail(MapDef map) => (new(-16, -map.HalfY - Margin), new(16, map.HalfY + Margin));

    /// <summary>Desenha estradas, pátios de concreto e marcas na textura que o chão usa.</summary>
    public static void PaintGround(ShaderMaterial ground, MapDef map)
    {
        const float texel = 0.35f;
        var origin = new Vector2(-map.HalfX - Margin, -map.HalfY - Margin);
        var size = -origin * 2;
        int width = (int)(size.X / texel), height = (int)(size.Y / texel);
        var image = Image.CreateEmpty(width, height, false, Image.Format.Rgb8);
        var wander = new FastNoiseLite { Seed = 9, Frequency = 0.05f };
        var stains = new FastNoiseLite { Seed = 12, Frequency = 0.09f, FractalOctaves = 4 };

        // Estradas da metade esquerda; a direita é o espelho.
        Vector2[][] roads =
        [
            [new(-70, 0), new(-48, -12), new(-30, -23), new(-8, -30), new(0, -31)],
            [new(-70, 0), new(-46, 1), new(-24, -1), new(-9, 0), new(0, 0)],
            [new(-70, 0), new(-52, 20), new(-28, 14), new(-6, 10), new(0, 9)],
            [new(-70, 0), new(-90, 4)],
        ];
        var rail = Rail(map);
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                Vector2 p = origin + new Vector2(x + 0.5f, y + 0.5f) * texel;
                Vector2 half = new(-Mathf.Abs(p.X), p.Y);
                Vector2 bent = half + new Vector2(wander.GetNoise2D(p.X, p.Y), wander.GetNoise2D(p.Y + 40, p.X)) * 2.2f;
                float road = 0, tracks = 0;
                foreach (var path in roads)
                    for (int i = 1; i < path.Length; i++)
                    {
                        float d = bent.DistanceTo(Geometry2D.GetClosestPointToSegment(bent, path[i - 1], path[i]));
                        road = Mathf.Max(road, 1 - Mathf.SmoothStep(1.6f, 3.4f, d));
                        tracks = Mathf.Max(tracks, 1 - Mathf.SmoothStep(0.15f, 0.5f, Mathf.Abs(d - 1.1f))); // sulcos das rodas
                    }

                var fromCore = half - new Vector2(-map.CoreX, 0);
                float pad = 1 - Mathf.SmoothStep(8, 9, Mathf.Max(Mathf.Abs(fromCore.X), Mathf.Abs(fromCore.Y)));
                float ring = p.Length();
                pad = Mathf.Max(pad, (1 - Mathf.SmoothStep(2.8f, 3.4f, Mathf.Abs(ring - map.CenterRadius - 1))) * 0.9f);
                float bed = 1 - Mathf.SmoothStep(1.6f, 2.6f, p.DistanceTo(Geometry2D.GetClosestPointToSegment(p, rail.A, rail.B)));

                float stain = Mathf.SmoothStep(0.28f, 0.55f, stains.GetNoise2D(p.X, p.Y)) * 0.55f;
                image.SetPixel(x, y, new Color(road, pad, Mathf.Clamp(stain + tracks * 0.55f * (1 - pad) + bed * 0.6f, 0, 1)));
            }
        image.GenerateMipmaps();
        ground.SetShaderParameter("plan", ImageTexture.CreateFromImage(image));
        ground.SetShaderParameter("plan_rect", new Vector4(origin.X, origin.Y, size.X, size.Y));
    }

    // ---- Peças ----

    private static StandardMaterial3D Surface(string color, float roughness, float metallic = 0, string? texture = null) => new()
    {
        AlbedoColor = new Color(color), Roughness = roughness, Metallic = metallic,
        AlbedoTexture = texture is null ? null : Desert.Texture($"{texture}_diffuse"),
        NormalEnabled = texture != null, NormalTexture = texture is null ? null : Desert.Texture($"{texture}_nor_gl"),
        Uv1Scale = Vector3.One * 0.5f, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
    };

    private void Place(Mesh mesh, Material material, IEnumerable<Transform3D> places)
    {
        var all = places.ToList();
        var multi = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = all.Count };
        for (int i = 0; i < all.Count; i++) multi.SetInstanceTransform(i, all[i]);
        AddChild(new MultiMeshInstance3D { Multimesh = multi, MaterialOverride = material });
    }

    private float Range(float min, float max) => min + (max - min) * _random.NextSingle();

    private Transform3D At(float x, float z, float yaw, float scale = 1) =>
        new(new Basis(Vector3.Up, yaw).Scaled(Vector3.One * scale), new Vector3(x, 0, z));

    private static Vector3[] Box(Vector3 c, float x, float y, float z) =>
        [.. Enumerable.Range(0, 8).Select(i => c + new Vector3((i & 1) == 0 ? -x : x, (i & 2) == 0 ? -y : y, (i & 4) == 0 ? -z : z))];

    /// <summary>Torres de treliça ligadas por cabos, nas posições dos obstáculos desse tipo.</summary>
    private void AddPowerLines()
    {
        var tower = new HullBuilder();
        const float height = 13, baseHalf = 1.15f, topHalf = 0.32f;
        Vector3 Corner(int i, float y)
        {
            float half = Mathf.Lerp(baseHalf, topHalf, y / height);
            return new Vector3((i % 4 is 1 or 2) ? half : -half, y, (i % 4 >= 2) ? half : -half);
        }
        float[] levels = [0, 2.6f, 5, 7.2f, 9.2f, 11, height];
        for (int i = 0; i < 4; i++)
        {
            tower.Rod(Paint.Steel, Corner(i, 0), Corner(i, height), 0.11f, 0.07f, 4);
            for (int l = 1; l < levels.Length; l++)
            {
                tower.Rod(Paint.Steel, Corner(i, levels[l]), Corner(i + 1, levels[l]), 0.04f, 0.04f, 4);
                tower.Rod(Paint.Steel, Corner(i, levels[l - 1]), Corner(i + 1, levels[l]), 0.035f, 0.035f, 4);
            }
        }
        foreach (float y in (float[])[11.2f, height])
            tower.Rod(Paint.Steel, new(-2.6f, y, 0), new(2.6f, y, 0), 0.07f, 0.07f, 4);

        var steel = Surface("6b5a4c", 0.55f, 0.6f);
        var pylons = _map.Obstacles.Where(o => o.Kind == ObstacleKind.Pylon).ToList();
        Place(tower.Build(), steel, pylons.Select(o => At(o.X, o.Y, 0)));

        var cables = new HullBuilder();
        foreach (var line in pylons.GroupBy(o => o.X))
        {
            var spots = line.Select(o => o.Y).Order().Prepend(-_map.HalfY - Margin).Append(_map.HalfY + Margin).ToList();
            for (int i = 1; i < spots.Count; i++)
                foreach (float arm in (float[])[-2.5f, 2.5f])
                {
                    Vector3 a = new(line.Key + arm, 11.15f, spots[i - 1]), b = new(line.Key + arm, 11.15f, spots[i]);
                    cables.Cable(Paint.Metal, 0.025f, a, a.Lerp(b, 0.5f) + Vector3.Down * 1.3f, b);
                }
        }
        AddChild(new MeshInstance3D
        {
            Mesh = cables.Build(), MaterialOverride = Surface("1c1815", 0.7f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    private void AddRailway()
    {
        var (a, b) = Rail(_map);
        Vector2 along = (b - a).Normalized(), across = along.Orthogonal();
        float length = a.DistanceTo(b), yaw = Mathf.Atan2(along.X, along.Y);
        var sleeper = new BoxMesh { Size = new Vector3(2.6f, 0.12f, 0.4f) };
        Place(sleeper, Surface("4a3426", 0.9f), Enumerable.Range(0, (int)(length / 0.9f)).Select(i =>
        {
            Vector2 p = a + along * (i * 0.9f);
            return new Transform3D(new Basis(Vector3.Up, yaw), new Vector3(p.X, 0.05f, p.Y));
        }));
        var rail = new BoxMesh { Size = new Vector3(0.14f, 0.16f, length) };
        Vector2 middle = (a + b) / 2;
        Place(rail, Surface("8d8078", 0.35f, 0.85f), ((float[])[-0.75f, 0.75f]).Select(side =>
        {
            Vector2 p = middle + across * side;
            return new Transform3D(new Basis(Vector3.Up, yaw), new Vector3(p.X, 0.17f, p.Y));
        }));
    }

    // ---- Vegetação ----

    /// <summary>Folha comprida e curva, saindo da origem para +X.</summary>
    private static void Blade(SurfaceTool st, Basis turn, Vector3 from, float length, float width, float lift, float droop)
    {
        const int parts = 6;
        Vector3 Spine(float t) => from + turn * new Vector3(t * length, lift * t - droop * t * t, 0);
        Vector3 Side(float t) => turn * Vector3.Back * (width * Mathf.Sin(Mathf.Pi * Mathf.Min(0.95f, t * 0.9f + 0.05f)));
        for (int i = 0; i < parts; i++)
        {
            float t0 = i / (float)parts, t1 = (i + 1) / (float)parts;
            foreach (int side in (int[])[1, -1]) // duas metades em V
            {
                Vector3 fold = Vector3.Up * width * 0.25f;
                Vector3[] quad = [Spine(t0), Spine(t1), Spine(t0) + Side(t0) * side + fold, Spine(t1) + Side(t1) * side + fold];
                foreach (int index in (int[])[0, 1, 2, 1, 3, 2])
                {
                    st.SetNormal(Vector3.Up);
                    st.AddVertex(quad[index]);
                }
            }
        }
    }

    private void AddVegetation()
    {
        var trunk = new HullBuilder();
        Vector3 crown = new(0.7f, 6.2f, 0);
        trunk.Cable(Paint.Armor, 0.2f, Vector3.Zero, new(0.12f, 2.2f, 0), new(0.36f, 4.3f, 0), crown);
        for (int i = 1; i < 14; i++) // anéis do tronco
        {
            float t = i / 14f;
            var at = new Vector3(0.7f * t * t, 6.2f * t, 0);
            trunk.Rod(Paint.Armor, at, at + Vector3.Up * 0.14f, 0.25f, 0.2f, 7);
        }
        var leaves = new SurfaceTool();
        leaves.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i < 11; i++)
            Blade(leaves, new Basis(Vector3.Up, i * Mathf.Tau / 11 + Range(-0.2f, 0.2f)), crown, Range(2.6f, 3.6f), 0.55f, Range(1.4f, 2.8f), Range(2.4f, 3.6f));

        var bush = new SurfaceTool();
        bush.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i < 26; i++)
            Blade(bush, new Basis(Vector3.Up, Range(0, Mathf.Tau)) * new Basis(Vector3.Back, Range(0.5f, 1.35f)), Vector3.Zero, Range(0.5f, 1.1f), 0.05f, 0, 0.25f);

        // Bosques fora da área de jogo.
        var palms = new List<Transform3D>();
        for (int grove = 0; grove < 34; grove++)
        {
            Vector2 c = Outside(3, Margin);
            for (int i = _random.Next(2, 7); i > 0; i--)
                palms.Add(At(c.X + Range(-4, 4), c.Y + Range(-4, 4), Range(0, Mathf.Tau), Range(0.65f, 1.15f)));
        }
        Place(trunk.Build(), Surface("6a4a32", 0.95f), palms);
        Place(leaves.Commit(), Surface("3d4a22", 0.85f), palms);

        // Moitas secas em tufos, sobretudo ao pé das rochas.
        var tufts = new List<Transform3D>();
        foreach (var o in _map.Obstacles.Where(o => o.Kind is ObstacleKind.Mesa or ObstacleKind.Rock))
            for (int i = 0; i < 7; i++)
            {
                float angle = Range(0, Mathf.Tau), d = o.Radius + Range(0.2f, 1.8f);
                tufts.Add(At(o.X + Mathf.Cos(angle) * d, o.Y + Mathf.Sin(angle) * d, Range(0, Mathf.Tau), Range(0.6f, 1.2f)));
            }
        for (int i = 0; i < 420; i++)
            tufts.Add(At(Range(-_map.HalfX - Margin, _map.HalfX + Margin), Range(-_map.HalfY - Margin, _map.HalfY + Margin), Range(0, Mathf.Tau), Range(0.35f, 0.85f)));
        Place(bush.Commit(), Surface("8a6e3c", 0.95f), tufts);
    }

    /// <summary>Ponto na faixa que contorna a área de jogo.</summary>
    private Vector2 Outside(float near, float far)
    {
        float out_ = Range(near, far);
        return _random.Next(3) == 0
            ? new((_random.Next(2) == 0 ? -1 : 1) * (_map.HalfX + out_), Range(-_map.HalfY - far, _map.HalfY + far))
            : new(Range(-_map.HalfX - far, _map.HalfX + far), (_random.Next(2) == 0 ? -1 : 1) * (_map.HalfY + out_));
    }

    // ---- Construções abandonadas e cargas ----

    private void AddVillages()
    {
        var walls = new HullBuilder();
        var holes = new HullBuilder();
        walls.Hull(Paint.Armor, 0.06f, Box(new(0, 1.1f, 0), 1.7f, 1.1f, 1.3f));
        walls.Hull(Paint.Armor, 0.04f, Box(new(0, 2.3f, 0), 1.85f, 0.12f, 1.45f));
        walls.Hull(Paint.Armor, 0.04f, Box(new(-0.6f, 2.75f, 0.2f), 0.8f, 0.4f, 0.8f));
        holes.Hull(Paint.Metal, 0.02f, Box(new(-0.7f, 0.65f, -1.31f), 0.32f, 0.65f, 0.03f));
        foreach (float x in (float[])[0.35f, 1.1f]) holes.Hull(Paint.Metal, 0.02f, Box(new(x, 1.35f, -1.31f), 0.22f, 0.26f, 0.03f));

        var houses = new List<Transform3D>();
        foreach (int side in (int[])[-1, 1])
            foreach (float x in (float[])[-58, -22, 17, 55])
                for (int i = 0; i < 6; i++)
                    houses.Add(At(x + Range(-9, 9), side * (_map.HalfY + Range(5, 14)), Mathf.Pi / 2 * _random.Next(4) + Range(-0.15f, 0.15f), Range(0.65f, 1.1f)));
        Place(walls.Build(), Surface("b08766", 0.95f, 0, "gravelly_sand"), houses);
        Place(holes.Build(), Surface("241a14", 1), houses);
    }

    /// <summary>Contêineres e tambores empilhados atrás das bases.</summary>
    private void AddCargo()
    {
        var box = new HullBuilder();
        box.Hull(Paint.Armor, 0.05f, Box(new(0, 1.2f, 0), 2.8f, 1.2f, 1.2f));
        for (int i = -5; i <= 5; i++)
            foreach (float z in (float[])[-1.23f, 1.23f])
                box.Hull(Paint.Armor, 0.02f, Box(new(i * 0.48f, 1.2f, z), 0.1f, 1.05f, 0.04f));
        var mesh = box.Build();
        var barrel = new CylinderMesh { TopRadius = 0.4f, BottomRadius = 0.4f, Height = 1.1f, RadialSegments = 12 };

        string[] colors = ["d0704a", "7fa3c4", "c4b490"];
        var stacks = colors.Select(_ => new List<Transform3D>()).ToArray();
        var barrels = new List<Transform3D>();
        foreach (int side in (int[])[-1, 1])
        {
            for (int i = 0; i < 16; i++)
            {
                var place = At(side * (_map.HalfX + Range(4, 11)), Range(-_map.HalfY, _map.HalfY), Mathf.Pi / 2 * _random.Next(2) + Range(-0.1f, 0.1f));
                var list = stacks[_random.Next(colors.Length)];
                list.Add(place);
                if (_random.Next(3) == 0) list.Add(place.Translated(Vector3.Up * 2.42f));
            }
            for (int group = 0; group < 9; group++)
            {
                float x = side * (_map.HalfX + Range(2, 9)), z = Range(-_map.HalfY, _map.HalfY);
                for (int i = _random.Next(4, 10); i > 0; i--)
                    barrels.Add(new Transform3D(Basis.Identity, new Vector3(x + (i % 3) * 0.9f, 0.55f, z + i / 3 * 0.9f)));
            }
        }
        for (int i = 0; i < colors.Length; i++) Place(mesh, Surface(colors[i], 0.6f, 0.2f), stacks[i]);
        Place(barrel, Surface("8a3f22", 0.5f, 0.5f), barrels);
    }
}
