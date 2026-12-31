using System;
using System.Linq;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>
/// O miúdo que dá cara a cada canto e quebra a repetição: sucata onde caíram naves, canos na mineração, colunas
/// quebradas nas ruínas, galhos secos no campo. Tudo baixo, só cenário; as cargas da base barram o caminho.
/// </summary>
public partial class SampleGround
{
    private Mesh Scrap(HullBuilder.Paint paint, float size)
    {
        var plate = new HullBuilder();
        plate.Hull(paint, 0.06f,
            [.. new[] { -0.1f, 0.1f }.SelectMany(y => new[] { new Vector3(-size, y, -size * Range(0.3f, 0.7f)), new Vector3(size * Range(0.3f, 1), y, -size * 0.6f), new Vector3(size, y, size * Range(0.2f, 0.7f)), new Vector3(-size * Range(0.2f, 0.8f), y, size * 0.8f) })]);
        return plate.Build();
    }

    private ShaderMaterial Rust(Color tint)
    {
        var material = Shaded("amostra_peca");
        material.SetShaderParameter("albedo_map", Texture("green_metal_rust_diffuse"));
        material.SetShaderParameter("normal_map", Texture("green_metal_rust_nor_gl"));
        material.SetShaderParameter("arm_map", Texture("green_metal_rust_arm"));
        Color c = tint.SrgbToLinear();
        material.SetShaderParameter("tint", new Vector3(c.R, c.G, c.B));
        material.SetShaderParameter("own_color", 0.35f);
        material.SetShaderParameter("soil_on_top", 0.45f);
        material.SetShaderParameter("rooted", 0.4f);
        return material;
    }

    private void BuildDetails()
    {
        Mesh[] scrap = [.. Enumerable.Range(0, 6).Select(i => Scrap(i % 2 == 0 ? HullBuilder.Paint.Armor : HullBuilder.Paint.Steel, 1 + i * 0.2f))];
        Mesh[] pipes = [.. Enumerable.Range(1, 8).Select(i => Model($"modular_industrial_pipes_01_pipe0{i}"))];
        Mesh[] stones = [.. "abcde".Select(c => Model($"namaqualand_stones_01_{c}"))];
        Mesh barrier = Model("concrete_road_barrier");
        var column = new CylinderMesh { TopRadius = 0.45f, BottomRadius = 0.55f, Height = 3.2f, RadialSegments = 9 };
        var rock = Scan("namaqualand_boulder_02", 0.6f, 0.5f);
        var pebble = Scan("namaqualand_rocks_01", 0.4f, 0.25f);
        var wood = Scan("dead_quiver_trunk", 0.4f, 0.4f);
        // Metal enferrujado no mesmo material das pedras: pega a cor do chão e some na névoa.
        var rust = Rust(new Color("6f6359"));
        var hull = Rust(new Color("8b9096"));
        var concrete = Scan("concrete_road_barrier", 0.4f, 0.4f);

        bool Free(Vector2 p) => !_land!.Blocked(S(p)) && !BuiltGround(S(p), 8) && !NearLandmark(S(p), 16) && Marked(Mark.Trail, p) < 0.3f;
        Vector2 Near(Vector2 at, float reach) => at + Vector2.FromAngle(Range(0, Mathf.Tau)) * Range(0, reach);

        foreach (var patch in _land!.Patches)
        {
            // Montes, não pó espalhado: cada monte tem um centro e o que se soltou dele.
            for (int heap = 0; heap < patch.Radius / 7; heap++)
            {
                Vector2 center = Near(V(patch.At), patch.Radius);
                if (!Free(center)) continue;
                for (int i = _random.Next(4, 11); i > 0; i--)
                {
                    var at = Near(center, 7);
                    if (!Free(at)) continue;
                    switch (patch.Kind)
                    {
                        case "naves":
                            Set(Pick(scrap), _random.Next(3) == 0 ? rust : hull, at, Range(0.8f, 3), 0.35f, 0.6f, 1, Range(0.6f, 0.9f));
                            break;
                        case "mina":
                            if (i % 4 == 0) Set(barrier, concrete, at, Range(2, 2.8f), 0.1f, 0.2f);
                            else Set(Pick(pipes), rust, at, Range(1.2f, 3.2f), 0.3f, 1.3f);
                            break;
                        case "ruinas":
                            // Colunas tombadas e pedaços delas.
                            Set(column, rock, at, Range(0.8f, 1.4f), Range(0.05f, 0.4f), i % 3 == 0 ? 1.5f : 0.2f, Range(0.4f, 1.2f), Range(0.9f, 1.15f));
                            break;
                        default:
                            Set(Pick(stones), pebble, at, Range(0.8f, 2.6f), 0.25f, 0.4f, 1, Range(0.8f, 1.05f));
                            break;
                    }
                }
            }
        }
        // Pelo campo todo: cascalho e, de longe em longe, um tronco seco.
        for (int i = 0; i < 2600; i++)
        {
            var center = new Vector2(Range(-700, 700), Range(-700, 700));
            if (!Free(center)) continue;
            for (int j = _random.Next(3, 9); j > 0; j--)
            {
                var at = Near(center, 4);
                if (Free(at)) Set(Pick(stones), pebble, at, Range(0.25f, 0.9f), 0.25f, 0.4f, 1, Range(0.75f, 1.1f));
            }
            if (i % 7 == 0) Set(Model(i % 14 == 0 ? "dead_quiver_trunk" : "dead_quiver_branch_01"), wood, Near(center, 5), Range(1.8f, 4), 0.12f, 0.2f);
        }
        BuildYard();
    }

    /// <summary>Dentro da muralha: o pátio de pouso e as pilhas de carga.</summary>
    private void BuildYard()
    {
        var metal = _neutral.Structure;
        foreach (var cargo in _land!.Cargo)
        {
            var stack = new HullBuilder();
            foreach (var (x, y, z, paint) in ((float, float, float, HullBuilder.Paint)[])[(-1.3f, 0, 0, HullBuilder.Paint.Armor), (1.3f, 0, 0.3f, HullBuilder.Paint.Steel), (-0.2f, 1.7f, 0.1f, HullBuilder.Paint.Accent)])
                stack.Hull(paint, 0.12f, [.. new[] { x - 1.15f, x + 1.15f }.SelectMany(a => new[] { y, y + 1.6f }.SelectMany(b => new[] { new Vector3(a, b, z - 1.6f), new Vector3(a, b, z + 1.6f) }))]);
            AddChild(new MeshInstance3D { Mesh = stack.Build(), MaterialOverride = _look.Structure, Position = On(V(cargo)), Rotation = new Vector3(0, Range(-0.3f, 0.3f), 0) });
        }
        Vector2 pad = V(_land.Base) + new Vector2(32, -46);
        AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 13, BottomRadius = 13.5f, Height = 0.16f, RadialSegments = 8 }, Position = On(pad, 0.05f),
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("2c2d2f"), Roughness = 0.75f, Metallic = 0.2f },
        });
        AddChild(new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 9.2f, OuterRadius = 9.8f }, MaterialOverride = Glowing(_look.Color, 1.2f), Position = On(pad, 0.1f), Scale = new Vector3(1, 0.1f, 1) });
        foreach (float side in (float[])[-2.6f, 2.6f])
            AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.9f, 0.06f, 9) }, MaterialOverride = Glowing(new Color("d8d4c8"), 0.35f), Position = On(pad + new Vector2(side, 0), 0.16f) });
        AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(5.2f, 0.06f, 0.9f) }, MaterialOverride = Glowing(new Color("d8d4c8"), 0.35f), Position = On(pad, 0.16f) });
    }
}
