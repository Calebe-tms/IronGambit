using System;
using System.Linq;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>Terreno: plano sob a vila, morros baixos e árvores em volta.</summary>
public partial class Terrain : Node3D
{
    private readonly float _size, _cell;
    private readonly Vector2 _flat;
    private readonly bool _meadow;
    private readonly FastNoiseLite _hills = new() { Seed = 11, Frequency = 0.014f, FractalOctaves = 3 };
    private readonly Random _random = new(5);

    /// <summary>Sem mapa, é a praça da arena.</summary>
    /// <param name="meadow">Campo com capim, moitas e estradas de terra em vez de calçamento.</param>
    public Terrain(MapDef? map = null, bool meadow = false)
    {
        _flat = map is null ? new Vector2(66, 54) : new Vector2(map.HalfX + 30, map.HalfY + 30);
        _meadow = meadow;
        _size = Mathf.Max(320, Mathf.Max(_flat.X, _flat.Y) * 2 + 200);
        _cell = _size / 160 < 2.5f ? 2.5f : _size / 160;
    }

    public override void _Ready()
    {
        var ground = GroundMaterial(_meadow ? "field" : "ground");
        if (!_meadow) ground.SetShaderParameter("town_half", _flat - Vector2.One * 4);
        else AddVegetation();
        AddChild(new MeshInstance3D { Mesh = BuildGround(), MaterialOverride = ground });
        var rubble = RockMaterial("rock_boulder_dry", new Color("77736c"));
        var trunk = new StandardMaterial3D { AlbedoColor = new Color("2e241b"), Roughness = 1 };
        Material[] leaves = [RockMaterial("rock_face_03", new Color("46512f")), RockMaterial("rock_boulder_dry", new Color("5c5a34"))];
        var trunkMesh = new CylinderMesh { TopRadius = 0.12f, BottomRadius = 0.28f, Height = 3, RadialSegments = 7 };
        for (int variant = 0; variant < 3; variant++)
        {
            var mesh = BuildRock(variant);
            Scatter(mesh, rubble, 80, 0.06f, 0.16f, Vector2.Zero, _flat, 0);
            var trees = Spots(_flat.X > 100 ? 450 : 120, _flat + Vector2.One * 4,
                new Vector2(Mathf.Max(155, _flat.X + 70), Mathf.Max(150, _flat.Y + 70)));
            Place(trunkMesh, trunk, trees, size => new Vector3(1, 1, 1) * size, size => 1.5f * size);
            Place(mesh, leaves[variant % 2], trees, size => new Vector3(2.2f, 2.8f, 2.2f) * size, size => 4.2f * size);
        }
    }

