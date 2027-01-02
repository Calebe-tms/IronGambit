using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>Rochas, paredões e plantas do deserto. As cópias são desenhadas em grupos, por região do mapa.</summary>
public partial class DesertMap
{
    private const float Region = 60;
    private const string Models = "res://assets/cenario/deserto/";

    private readonly record struct PropGroup(Mesh Mesh, Material Material, Vector2I Region, float Reach);
    private readonly Dictionary<PropGroup, List<(Transform3D At, Color Tint)>> _props = [];
    private readonly Dictionary<Vector2I, List<(MultiMesh Multi, Transform3D[] Copies)>> _placed = [];
    private readonly List<(MultiMesh Multi, int Index, Transform3D At)> _cleared = [];
    private readonly List<(MeshInstance3D Node, float Phase)> _tumbleweeds = [];

    /// <summary>Cor da rocha e quanto dela cobre a cor original (0 a 1).</summary>
    private static Color Tint(string color, float strength) => new Color(color).SrgbToLinear() with { A = 1 - strength };
    private static readonly Color[] Red = [Tint("a5593a", 0.7f), Tint("8f4a30", 0.75f), Tint("b87046", 0.65f)];
    private static readonly Color[] Mixed =
        [.. Red, Tint("c99a62", 0.6f), Tint("d3b88c", 0.7f), Tint("5a4c46", 0.8f), Tint("ffffff", 0)];

    private static Mesh Model(string name) => GD.Load<Mesh>($"{Models}{name}.res");

