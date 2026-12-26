using System;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>Cenário decorativo: plano na área de combate, dunas e rochas em volta.</summary>
public partial class Desert : Node3D
{
    private const float Size = 320, Cell = 2.5f;
    private readonly Vector2 _flat;
    private readonly MapDef? _map;
    private readonly FastNoiseLite _dunes = new() { Seed = 11, Frequency = 0.014f, FractalOctaves = 3 };
    private readonly Random _random = new(5);

    /// <summary>Sem mapa, é o campo aberto dos testes e do laboratório.</summary>
    public Desert(MapDef? map = null)
    {
        _map = map;
        _flat = map is null ? new Vector2(38, 26) : new Vector2(map.HalfX + 16, map.HalfY + 16);
    }

    public override void _Ready()
    {
        var sand = SandMaterial();
        AddChild(new MeshInstance3D { Mesh = BuildGround(), MaterialOverride = sand });
        Material[] rocks = [RockMaterial("rock_boulder_dry"), RockMaterial("rock_face_03")];
        for (int variant = 0; variant < 3; variant++)
        {
            var mesh = BuildRock(variant);
            var rock = rocks[variant % 2];
            Scatter(mesh, rock, 60, 0.08f, 0.22f, Vector2.Zero, _flat, 0);
            Scatter(mesh, rock, 40, 0.8f, 3f, _flat, _flat + new Vector2(52, 54), 0.25f);
            Scatter(mesh, rock, 10, 8, 20, _flat + new Vector2(47, 49), new Vector2(155, 145), 0.2f);
        }
        if (_map == null) return;
        AddObstacles(_map, rocks);
        Scenery.PaintGround(sand, _map);
        AddChild(new Scenery(_map));
    }

    /// <summary>Formações rochosas que correspondem aos obstáculos da simulação.</summary>
    private void AddObstacles(MapDef map, Material[] rocks)
    {
        ArrayMesh[] shapes = [BuildRock(0), BuildRock(1), BuildRock(2)];
        ArrayMesh pebble = BuildRock(1);
        foreach (var o in map.Obstacles)
        {
            if (o.Kind is ObstacleKind.Wreck or ObstacleKind.Pylon) continue;
            bool mesa = o.Kind == ObstacleKind.Mesa;
            float height = o.Radius * (mesa ? Range(1f, 1.35f) : 0.85f);
            var basis = new Basis(Vector3.Up, Range(0, Mathf.Tau)) * Basis.FromScale(new Vector3(o.Radius, height, o.Radius));
            AddChild(new MeshInstance3D
            {
                Mesh = shapes[_random.Next(3)], MaterialOverride = rocks[mesa ? 1 : 0],
                Transform = new Transform3D(basis, new Vector3(o.X, height * 0.25f, o.Y)),
            });
            // Pedras soltas ao pé da formação.
            for (int i = 0; i < (mesa ? 7 : 3); i++)
            {
                float angle = Range(0, Mathf.Tau), size = o.Radius * Range(0.1f, 0.24f);
                AddChild(new MeshInstance3D
                {
                    Mesh = pebble, MaterialOverride = rocks[0],
                    Transform = new Transform3D(new Basis(Vector3.Up, Range(0, Mathf.Tau)).Scaled(Vector3.One * size),
                        new Vector3(o.X + Mathf.Cos(angle) * o.Radius * 0.92f, size * 0.3f, o.Y + Mathf.Sin(angle) * o.Radius * 0.92f)),
                });
            }
        }
    }

    private float HeightAt(float x, float z)
    {
        float outside = new Vector2(Mathf.Max(0, Mathf.Abs(x) - _flat.X), Mathf.Max(0, Mathf.Abs(z) - _flat.Y)).Length();
        return Mathf.SmoothStep(0, 45, outside) * (_dunes.GetNoise2D(x, z) * 9 + 4);
    }

    private ArrayMesh BuildGround()
    {
        int n = (int)(Size / Cell);
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i <= n; i++)
            for (int j = 0; j <= n; j++)
            {
                float x = j * Cell - Size / 2, z = i * Cell - Size / 2;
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

    private static ShaderMaterial SandMaterial()
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/ground.gdshader") };
        foreach (var (slot, file) in ((string, string)[])[("gravel", "gravelly_sand"), ("sand", "coast_sand_01"), ("rock", "rock_face_03")])
        {
            material.SetShaderParameter($"{slot}_albedo", Texture($"{file}_diffuse"));
            material.SetShaderParameter($"{slot}_normal", Texture($"{file}_nor_gl"));
            material.SetShaderParameter($"{slot}_arm", Texture($"{file}_arm"));
        }
        material.SetShaderParameter("tint", new Color("b5a196"));
        material.SetShaderParameter("noise", new NoiseTexture2D
        {
            Width = 512, Height = 512, Seamless = true, GenerateMipmaps = true,
            Noise = new FastNoiseLite { Seed = 3, Frequency = 0.012f, FractalOctaves = 5 },
        });
        return material;
    }

    private static StandardMaterial3D RockMaterial(string file) => new()
    {
        AlbedoColor = new Color("96796a"), AlbedoTexture = Texture($"{file}_diffuse"),
        NormalEnabled = true, NormalScale = 1.2f, NormalTexture = Texture($"{file}_nor_gl"),
        RoughnessTexture = Texture($"{file}_arm"), RoughnessTextureChannel = BaseMaterial3D.TextureChannel.Green,
        AOEnabled = true, AOTexture = Texture($"{file}_arm"), AOTextureChannel = BaseMaterial3D.TextureChannel.Red,
        MetallicSpecular = 0.3f, Uv1Triplanar = true, Uv1WorldTriplanar = true, Uv1Scale = Vector3.One * 0.22f,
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

    /// <summary>Espalha rochas fora do retângulo inner e dentro do outer.</summary>
    private void Scatter(Mesh mesh, Material material, int count, float minSize, float maxSize, Vector2 inner, Vector2 outer, float sink)
    {
        var multi = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = count };
        for (int i = 0; i < count; i++)
        {
            float x, z;
            do
            {
                x = Range(-outer.X, outer.X);
                z = Range(-outer.Y, outer.Y);
            } while (Mathf.Abs(x) < inner.X && Mathf.Abs(z) < inner.Y);
            float size = Range(minSize, maxSize);
            var basis = new Basis(Vector3.Up, Range(0, Mathf.Tau)).Scaled(new Vector3(size * Range(0.8f, 1.3f), size, size));
            multi.SetInstanceTransform(i, new Transform3D(basis, new Vector3(x, HeightAt(x, z) - size * sink, z)));
        }
        AddChild(new MultiMeshInstance3D { Multimesh = multi, MaterialOverride = material });
    }

    private float Range(float min, float max) => min + (max - min) * _random.NextSingle();
}
