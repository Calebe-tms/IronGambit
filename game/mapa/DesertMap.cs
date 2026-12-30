using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>
/// Planeta deserto: o vale da Sobrevivência, entre paredões, com um templo antigo ao norte, um posto de mineração
/// abandonado e uma nave caída. A estrada entra pelo desfiladeiro, ao sul. O que barra o caminho vem de <see cref="SurvivalMap"/>;
/// onde se anda, o chão é plano como na simulação.
/// </summary>
public partial class DesertMap : Node3D
{
    private const float Half = 430;
    private const int Cells = 640, Chunk = 64;

    /// <summary>Até onde as sombras são desenhadas: mais longe na Sobrevivência, em que a câmera fica alta.</summary>
    public float ShadowDistance { get; init; } = 220;

    private readonly Random _random = new(21);
    private readonly FastNoiseLite _dunes = Noise(4, 0.022f, 3), _mesas = Noise(9, 0.0105f, 4), _rough = Noise(17, 0.09f, 3), _bend = Noise(31, 0.028f, 2);
    private ShaderMaterial _ground = null!, _stone = null!;
    private NoiseTexture2D _noise = null!;

    // Lugares, em metros (x, z). O norte (z negativo) é o fundo do vale.
    private readonly Vector2 Temple, Crystals, Ship, Outpost;
    private readonly (Vector2 At, float Radius)[] Craters;
    private readonly SurvivalMap _map;

    public DesertMap(SurvivalMap map)
    {
        _map = map;
        (Temple, Crystals, Ship, Outpost) = (At(map.Temple), At(map.Gambit), At(map.Ship), At(map.Outpost));
        Craters = [.. map.Craters.Select(c => (At(c.Pos), c.Radius / 1.35f))];
    }

    public static SurvivalMap LoadMap() => SurvivalMap.Parse(FileAccess.GetFileAsString("res://data/deserto.json"));

    private readonly float[] _line = new float[Cells + 1];
    private Vector3[] _points = [];

    private static Vector2 At(Vec2 p) => new(p.X, p.Y);

    private static FastNoiseLite Noise(int seed, float frequency, int octaves) =>
        new() { Seed = seed, Frequency = frequency, FractalOctaves = octaves };

    public override void _Ready()
    {
        _site = this;
        _noise = new NoiseTexture2D
        {
            Width = 512, Height = 512, Seamless = true, GenerateMipmaps = true, Normalize = true,
            Noise = new FastNoiseLite { Seed = 3, Frequency = 0.012f, FractalOctaves = 5 },
        };
        _ground = Surface(0);
        _stone = Surface(1);
        BuildSky();
        BuildGround();
        BuildCliffs();
        ScatterRocks();
        BuildTemple();
        BuildOutpost();
        BuildShip();
        BuildPlants();
        BuildCrystals();
        FlushProps();
        BuildDust();
        BuildSandfalls();
    }