    private ShaderMaterial Scan(string name, float dust, bool leaf = false, float brightness = 1)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>(leaf ? "res://game/mapa/scan_leaf.gdshader" : "res://game/mapa/scan.gdshader") };
        material.SetShaderParameter("albedo_map", GD.Load<Texture2D>($"{Models}{name}_diff_1k.jpg"));
        material.SetShaderParameter("normal_map", GD.Load<Texture2D>($"{Models}{name}_nor_gl_1k.jpg"));
        material.SetShaderParameter("arm_map", GD.Load<Texture2D>($"{Models}{name}_arm_1k.jpg"));
        if (leaf) material.SetShaderParameter("alpha_map", GD.Load<Texture2D>($"{Models}{name}_alpha_1k.png"));
        material.SetShaderParameter("noise", _noise);
        material.SetShaderParameter("dust", dust);
        material.SetShaderParameter("brightness", brightness);
        return material;
    }

    /// <summary>Material das peças feitas por código.</summary>
    private ShaderMaterial Built(string texture, string tint, float original = 0, float scale = 0.2f, float dust = 0.8f, float metal = 0, float rough = 0.9f)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/mapa/built.gdshader") };
        material.SetShaderParameter("albedo_map", Texture($"{texture}_diffuse"));
        material.SetShaderParameter("normal_map", Texture($"{texture}_nor_gl"));
        material.SetShaderParameter("noise", _noise);
        material.SetShaderParameter("tint", new Color(tint));
        foreach (var (name, value) in ((string, float)[])[("original", original), ("scale", scale), ("dust", dust), ("metal", metal), ("rough", rough)])
            material.SetShaderParameter(name, value);
        return material;
    }

    /// <summary>Guarda uma cópia; <paramref name="reach"/> é a distância em que ela some (0: nunca).</summary>
    private void Put(Mesh mesh, Material material, Transform3D at, Color tint, float reach = 0)
    {
        var region = new Vector2I(Mathf.FloorToInt(at.Origin.X / Region), Mathf.FloorToInt(at.Origin.Z / Region));
        var key = new PropGroup(mesh, material, region, reach);
        if (!_props.TryGetValue(key, out var list)) _props[key] = list = [];
        list.Add((at, tint));
    }

    /// <summary>Apoia a cópia no chão, afundada em parte do tamanho.</summary>
    private void Drop(Mesh mesh, Material material, Vector2 at, float size, float sink, Color tint, float tilt = 0.15f, float reach = 0, float squash = 0)
    {
        var basis = new Basis(Vector3.Up, Range(0, Mathf.Tau)) * new Basis(Vector3.Right, Range(-tilt, tilt)) * new Basis(Vector3.Back, Range(-tilt, tilt))
            * Basis.FromScale(new Vector3(1, 1 + Range(-squash, squash), 1) * size);
        Put(mesh, material, new Transform3D(basis, new Vector3(at.X, HeightAt(at.X, at.Y) - size * sink, at.Y)), tint, reach);
    }

    private void FlushProps()
    {
        foreach (var (group, copies) in _props)
        {
            var multi = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = group.Mesh, InstanceCount = copies.Count,
            };
            // A origem fica no meio da região, para a distância e os níveis de detalhe valerem para o grupo.
            var middle = new Vector3((group.Region.X + 0.5f) * Region, 0, (group.Region.Y + 0.5f) * Region);
            for (int i = 0; i < copies.Count; i++)
            {
                copies[i] = (copies[i].At with { Origin = copies[i].At.Origin - middle }, copies[i].Tint);
                multi.SetInstanceTransform(i, copies[i].At);
                multi.SetInstanceColor(i, copies[i].Tint);
            }
            if (!_placed.TryGetValue(group.Region, out var here)) _placed[group.Region] = here = [];
            here.Add((multi, [.. copies.Select(c => c.At)]));
            AddChild(new MultiMeshInstance3D
            {
                Multimesh = multi, MaterialOverride = group.Material, Position = middle,
                VisibilityRangeEnd = group.Reach, VisibilityRangeEndMargin = group.Reach * 0.1f,
                CastShadow = group.Reach is > 0 and < 130 ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On,
            });
        }
        _props.Clear();
    }

    /// <summary>Tira plantas e pedras soltas de um retângulo, para uma construção caber ali.</summary>
    public void Clear(Vector2 at, Vector2 half)
    {
        var area = new Rect2(at - half, half * 2);
        for (int x = Mathf.FloorToInt(area.Position.X / Region); x <= Mathf.FloorToInt(area.End.X / Region); x++)
            for (int z = Mathf.FloorToInt(area.Position.Y / Region); z <= Mathf.FloorToInt(area.End.Y / Region); z++)
            {
                if (!_placed.TryGetValue(new Vector2I(x, z), out var groups)) continue;
                var middle = new Vector2(x + 0.5f, z + 0.5f) * Region;
                foreach (var (multi, copies) in groups)
                    for (int i = 0; i < copies.Length; i++)
                    {
                        var p = copies[i].Origin;
                        if (!area.HasPoint(new Vector2(p.X, p.Z) + middle)) continue;
                        multi.SetInstanceTransform(i, new Transform3D(Basis.FromScale(Vector3.One * 0.0001f), p + Vector3.Down * 5));
                        _cleared.Add((multi, i, copies[i]));
                    }
            }
    }

    /// <summary>Partida nova: volta tudo o que as construções tiraram.</summary>
    public void Restore()
    {
        foreach (var (multi, index, at) in _cleared) multi.SetInstanceTransform(index, at);
        _cleared.Clear();
    }

    private float Steepness(Vector2 p) =>
        Mathf.Abs(HeightAt(p.X + 1, p.Y) - HeightAt(p.X - 1, p.Y)) + Mathf.Abs(HeightAt(p.X, p.Y + 1) - HeightAt(p.X, p.Y - 1));

    /// <summary>Longe do piso antigo, do templo, da estrada, da nave, do posto, do gambito e dos montes de pedra.</summary>
    private bool Free(Vector2 at, float margin)
    {
        if (PlazaDistance(at.X, at.Y) <= margin + 4 || (Mathf.Abs(at.X - Temple.X) < 22 && at.Y - Temple.Y < -40)
            || (at.Y > 25 && Mathf.Abs(RoadOffset(at.X, at.Y)) < 5 + margin)
            || at.DistanceTo(Ship) <= 14 + margin || at.DistanceTo(Outpost) <= 12 + margin || at.DistanceTo(Crystals) <= 6 + margin) return false;
        foreach (var o in _map.Boulders)
        {
            float dx = at.X - o.X, dz = at.Y - o.Y;
            if (dx * dx + dz * dz < o.Radius * o.Radius) return false;
        }
        return true;
    }

    /// <summary>Um ponto qualquer do círculo.</summary>
    private Vector2 Spot(float reach) => Vector2.FromAngle(Range(0, Mathf.Tau)) * MathF.Sqrt(_random.NextSingle()) * reach;

    private T Pick<T>(IReadOnlyList<T> list) => list[_random.Next(list.Count)];

    /// <summary>Paredões escaneados encostados nas encostas, um ao lado do outro, com a frente para o vale.</summary>
    private void BuildCliffs()
    {
        var mesh = Model("namaqualand_cliff_01");
        var material = Scan("namaqualand_cliff_01", 0.9f, brightness: 1.25f);
        var placed = new List<Vector3>();
        int span = (int)(_reach / 1.5f) + 40;
        // Todos os pontos com a distância até a rocha, uma vez só para as três fileiras.
        var near = Enumerable.Range(-span, span * 2 + 1).AsParallel().AsOrdered().SelectMany(i => Enumerable.Range(-span, span * 2 + 1).Select(j =>
        {
            float x = i * 1.5f, z = j * 1.5f;
            return new Vector3(x, z, Rim(x, z) < 45 ? WallDistance(x, z) : -99);
        }).Where(p => p.Z is > 0 and < 26)).ToArray();
        foreach (var (line, low, high, spacing) in ((float, float, float, float)[])[(1.2f, 1.65f, 2.2f, 9), (11.6f, 1.6f, 2.3f, 11), (25, 1.7f, 2.6f, 13)])
        {
            var spots = near.Where(n => Mathf.Abs(n.Z - line) < 0.9f).Select(n => new Vector2(n.X, n.Y));
            foreach (var at in spots.OrderBy(_ => _random.Next()).ToArray())
            {
                if (placed.Any(p => Mathf.Abs(p.Z - line) < 1 && new Vector2(p.X, p.Y).DistanceTo(at) < spacing)) continue;
                const float d = 2.5f;
                var uphill = new Vector2(WallDistance(at.X + d, at.Y) - WallDistance(at.X - d, at.Y), WallDistance(at.X, at.Y + d) - WallDistance(at.X, at.Y - d)).Normalized();
                if (uphill == Vector2.Zero) continue;
                placed.Add(new Vector3(at.X, at.Y, line));
                var foot = at - uphill * 5;
                var center = at - uphill * 1.5f;
                if ((Mathf.Abs(center.X - Temple.X) < 24 && center.Y - Temple.Y is > -73 and < -38)
                    || (center.Y > _reach - 30 && Mathf.Abs(RoadOffset(center.X, center.Y)) < 28)) continue;
                // Só onde a rocha atrás cobre o avesso do modelo, que é uma casca aberta.
                float bottom = HeightAt(foot.X, foot.Y);
                var aside = new Vector2(-uphill.Y, uphill.X) * 4.5f;
                if (new[] { Vector2.Zero, aside, -aside }.Any(o => HeightAt(center.X + uphill.X * 6 + o.X, center.Y + uphill.Y * 6 + o.Y) < bottom + 6)) continue;
                float size = Range(low, high);
                var basis = new Basis(Vector3.Up, Mathf.Atan2(-uphill.X, -uphill.Y) + Range(-0.15f, 0.15f))
                    * Basis.FromScale(new Vector3(size * (_random.Next(2) == 0 ? 1 : 1.15f), Range(1.62f, 1.8f), size)); // a altura do patamar esconde o avesso
                Put(mesh, material, new Transform3D(basis, new Vector3(center.X, HeightAt(foot.X, foot.Y) - 0.3f, center.Y)), Pick(Red));
            }
        }
        BuildArch();
    }

    /// <summary>Arco natural por cima da estrada, no desfiladeiro.</summary>
    private void BuildArch()
    {
        const float radius = 14;
        float z = _reach + 24;
        FastNoiseLite shape = Noise(41, 0.12f, 3);
        const int along = 40, around = 26;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 Point(int i, int j)
        {
            float t = Mathf.Lerp(-0.25f, Mathf.Pi + 0.25f, i / (float)along), a = Mathf.Tau * (j % around) / around;
            var outward = new Vector3(Mathf.Cos(t), Mathf.Sin(t) * 0.95f, 0);
            float thick = 2.1f + Mathf.Pow(Mathf.Abs(Mathf.Cos(t)), 1.5f) * 3.4f;
            var p = outward * radius + (outward.Normalized() * Mathf.Cos(a) * 0.9f + Vector3.Back * Mathf.Sin(a) * 1.25f) * thick;
            return p + new Vector3(shape.GetNoise3Dv(p), shape.GetNoise3Dv(p + Vector3.One * 40), shape.GetNoise3Dv(p - Vector3.One * 40)) * 2.4f;
        }
        for (int i = 0; i <= along; i++)
            for (int j = 0; j < around; j++) st.AddVertex(Point(i, j));
        for (int i = 0; i < along; i++)
            for (int j = 0; j < around; j++)
            {
                int a = i * around + j, b = i * around + (j + 1) % around, c = a + around, d = b + around;
                foreach (int index in (ReadOnlySpan<int>)[a, b, c, b, d, c]) st.AddIndex(index);
            }
        st.GenerateNormals();
        AddChild(new MeshInstance3D
        {
            Mesh = st.Commit(), MaterialOverride = _stone, Position = new Vector3(RoadX(z), -1, z), RotationDegrees = new Vector3(0, -22, 0),
        });
    }

    private void ScatterRocks()
    {
        (Mesh Mesh, Material Material, float Size)[] big =
        [
            (Model("namaqualand_boulder_02"), Scan("namaqualand_boulder_02", 0.7f), 1),
            (Model("namaqualand_boulder_03"), Scan("namaqualand_boulder_03", 0.7f), 0.9f),
            (Model("namaqualand_boulder_05"), Scan("namaqualand_boulder_05", 0.7f), 1.9f),
        ];
        var loose = Scan("namaqualand_boulders_01", 0.6f);
        var small = Scan("namaqualand_rocks_01", 0.4f);
        var pebble = Scan("namaqualand_stones_01", 0);
        Mesh[] medium = [Model("namaqualand_rocks_01_a"), Model("namaqualand_rocks_01_b")];
        Mesh[] little = [.. "abcd".Select(c => Model($"namaqualand_rocks_02_{c}"))];
        Mesh[] tiny = [.. "bcde".Select(c => Centered(Model($"namaqualand_stones_01_{c}")))];

        // Os montes que barram o caminho: uma pedra do tamanho do círculo da simulação, com outras encostadas.
        foreach (var o in _map.Boulders)
        {
            var center = At(o.Pos);
            var tint = Pick(Mixed);
            var kind = Pick(big);
            var box = kind.Mesh.GetAabb().Size;
            float fit = o.Radius * 2 / Mathf.Max(box.X, box.Z);
            Drop(kind.Mesh, kind.Material, center, fit * 0.95f, 0.06f, tint, 0.1f, squash: 0.2f);
            for (int i = 0; i < 7; i++)
            {
                var at = center + Vector2.FromAngle(Range(0, Mathf.Tau)) * o.Radius * Range(0.75f, 1.15f);
                if (i < 3) Drop(kind.Mesh, kind.Material, at, fit * Range(0.25f, 0.45f), 0.06f, tint, 0.4f);
                else Drop(Pick(medium), loose, at, Range(0.8f, 2.2f), 0.03f, tint, 0.4f, 190);
            }
        }
        // Grupos em cima dos paredões e das mesetas, e pedras menores ao pé deles.
        for (int group = 0; group < (int)(2600 * _map.Grow); group++)
        {
            var center = Spot(_reach + 90);
            float wall = WallDistance(center.X, center.Y);
            bool inside = wall < 0.5f;
            if (wall < -2.5f || !Free(center, 1.5f) || Steepness(center) > 1.6f) continue;
            float size = Range(0.6f, 1.5f) * (inside ? 0.6f : 1.7f);
            var tint = Pick(Mixed);
            var kind = Pick(big);
            Drop(kind.Mesh, kind.Material, center, size * kind.Size, 0.08f, tint, squash: 0.2f);
            int around = _random.Next(4, 11);
            for (int i = 0; i < around; i++)
            {
                var at = center + Vector2.FromAngle(Range(0, Mathf.Tau)) * Range(size * 1.2f, size * 4);
                if (_random.Next(3) == 0) Drop(kind.Mesh, kind.Material, at, size * kind.Size * Range(0.2f, 0.45f), 0.06f, tint, 0.4f);
                else Drop(Pick(medium), loose, at, size * Range(0.8f, 2.6f), 0.03f, tint, 0.4f, 170);
            }
        }
        // Pedras e cascalho pelo chão do vale; mais ao pé da parede.
        for (int i = 0; i < (int)(52000 * Dense); i++)
        {
            var at = Spot(_reach + 2);
            float wall = WallDistance(at.X, at.Y);
            if (wall > 0 || (wall < -9 && i % 2 != 0) || !(PlazaDistance(at.X, at.Y) > 0 || i % 5 == 0)) continue;
            if (i % 3 == 0) Drop(Pick(little), small, at, Range(1.2f, 4.2f), 0.02f, Pick(Mixed), 0.5f, 125);
            else Drop(Pick(tiny), pebble, at, Range(1.5f, 4.5f), 0.01f, Pick(Mixed), 0.5f, 80);
        }
    }

    /// <summary>As pedrinhas vêm lado a lado no mesmo arquivo; aqui cada uma vai para a origem.</summary>
    private static Mesh Centered(Mesh mesh)
    {
        var middle = mesh.GetAabb().GetCenter() with { Y = 0 };
        var st = new SurfaceTool();
        st.AppendFrom(mesh, 0, new Transform3D(Basis.Identity, -middle));
        return st.Commit();
    }

    /// <summary>Quanto mais chão, mais pedra e mato, sem chegar a encher na mesma proporção.</summary>
    private float Dense => 1 + (_map.Grow * _map.Grow - 1) * 0.7f;

    private void BuildPlants()
    {
        var tall = new List<Vector2>(); // árvores e cactos não nascem uns nos outros
        var natural = Tint("ffffff", 0);
        var quiver = Scan("quiver_tree_02", 0.15f);
        var trunk = Scan("dead_quiver_trunk", 0.2f);
        var branch = Scan("dead_quiver_branch_01", 0.2f);
        var bush = Scan("wild_rooibos_bush", 0, leaf: true, brightness: 1.5f);
        var shrub = Scan("shrub_03", 0, leaf: true);
        Mesh tree = Model("quiver_tree_02"), dead = Model("dead_quiver_trunk"), stick = Model("dead_quiver_branch_01");
        Mesh[] bushes = [.. "abcd".Select(c => Model($"wild_rooibos_bush_{c}"))], shrubs = [.. "abcd".Select(c => Centered(Model($"shrub_03_{c}")))];

        Sow((int)(150 * Dense), _reach + 60, 3, spacing: 5, plant: at => Drop(tree, quiver, at, Range(2.6f, 4.6f), 0.02f, natural, 0.08f));
        Sow((int)(120 * Dense), _reach + 40, 2, spacing: 4, plant: at => Drop(dead, trunk, at, Range(1.3f, 2.4f), 0.05f, natural, _random.Next(2) == 0 ? 0.2f : 1.5f));
        Sow((int)(420 * Dense), _reach, 1, at => Drop(stick, branch, at, Range(2, 4), 0.02f, natural, 1.2f, 125));
        Sow((int)(2000 * Dense), _reach + 50, 1, at =>
        {
            for (int i = _random.Next(1, 4); i > 0; i--)
                Drop(Pick(bushes), bush, at + Vector2.FromAngle(Range(0, Mathf.Tau)) * Range(0.4f, 2), Range(1.6f, 3.4f), 0.01f, Tint("a08a58", 0.55f), 0.1f, 160);
        });
        Sow((int)(700 * Dense), _reach - 4, 1, at => Drop(Pick(shrubs), shrub, at, Range(1.6f, 2.8f), 0.01f, Tint("9c8a4c", 0.8f), 0.1f, 125));

        // Cactos: coluna com braços e bolas em touceira.
        var skin = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.85f };
        var columns = new Mesh[4];
        for (int i = 0; i < columns.Length; i++) columns[i] = BuildCactus(i);
        var ball = BuildBall();
        Sow((int)(330 * Dense), _reach + 50, 2, spacing: 3, plant: at => Drop(Pick(columns), skin, at, Range(0.55f, 1.1f), 0.05f, Colors.White, 0.05f));
        Sow((int)(420 * Dense), _reach, 1, at =>
        {
            for (int i = _random.Next(2, 7); i > 0; i--)
                Drop(ball, skin, at + Vector2.FromAngle(Range(0, Mathf.Tau)) * Range(0.2f, 1.1f), Range(0.25f, 0.65f), 0.1f, Colors.White, 0.1f, 135);
        });

        var straw = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 1, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        Mesh[] tufts = [BuildTuft(0), BuildTuft(1), BuildTuft(2)];
        Sow((int)(4200 * Dense), _reach + 10, 0, at =>
        {
            for (int i = _random.Next(2, 8); i > 0; i--)
                Drop(Pick(tufts), straw, at + Vector2.FromAngle(Range(0, Mathf.Tau)) * Range(0.2f, 2.4f), Range(0.6f, 1.3f), 0.02f, Colors.White, 0.1f, 120);
        });

        var weed = BuildTumbleweed();
        for (int i = 0; i < 26; i++)
        {
            var node = new MeshInstance3D { Mesh = weed, MaterialOverride = straw, Scale = Vector3.One * Range(0.5f, 0.85f) };
            AddChild(node);
            _tumbleweeds.Add((node, Range(0, 100)));
        }

        // Metade cai no vale, metade em qualquer lugar.
        void Sow(int count, float reach, float margin, Action<Vector2> plant, float spacing = 0)
        {
            for (int i = 0; i < count; i++)
                for (int attempt = 0; attempt < 12; attempt++)
                {
                    var at = Spot(i % 2 == 0 ? _reach - 8 : reach);
                    if (!Free(at, margin) || Steepness(at) > 1.1f || River(at.X, at.Y) > 0.5f) continue;
                    if (spacing > 0)
                    {
                        if (tall.Any(t => t.DistanceTo(at) < spacing)) continue;
                        tall.Add(at);
                    }
                    plant(at);
                    break;
                }
        }
    }

    public override void _Process(double delta)
    {
        // Os arbustos secos atravessam o vale rolando com o vento.
        float time = Time.GetTicksMsec() / 1000f;
        foreach (var (node, phase) in _tumbleweeds)
        {
            float run = Mathf.PosMod(time * 2.6f + phase * 37, 440), z = Mathf.Sin(phase) * 200 + Mathf.Sin(run * 0.12f + phase) * 4;
            float x = run - 220, radius = node.Scale.X;
            node.Position = new Vector3(x, HeightAt(x, z) + radius * 0.95f + Mathf.Abs(Mathf.Sin(run * 0.7f)) * 0.35f, z);
            node.Quaternion = new Quaternion(Vector3.Forward, Mathf.PosMod(run / radius, Mathf.Tau)) * new Quaternion(Vector3.Up, phase);
            node.Scale = Vector3.One * radius;
            node.Visible = WallDistance(x, z) < -1 && PlazaDistance(x, z) > 25;
        }
    }

    /// <summary>Tubo com gomos que segue o caminho: cada ponto é a posição e o raio.</summary>
    private static void Ribbed(SurfaceTool st, ref int first, int ribs, params Vector4[] path)
    {
        int around = ribs * 4;
        for (int i = 0; i < path.Length; i++)
        {
            Vector3 at = At(i), way = (At(Math.Min(i + 1, path.Length - 1)) - At(Math.Max(i - 1, 0))).Normalized();
            Vector3 u = way.Cross(Mathf.Abs(way.Z) < 0.9f ? Vector3.Back : Vector3.Right).Normalized(), v = way.Cross(u);
            for (int j = 0; j < around; j++)
            {
                float a = Mathf.Tau * j / around, rib = 0.5f + 0.5f * Mathf.Cos(a * ribs);
                st.SetColor(new Color("4a5a38").Lerp(new Color("7f8a5a"), rib * rib));
                st.AddVertex(at + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * path[i].W * (0.8f + 0.2f * rib));
            }
        }
        for (int i = 0; i < path.Length - 1; i++)
            for (int j = 0; j < around; j++)
            {
                int a = first + i * around + j, b = first + i * around + (j + 1) % around, c = a + around, d = b + around;
                foreach (int index in (ReadOnlySpan<int>)[a, b, c, b, d, c]) st.AddIndex(index);
            }
        first += path.Length * around;

        Vector3 At(int i) => new(path[i].X, path[i].Y, path[i].Z);
    }

    private Mesh BuildCactus(int variant)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        int first = 0;
        float tall = 4 + variant * 0.8f;
        Ribbed(st, ref first, 11, Rounded([new(0, 0, 0, 0.3f), new(0.02f, tall * 0.3f, 0, 0.36f), new(0, tall * 0.7f, 0.03f, 0.37f), new(0.03f, tall - 0.4f, 0, 0.32f)]));
        for (int arm = 0; arm < variant; arm++)
        {
            float turn = arm * 2.5f + variant, from = tall * Range(0.35f, 0.55f), up = tall * Range(0.25f, 0.4f);
            Vector4 Place(float outward, float y, float r) => new(Mathf.Cos(turn) * outward, y, Mathf.Sin(turn) * outward, r);
            Ribbed(st, ref first, 9, Rounded([Place(0.2f, from, 0.18f), Place(0.6f, from + 0.05f, 0.22f), Place(0.9f, from + 0.3f, 0.24f), Place(0.97f, from + 0.7f, 0.24f), Place(0.98f, from + up, 0.21f)]));
        }
        st.GenerateNormals();
        return st.Commit();

        // Fecha a ponta com uma cúpula.
        static Vector4[] Rounded(Vector4[] path)
        {
            Vector4 end = path[^1];
            return [.. path, .. (((float, float)[])[(0.35f, 0.94f), (0.65f, 0.76f), (0.88f, 0.48f), (1, 0.02f)])
                .Select(p => new Vector4(end.X, end.Y + end.W * 1.1f * p.Item1, end.Z, end.W * p.Item2))];
        }
    }

    private static Mesh BuildBall()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        int first = 0;
        Ribbed(st, ref first, 16, [.. Enumerable.Range(0, 11).Select(i =>
        {
            float a = Mathf.Lerp(-1.2f, Mathf.Pi / 2, i / 10f);
            return new Vector4(0, 0.85f + Mathf.Sin(a) * 0.9f, 0, Mathf.Max(0.02f, Mathf.Cos(a)));
        })]);
        st.GenerateNormals();
        return st.Commit();
    }

    /// <summary>Touceira de capim seco: folhas finas que abrem para fora.</summary>
    private Mesh BuildTuft(int variant)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i < 34 + variant * 8; i++)
        {
            float a = Range(0, Mathf.Tau), lean = Range(0.1f, 0.55f), tall = Range(0.35f, 0.85f);
            Vector3 outward = new(Mathf.Cos(a), 0, Mathf.Sin(a)), wide = new Vector3(-outward.Z, 0, outward.X) * 0.016f, root = outward * Range(0, 0.1f);
            Vector3 middle = root + outward * lean * 0.4f * tall + Vector3.Up * tall * 0.6f, tip = root + outward * lean * 1.3f * tall + Vector3.Up * tall * 0.9f;
            var color = new Color("9a7a45").Lerp(new Color("d9bd7c"), Range(0, 1));
            foreach (var (p, shade) in ((Vector3, float)[])[(root - wide, 0.55f), (root + wide, 0.55f), (middle + wide, 0.9f), (root - wide, 0.55f), (middle + wide, 0.9f), (middle - wide, 0.9f), (middle - wide, 0.9f), (middle + wide, 0.9f), (tip, 1)])
            {
                st.SetNormal(Vector3.Up);
                st.SetColor(color * shade);
                st.AddVertex(p);
            }
        }
        return st.Commit();
    }

    private Mesh BuildTumbleweed()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i < 90; i++)
        {
            var axis = new Vector3(Range(-1, 1), Range(-1, 1), Range(-1, 1)).Normalized();
            Vector3 u = axis.Cross(Mathf.Abs(axis.Y) < 0.9f ? Vector3.Up : Vector3.Right).Normalized(), v = axis.Cross(u);
            float start = Range(0, Mathf.Tau), length = Range(0.8f, 2.4f), radius = Range(0.55f, 1), lift = Range(-0.4f, 0.4f);
            var color = new Color("7a5c38").Lerp(new Color("b99660"), Range(0, 1));
            Vector3 On(float t) => (u * Mathf.Cos(start + length * t) + v * Mathf.Sin(start + length * t)) * radius + axis * lift;
            for (int s = 0; s < 6; s++)
            {
                Vector3 a = On(s / 6f), b = On((s + 1) / 6f), w = axis * 0.014f;
                foreach (var p in (Vector3[])[a - w, a + w, b + w, a - w, b + w, b - w])
                {
                    st.SetNormal(p.Normalized());
                    st.SetColor(color);
                    st.AddVertex(p);
                }
            }
        }
        return st.Commit();
    }
}