    /// <summary>Tufos de capim e moitas no campo de jogo; só enfeite, ninguém esbarra neles.</summary>
    private void AddVegetation()
    {
        var tuft = new SurfaceTool();
        tuft.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i < 7; i++)
        {
            float angle = i * 2.4f, reach = 0.08f + i * 0.04f;
            var foot = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * reach;
            var side = new Vector3(-Mathf.Sin(angle), 0, Mathf.Cos(angle)) * 0.05f;
            foreach (var v in (Vector3[])[foot - side, foot + side, foot * 2.2f + Vector3.Up * (0.3f + i % 3 * 0.1f)])
            {
                tuft.SetNormal(Vector3.Up);
                tuft.AddVertex(v);
            }
        }
        var blade = tuft.Commit();
        Material Leaf(string color) => new StandardMaterial3D
        {
            AlbedoColor = new Color(color), Roughness = 1, CullMode = BaseMaterial3D.CullModeEnum.Disabled, MetallicSpecular = 0.1f,
        };
        var area = _flat - Vector2.One * 30;
        foreach (string color in (string[])["56652f", "6b7236", "77703f"])
        {
            var spots = Spots(9000, Vector2.Zero, area);
            Place(blade, Leaf(color), [.. spots.Where(s => new Vector2(s.X, s.Z).Length() > 26)], size => Vector3.One * size, _ => 0, shadows: false);
        }
        var shrub = BuildRock(1);
        var leaves = Leaf("47602a");
        var clumps = Spots(260, Vector2.Zero, area).Where(s => new Vector2(s.X, s.Z).Length() > 45).ToArray();
        Place(shrub, leaves, clumps, size => new Vector3(1.1f, 0.8f, 1.1f) * size, size => 0.2f * size);
    }

    private float HeightAt(float x, float z)
    {
        float outside = new Vector2(Mathf.Max(0, Mathf.Abs(x) - _flat.X), Mathf.Max(0, Mathf.Abs(z) - _flat.Y)).Length();
        return Mathf.SmoothStep(0, 45, outside) * (_hills.GetNoise2D(x, z) * 6 + 2);
    }

    private ArrayMesh BuildGround()
    {
        int n = (int)(_size / _cell);
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i <= n; i++)
            for (int j = 0; j <= n; j++)
            {
                float x = j * _cell - _size / 2, z = i * _cell - _size / 2;
                st.SetUV(new Vector2(x, z));
                st.AddVertex(new Vector3(x, HeightAt(x, z), z));
            }
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                int a = i * (n + 1) + j, b = a + 1, c = a + n + 1, d = c + 1;
                foreach (int index in (int[])[a, b, c, b, d, c]) st.AddIndex(index);
            }
        st.GenerateNormals();
        st.GenerateTangents();
        return st.Commit();
    }

    public static Texture2D Texture(string name) => GD.Load<Texture2D>($"res://assets/polyhaven/{name}.jpg");

    private static ShaderMaterial GroundMaterial(string shader)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>($"res://game/{shader}.gdshader") };
        material.SetShaderParameter("dirt_albedo", Texture("gravelly_sand_diffuse"));
        material.SetShaderParameter("dirt_normal", Texture("gravelly_sand_nor_gl"));
        material.SetShaderParameter("stone_albedo", Texture("rock_boulder_dry_diffuse"));
        material.SetShaderParameter("noise", new NoiseTexture2D
        {
            Width = 512, Height = 512, Seamless = true, GenerateMipmaps = true,
            Noise = new FastNoiseLite { Seed = 3, Frequency = 0.012f, FractalOctaves = 5 },
        });
        return material;
    }

    private static StandardMaterial3D RockMaterial(string file, Color color) => new()
    {
        AlbedoColor = color, AlbedoTexture = Texture($"{file}_diffuse"),
        NormalEnabled = true, NormalScale = 1.2f, NormalTexture = Texture($"{file}_nor_gl"),
        Roughness = 0.95f, MetallicSpecular = 0.2f, Uv1Triplanar = true, Uv1WorldTriplanar = true, Uv1Scale = Vector3.One * 0.22f,
    };

    /// <summary>Esfera deformada por ruído em camadas, com degraus que lembram rocha sedimentar.</summary>
    private static ArrayMesh BuildRock(int variant)
    {
        var shape = new FastNoiseLite { Seed = 20 + variant, Frequency = 0.8f, FractalOctaves = 2 };
        var detail = new FastNoiseLite { Seed = 40 + variant, Frequency = 2.6f, FractalOctaves = 4, FractalType = FastNoiseLite.FractalTypeEnum.Ridged };
        var arrays = new SphereMesh { Radius = 1, Height = 2, RadialSegments = 40, Rings = 22 }.GetMeshArrays();
        var vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        foreach (int i in arrays[(int)Mesh.ArrayType.Index].AsInt32Array())
        {
            Vector3 p = vertices[i];
            Vector3 v = p * (1 + shape.GetNoise3Dv(p) * 0.8f + detail.GetNoise3Dv(p) * 0.13f);
            float y = Mathf.Min(v.Y, 0.65f + v.Y * 0.08f) * 0.85f; // topo achatado
            y = Mathf.Lerp(y, Mathf.Round(y * 5) / 5, 0.45f); // camadas
            st.AddVertex(new Vector3(v.X, y, v.Z));
        }
        st.GenerateNormals();
        return st.Commit();
    }

    /// <summary>Espalha pedras fora do retângulo inner e dentro do outer.</summary>
    private void Scatter(Mesh mesh, Material material, int count, float minSize, float maxSize, Vector2 inner, Vector2 outer, float sink)
    {
        var spots = Spots(count, inner, outer);
        for (int i = 0; i < count; i++) spots[i] = spots[i] with { Size = Range(minSize, maxSize) };
        Place(mesh, material, spots, size => new Vector3(size, size, size), size => -size * sink);
    }

    private (float X, float Z, float Turn, float Size)[] Spots(int count, Vector2 inner, Vector2 outer)
    {
        var spots = new (float X, float Z, float Turn, float Size)[count];
        for (int i = 0; i < count; i++)
        {
            float x, z;
            do
            {
                x = Range(-outer.X, outer.X);
                z = Range(-outer.Y, outer.Y);
            } while (Mathf.Abs(x) < inner.X && Mathf.Abs(z) < inner.Y);
            spots[i] = (x, z, Range(0, Mathf.Tau), Range(0.8f, 1.3f));
        }
        return spots;
    }

    private void Place(Mesh mesh, Material material, (float X, float Z, float Turn, float Size)[] spots,
        Func<float, Vector3> scale, Func<float, float> lift, bool shadows = true)
    {
        var multi = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = spots.Length };
        for (int i = 0; i < spots.Length; i++)
        {
            var (x, z, turn, size) = spots[i];
            var basis = new Basis(Vector3.Up, turn) * Basis.FromScale(scale(size));
            multi.SetInstanceTransform(i, new Transform3D(basis, new Vector3(x, HeightAt(x, z) + lift(size), z)));
        }
        AddChild(new MultiMeshInstance3D
        {
            Multimesh = multi, MaterialOverride = material,
            CastShadow = shadows ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    private float Range(float min, float max) => min + (max - min) * _random.NextSingle();
}