    private ShaderMaterial Surface(float looseRock)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/mapa/desert.gdshader") };
        foreach (var (name, file) in ((string, string)[])
            [("sand", "coast_sand_01"), ("gravel", "gravelly_sand"), ("rock", "rock_face_03"), ("mud", "mud_cracked_dry_03"),
             ("slab", "red_sandstone_pavement"), ("road", "road_damaged")])
        {
            material.SetShaderParameter($"{name}_albedo", Texture($"{file}_diffuse"));
            material.SetShaderParameter($"{name}_normal", Texture($"{file}_nor_gl"));
        }
        material.SetShaderParameter("red_albedo", Texture("red_sand_diffuse"));
        material.SetShaderParameter("crust_albedo", Texture("cracked_red_ground_diffuse"));
        material.SetShaderParameter("noise", _noise);
        material.SetShaderParameter("loose_rock", looseRock);
        return material;
    }

    private static Texture2D Texture(string name) => GD.Load<Texture2D>($"res://assets/texturas/{name}.jpg");

    private void BuildSky()
    {
        var sky = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/mapa/desert_sky.gdshader") };
        sky.SetShaderParameter("noise", _noise);
        var air = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky, Sky = new Sky { SkyMaterial = sky },
            AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color("8f9ac4"), AmbientLightEnergy = 0.55f,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Aces, TonemapWhite = 6, TonemapExposure = 0.92f,
            GlowEnabled = true, GlowIntensity = 0.7f, GlowBloom = 0.03f, GlowHdrThreshold = 1.2f,
            SsaoEnabled = true, SsaoRadius = 2, SsaoIntensity = 2.5f,
            FogEnabled = true, FogLightColor = new Color("c98a5c"), FogDensity = 0.0009f, FogSkyAffect = 0, FogSunScatter = 0.15f,
            AdjustmentEnabled = true, AdjustmentContrast = 1.06f, AdjustmentSaturation = 0.95f,
        };
        AddChild(new WorldEnvironment { Environment = air });
        AddChild(new LightFinish(air, 0.6f, 1, new Aabb(new Vector3(_map.Base.X - 75, -4, _map.Base.Y - 75), new Vector3(150, 40, 150))));
        // Sol baixo: sombras compridas desenham o relevo.
        AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-38, 58, 0), LightColor = new Color("ffd8ae"), LightEnergy = 1.85f, LightAngularDistance = 0.6f,
            ShadowEnabled = true, DirectionalShadowMaxDistance = ShadowDistance, ShadowBlur = 1.2f,
        });
    }

    private static float RoadX(float z) => SurvivalMap.RoadX(z);

    private static float RoadOffset(float x, float z)
    {
        float slope = (RoadX(z + 0.5f) - RoadX(z - 0.5f));
        return (x - RoadX(z)) / Mathf.Sqrt(1 + slope * slope);
    }

    /// <summary>Distância até a borda do piso antigo, o da base e o do templo; negativa dentro.</summary>
    private float PlazaDistance(float x, float z) => Mathf.Min(
        new Vector2(x - _map.Base.X, z - _map.Base.Y).Length() - 31, Mathf.Max(Mathf.Abs(x - Temple.X) - 13, Mathf.Abs(z - Temple.Y + 14) - 31));

    /// <summary>Distância até o pé da rocha, do paredão ou de uma meseta: negativa onde se anda, positiva na rocha.</summary>
    private float WallDistance(float x, float z)
    {
        float bend = _bend.GetNoise2D(x, z), rough = _rough.GetNoise2D(x * 0.8f, z * 0.8f);
        float w = Rim(x, z) - 3 - bend * 7;
        if (z > 200) w = Mathf.Min(w, Mathf.Abs(x - RoadX(z)) - 10);
        // Um pouco para dentro do que a simulação barra, para ninguém entrar na pedra.
        foreach (var o in _map.Mesas)
        {
            float dx = x - o.X, dz = z - o.Y, reach = o.Radius + 60;
            if (dx * dx + dz * dz < reach * reach) w = Mathf.Max(w, o.Radius - 3 - Mathf.Sqrt(dx * dx + dz * dz) + bend * 2.5f);
        }
        w += rough * 1.6f;
        // O recuo do templo é reto.
        float side = Mathf.Abs(x - Temple.X), depth = z - Temple.Y;
        return depth < -40 && side < 60 ? Mathf.Min(w, Mathf.Max(side - 20, -68 - depth)) : w;
    }

    /// <summary>Distância até a borda do vale; negativa dentro.</summary>
    private static float Rim(float x, float z) => Mathf.Sqrt(x * x + z * z) - 240;

    /// <summary>Leito seco: 1 no meio, 0 fora.</summary>
    private static float River(float x, float z) =>
        (1 - Mathf.SmoothStep(3.5f, 9, Mathf.Abs(x - 112 - Mathf.Sin(z * 0.03f) * 16))) * (1 - Mathf.SmoothStep(120, 180, Mathf.Abs(z)));

    /// <summary>Altura do chão. Onde se anda é plano, logo abaixo de zero; a rocha sobe em patamares.</summary>
    public float HeightAt(float x, float z)
    {
        var at = new Vector2(x, z);
        float road = Mathf.Abs(RoadOffset(x, z)), rim = Rim(x, z), wall = WallDistance(x, z);
        float height = -0.07f + Mathf.Clamp(_rough.GetNoise2D(x, z) * 0.12f, -0.06f, 0.05f);
        if (rim > 0)
        {
            float ridge = 1 - Mathf.Abs(_dunes.GetNoise2D(x * 0.6f + z * 0.25f, z * 1.5f - x * 0.2f));
            height += ridge * ridge * ridge * (1.5f + Mathf.SmoothStep(0, 60, rim) * 2.6f) * Mathf.SmoothStep(0, 8, rim) * Mathf.SmoothStep(4, 11, road)
                * Mathf.SmoothStep(20, 24, Mathf.Max(Mathf.Abs(x - Temple.X), z - Temple.Y + 68));
        }
        foreach (var (center, radius) in Craters)
        {
            float d = at.DistanceTo(center) / radius;
            if (d < 1.5f) height += d < 1 ? (d * d - 1) * radius * 0.26f + radius * 0.09f : radius * 0.09f * (1 - Mathf.SmoothStep(1, 1.5f, d));
        }

        // Patamares da rocha; ao longe eles somem na planície, de onde sobem as mesetas.
        if (wall < -3 && rim < 0) return height;
        float jag = _rough.GetNoise2D(x * 1.7f, z * 1.7f);
        float cliff = Mathf.SmoothStep(0, 5, wall) * 8 + Mathf.SmoothStep(11, 16.5f, wall + jag * 3) * 8 + Mathf.SmoothStep(25, 31, wall + jag * 3) * 9
            + Mathf.SmoothStep(-2.5f, 0.5f, wall) * 0.6f;
        height += cliff * (1 - Mathf.SmoothStep(55, 95, rim)) + jag * Mathf.SmoothStep(3, 8, wall) * 0.7f;
        float far = Mathf.SmoothStep(75, 115, rim) * Mathf.SmoothStep(14, 34, road);
        if (far > 0)
        {
            float edge = _mesas.GetNoise2D(x, z) + Mathf.SmoothStep(300, 410, at.Length()) * 0.2f + jag * 0.02f;
            float step = Mathf.SmoothStep(0.10f, 0.14f, edge) * 0.55f + Mathf.SmoothStep(0.22f, 0.255f, edge) * 0.45f;
            height += (step * (16 + Mathf.SmoothStep(280, 390, at.Length()) * 16) + Mathf.SmoothStep(0.02f, 0.12f, edge) * 1.4f) * far;
        }
        return height;
    }

    /// <summary>Malha mais fina no vale e mais larga ao longe, em blocos, para só desenhar os que aparecem.</summary>
    private void BuildGround()
    {
        const int row = Cells + 1;
        for (int i = 0; i < row; i++)
        {
            float u = i * 2f / Cells - 1;
            _line[i] = Half * (0.8f * u + 0.2f * u * u * u * u * u);
        }
        _points = new Vector3[row * row];
        System.Threading.Tasks.Parallel.For(0, row, i =>
        {
            for (int j = 0; j < row; j++) _points[i * row + j] = new Vector3(_line[j], HeightAt(_line[j], _line[i]), _line[i]);
        });
        for (int ci = 0; ci < Cells; ci += Chunk)
            for (int cj = 0; cj < Cells; cj += Chunk) BuildChunk(ci, cj);
    }

    private void BuildChunk(int ci, int cj)
    {
        const int row = Cells + 1, side = Chunk + 1;
        var indices = new int[Chunk * Chunk * 6];
        int next = 0;
        for (int i = 0; i < Chunk; i++)
            for (int j = 0; j < Chunk; j++)
            {
                int a = i * side + j, b = a + 1, c = a + side, d = c + 1;
                foreach (int index in (ReadOnlySpan<int>)[a, b, c, b, d, c]) indices[next++] = index;
            }
        var vertices = new Vector3[side * side];
        var normals = new Vector3[side * side];
        var road = new Vector2[side * side];
        var zones = new Vector2[side * side];
        for (int i = 0; i < side; i++)
            for (int j = 0; j < side; j++)
            {
                int gi = ci + i, gj = cj + j, k = i * side + j;
                Vector3 p = vertices[k] = _points[gi * row + gj];
                Vector3 across = _points[gi * row + Math.Min(gj + 1, Cells)] - _points[gi * row + Math.Max(gj - 1, 0)];
                Vector3 along = _points[Math.Min(gi + 1, Cells) * row + gj] - _points[Math.Max(gi - 1, 0) * row + gj];
                normals[k] = along.Cross(across).Normalized();
                road[k] = new Vector2(RoadOffset(p.X, p.Z), p.Z);
                float mud = River(p.X, p.Z);
                foreach (var (center, radius) in Craters)
                    mud = Mathf.Max(mud, 1 - Mathf.SmoothStep(0.4f, 1, new Vector2(p.X, p.Z).DistanceTo(center) / radius));
                zones[k] = new Vector2(PlazaDistance(p.X, p.Z), mud);
            }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.TexUV] = road;
        arrays[(int)Mesh.ArrayType.TexUV2] = zones;
        arrays[(int)Mesh.ArrayType.Index] = indices;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = _ground });
    }

    private static readonly StandardMaterial3D Gambit = Glowing("1f8f88", "2fe8d4", 0.1f, 0.35f), Ore = Glowing("c08a35", "ff9a1c", 0.16f, 0.75f);
    private static Mesh[]? _shards;

    private static StandardMaterial3D Glowing(string color, string light, float energy, float metal) => new()
    {
        AlbedoColor = new Color(color), Metallic = metal, Roughness = metal > 0.5f ? 0.36f : 0.18f,
        EmissionEnabled = true, Emission = new Color(light), EmissionEnergyMultiplier = energy,
    };

    /// <summary>Cristais em touceiras: o maior no meio, os outros abrindo para fora. A origem fica no chão.</summary>
    private static MultiMeshInstance3D[] Crystal(Random random, Material paint, int clusters, float spread, float scale)
    {
        float Range(float min, float max) => min + (max - min) * random.NextSingle();
        if (_shards == null)
        {
            // Prismas de seis faces com a ponta torta.
            _shards = new Mesh[4];
            for (int v = 0; v < _shards.Length; v++)
            {
                var points = new List<Vector3> { new(Range(-0.15f, 0.15f), 3 + v * 0.4f, Range(-0.15f, 0.15f)) };
                for (int k = 0; k < 6; k++)
                {
                    float a = Mathf.Tau * k / 6 + Range(-0.12f, 0.12f), wide = Range(0.36f, 0.46f);
                    points.Add(new Vector3(Mathf.Cos(a) * wide * 0.8f, -0.4f, Mathf.Sin(a) * wide * 0.8f));
                    points.Add(new Vector3(Mathf.Cos(a) * wide, 2.1f + Range(-0.25f, 0.35f), Mathf.Sin(a) * wide));
                }
                _shards[v] = new HullBuilder().Hull(HullBuilder.Paint.Armor, 0.015f, [.. points]).Build();
            }
        }
        var copies = _shards.Select(_ => new List<Transform3D>()).ToArray();
        for (int cluster = 0; cluster < clusters; cluster++)
        {
            var center = Vector2.FromAngle(cluster * 2.4f) * MathF.Sqrt(cluster / (float)clusters) * spread;
            float big = Range(0.5f, 1) * (1.2f - cluster * 0.05f) * scale;
            for (int i = 0; i < 8; i++)
            {
                float turn = Range(0, Mathf.Tau), lean = i == 0 ? Range(0, 0.12f) : Range(0.25f, 0.85f), size = big * (i == 0 ? 1 : Range(0.25f, 0.7f));
                var at = center + Vector2.FromAngle(-turn + Mathf.Pi / 2) * (i == 0 ? 0 : big * 0.4f);
                var basis = new Basis(Vector3.Up, turn) * new Basis(Vector3.Right, lean) * Basis.FromScale(new Vector3(size, size * Range(0.8f, 1.2f), size));
                copies[random.Next(copies.Length)].Add(new Transform3D(basis, new Vector3(at.X, 0, at.Y)));
            }
        }
        return [.. copies.Select((list, v) =>
        {
            var multi = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = _shards[v], InstanceCount = list.Count };
            for (int i = 0; i < list.Count; i++) multi.SetInstanceTransform(i, list[i]);
            return new MultiMeshInstance3D { Multimesh = multi, MaterialOverride = paint };
        })];
    }

    /// <summary>Jazida de metal: quanto mais rica, maior.</summary>
    public static Node3D BuildDeposit(Deposit deposit)
    {
        var node = new Node3D { Position = new Vector3(deposit.Pos.X, 0, deposit.Pos.Y) };
        foreach (var part in Crystal(new Random((int)(deposit.Pos.X * 100)), Ore, 4 + deposit.Total / 500, 2.6f, 0.62f + deposit.Total / 9000f)) node.AddChild(part);
        return node;
    }

    /// <summary>O gambito, ao lado do templo: ilumina o chão em volta.</summary>
    private void BuildCrystals()
    {
        foreach (var part in Crystal(_random, Gambit, 11, 5, 1.15f))
        {
            part.Position = new Vector3(Crystals.X, HeightAt(Crystals.X, Crystals.Y), Crystals.Y);
            AddChild(part);
        }
        AddChild(new OmniLight3D
        {
            Position = new Vector3(Crystals.X, 2.4f, Crystals.Y), LightColor = new Color("2fe8d4"), LightEnergy = 3, OmniRange = 15, LightSpecular = 0,
        });
    }

    private static Curve Fade()
    {
        var curve = new Curve();
        foreach (var (x, y) in ((float, float)[])[(0, 0), (0.25f, 1), (0.75f, 1), (1, 0)]) curve.AddPoint(new Vector2(x, y));
        return curve;
    }

    private float Range(float min, float max) => min + (max - min) * _random.NextSingle();
}
