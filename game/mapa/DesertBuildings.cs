using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronGambit.Sim;
using static IronGambit.HullBuilder;

namespace IronGambit;

/// <summary>O que foi construído no deserto: o templo, o posto de mineração e a nave caída.</summary>
public partial class DesertMap
{
    /// <summary>Onde as peças são postas: as coordenadas de um lugar contam a partir dele.</summary>
    private Node3D _site = null!;

    private MeshInstance3D Stand(Mesh mesh, Material material, Vector3 at, Vector3 rotation = default, Node? parent = null)
    {
        var node = new MeshInstance3D { Mesh = mesh, MaterialOverride = material, Position = at, RotationDegrees = rotation };
        (parent ?? _site).AddChild(node);
        return node;
    }

    private Vector3 OnGround(float x, float z, float lift = 0) => new(x, HeightAt(x + _site.Position.X, z + _site.Position.Z) + lift, z);

    private static Vector3[] Box(Vector3 middle, Vector3 half) =>
        [.. Enumerable.Range(0, 8).Select(i => middle + new Vector3((i & 1) == 0 ? -half.X : half.X, (i & 2) == 0 ? -half.Y : half.Y, (i & 4) == 0 ? -half.Z : half.Z))];

    private static Mesh Block(float x, float y, float z, float bevel = 0.1f) =>
        new HullBuilder().Hull(Paint.Armor, bevel, Box(Vector3.Zero, new Vector3(x, y, z) / 2)).Build();

    /// <summary>Bloco de pedra gasto: cantos fora de lugar e arestas roídas.</summary>
    private Mesh WornBlock(float x, float y, float z)
    {
        float j = Mathf.Min(x, Mathf.Min(y, z)) * 0.09f;
        return new HullBuilder().Hull(Paint.Armor, j, [.. Box(Vector3.Zero, new Vector3(x, y, z) / 2)
            .Select(p => p + new Vector3(Range(-j, j), Range(-j, j), Range(-j, j)))]).Build();
    }

    /// <summary>Coluna canelada feita de tambores; a quebrada termina numa borda irregular.</summary>
    private Mesh BuildColumn(float height, float radius, bool broken, bool foot = true)
    {
        const int around = 80;
        var rings = new List<(float Y, float R, float Flute)>();
        if (foot) rings.AddRange([(0, radius * 1.45f, 0), (0.5f, radius * 1.45f, 0), (0.52f, radius * 1.3f, 0), (0.8f, radius * 1.22f, 0), (0.82f, radius, 1)]);
        else rings.Add((0, radius, 1));
        float from = rings[^1].Y, shaft = broken ? height : height - 1.1f;
        for (float y = from + 0.4f; y < shaft; y += 0.4f)
        {
            float taper = 1 - (y - from) / 14 * 0.16f;
            bool seam = Mathf.PosMod(y, 2) < 0.39f;
            if (seam) rings.AddRange([(y - 0.05f, radius * taper, 1), (y, radius * taper * 0.93f, 0.6f), (y + 0.05f, radius * taper, 1)]);
            else rings.Add((y, radius * taper, 1));
        }
        if (!broken) rings.AddRange([(height - 1.05f, radius * 0.84f, 0.2f), (height - 0.95f, radius, 0), (height - 0.5f, radius * 1.4f, 0), (height - 0.48f, radius * 1.5f, 0), (height, radius * 1.5f, 0)]);
        FastNoiseLite wear = Noise(_random.Next(1000), 0.5f, 3), crack = Noise(_random.Next(1000), 0.9f, 2);
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var points = new Vector3[rings.Count * around];
        for (int i = 0; i < rings.Count; i++)
            for (int j = 0; j < around; j++)
            {
                var (y, r, flute) = rings[i];
                float a = Mathf.Tau * j / around, cut = Mathf.Abs(Mathf.Sin(a * 10));
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                float chip = wear.GetNoise3Dv(dir * 2 + Vector3.Up * y);
                r *= 1 - flute * 0.075f * cut - Mathf.Max(0, chip - 0.22f) * 0.45f;
                // A quebra: o topo desce mais de um lado.
                if (broken) y = Mathf.Min(y, height - 1.1f + Mathf.Cos(a - 1) * 0.5f + crack.GetNoise2D(dir.X, dir.Z) * 0.8f);
                points[i * around + j] = dir * r + Vector3.Up * y;
            }
        // Cada faixa tem os próprios vértices, para as quinas do perfil ficarem vivas.
        int count = 0;
        for (int i = 0; i < rings.Count - 1; i++)
        {
            for (int k = 0; k < around * 2; k++) st.AddVertex(points[i * around + k]);
            for (int j = 0; j < around; j++)
            {
                int a = count + j, b = count + (j + 1) % around, c = a + around, d = b + around;
                foreach (int index in (ReadOnlySpan<int>)[a, b, c, b, d, c]) st.AddIndex(index);
            }
            count += around * 2;
        }
        // Topo (na quebra, com um miolo irregular) e fundo.
        Cap((rings.Count - 1) * around, broken ? -0.25f : 0, true);
        Cap(0, 0, false);
        st.GenerateNormals();
        return st.Commit();

        void Cap(int from, float sink, bool up)
        {
            var middle = Vector3.Zero;
            for (int j = 0; j < around; j++) middle += points[from + j] / around;
            const int circles = 5;
            for (int c = 0; c <= circles; c++)
                for (int j = 0; j < around; j++)
                {
                    float t = c / (float)circles;
                    var p = points[from + j].Lerp(middle, t);
                    st.AddVertex(p + Vector3.Up * (sink * t + (sink == 0 ? 0 : wear.GetNoise3Dv(p * 3) * 0.5f * Mathf.Min(1, t * 3))));
                }
            for (int c = 0; c < circles; c++)
                for (int j = 0; j < around; j++)
                {
                    int a = count + c * around + j, b = count + c * around + (j + 1) % around, d = a + around, e = b + around;
                    foreach (int index in up ? (ReadOnlySpan<int>)[a, b, d, b, e, d] : [a, d, b, b, d, e]) st.AddIndex(index);
                }
            count += (circles + 1) * around;
        }
    }

    /// <summary>Templo no fundo do vale: escadaria, colunata e um anel antigo ainda aceso. Colunas ladeiam a praça.</summary>
    private void BuildTemple()
    {
        const float floor = 4, front = -51, back = -69;
        AddChild(_site = new Node3D { Position = new Vector3(Temple.X, 0, Temple.Y) });
        var masonry = Built("large_sandstone_blocks", "a9744c", scale: 0.15f, dust: 0.7f);
        var carved = Built("rock_boulder_dry", "b98458", scale: 0.22f, dust: 0.8f);
        var paving = Built("red_sandstone_pavement", "a5683f", scale: 0.13f, dust: 0.75f);
        var dark = Built("rock_boulder_dry", "4a4240", scale: 0.24f, dust: 0.5f, metal: 0.25f, rough: 0.65f);
        var light = new StandardMaterial3D
        {
            AlbedoColor = Colors.Black, EmissionEnabled = true, Emission = new Color("35e0d0"), EmissionEnergyMultiplier = 2.6f,
        };

        // Plataforma, degraus com pedaços faltando e muretas.
        Stand(Block(37, 6, front - back, 0.2f), paving, new Vector3(0, floor - 3, (front + back) / 2));
        for (int step = 0; step < 8; step++)
            for (float x = -13; x < 13;)
            {
                float wide = Mathf.Min(Range(2.4f, 4.6f), 13 - x);
                if (wide < 0.6f) break;
                if (_random.Next(11) != 0 || step == 0)
                    Stand(WornBlock(wide - 0.04f, 1.5f, 1.3f), carved, new Vector3(x + wide / 2, floor - 0.95f - step * 0.5f + Range(-0.04f, 0.02f), front + 0.5f + step * 0.85f), new Vector3(0, Range(-0.8f, 0.8f), Range(-0.8f, 0.8f)));
                x += wide;
            }
        foreach (int side in (int[])[-1, 1])
        {
            Stand(WornBlock(3.2f, 5.6f, 8), masonry, new Vector3(side * 14.8f, 1.9f, front + 3.6f));
            Stand(WornBlock(3.6f, 0.6f, 8.4f), carved, new Vector3(side * 14.8f, 4.9f, front + 3.6f));
            Stand(BuildObelisk(), dark, new Vector3(side * 14.8f, 5.1f, front + 5), new Vector3(0, 0, side * 1.5f));
            Stand(new BoxMesh { Size = new Vector3(0.12f, 2.6f, 1.22f) }, light, new Vector3(side * 14.8f, 7.4f, front + 5));
        }

        // Colunata da frente: duas quebradas; o entablamento caiu desse lado.
        const float tall = 11.5f;
        Mesh whole = BuildColumn(tall, 0.95f, false);
        float[] row = [-16, -10.5f, -5.6f, 5.6f, 10.5f, 16];
        for (int i = 0; i < row.Length; i++)
        {
            bool broken = i is 4;
            Stand(broken ? BuildColumn(5.5f, 0.95f, true) : whole, carved, new Vector3(row[i], floor, front - 2.2f), new Vector3(0, i * 40, 0));
            if (i is not (1 or 3)) Stand(i == 5 ? BuildColumn(7.5f, 0.95f, true) : whole, carved, new Vector3(row[i], floor, front - 9.5f), new Vector3(0, i * 25, 0));
        }
        foreach (var (from, to) in ((float, float)[])[(-17.6f, -10.5f), (-10.5f, -5.6f), (-5.6f, 0.4f), (0.4f, 6.9f)])
        {
            Stand(WornBlock(to - from - 0.06f, 1.3f, 2.3f), masonry, new Vector3((from + to) / 2, floor + tall + 0.65f, front - 2.2f));
            Stand(WornBlock(to - from + 0.1f, 0.55f, 3), carved, new Vector3((from + to) / 2, floor + tall + 1.55f, front - 2.2f));
        }
        Stand(WornBlock(2.2f, 1.2f, 9), masonry, new Vector3(-16, floor + tall + 0.6f, front - 6));
        // O pedaço que caiu na escada.
        Stand(WornBlock(6, 1.3f, 2.3f), masonry, new Vector3(9.5f, 3.2f, front + 4), new Vector3(24, 18, -9));
        Stand(WornBlock(3.4f, 0.6f, 3), carved, new Vector3(13, 1, front + 9.5f), new Vector3(8, 50, 14));

        // Paredes laterais e do fundo, encostadas na rocha.
        for (int i = 0; i < 6; i++)
            foreach (int side in (int[])[-1, 1])
                Stand(WornBlock(1.8f, 4 + (i * 7 + side + 5) % 4 * 1.7f, 3), masonry, new Vector3(side * 18.4f, floor + 1.5f, front - 3.5f - i * 2.6f));
        for (int i = 0; i < 9; i++)
            Stand(WornBlock(4.3f, 9 + (i * 5) % 4 * 1.3f, 2), masonry, new Vector3(-17 + i * 4.25f, floor + 3, back + 0.8f));

        // O anel: a porta que os antigos deixaram.
        const float radius = 6.6f;
        var ring = new Node3D { Position = new Vector3(0, floor + 5.6f, front - 11.5f) };
        _site.AddChild(ring);
        var piece = new HullBuilder().Hull(Paint.Armor, 0.14f, [.. Box(Vector3.Zero, new Vector3(1.0f, 0.85f, 0.9f)).Select(p => p with { X = p.X * (1 + p.Y * 0.16f) })]).Build();
        for (int i = 0; i < 20; i++)
        {
            float angle = Mathf.Tau * i / 20;
            if (i is 2 or 3) continue; // o pedaço que caiu
            var turn = new Basis(Vector3.Back, angle - Mathf.Pi / 2);
            ring.AddChild(new MeshInstance3D { Mesh = piece, MaterialOverride = dark, Transform = new Transform3D(turn, turn * new Vector3(0, radius, 0)) });
            foreach (float face in (float[])[-0.92f, 0.92f])
                ring.AddChild(new MeshInstance3D
                {
                    Mesh = new BoxMesh { Size = new Vector3(1.45f, 0.11f, 0.07f) }, MaterialOverride = light,
                    Transform = new Transform3D(turn, turn * new Vector3(0, radius - 0.45f, face)),
                });
        }
        Stand(piece, dark, new Vector3(5.5f, floor + 0.6f, front - 7.5f), new Vector3(20, 40, 70));
        Stand(WornBlock(11, 1.1f, 4.4f), carved, new Vector3(0, floor + 0.3f, front - 11.5f));
        _site.AddChild(new OmniLight3D { Position = new Vector3(0, floor + 5, front - 9), LightColor = new Color("35e0d0"), LightEnergy = 4, OmniRange = 19 });

        // As colunas da praça: em pé, partidas e tombadas.
        for (int i = 0; i < 7; i++)
            foreach (int side in (int[])[-1, 1])
            {
                float x = side * 14.6f + Range(-0.3f, 0.3f), z = -37 + i * 8.4f;
                int state = (i * 3 + side + 4) % 7;
                if (state is 0 or 3)
                {
                    Stand(whole, carved, OnGround(x, z, -0.3f), new Vector3(Range(-2, 2), Range(0, 90), Range(-2, 2)));
                    continue;
                }
                float stump = state is 5 ? 3 : Range(3.6f, 7.5f);
                Stand(BuildColumn(stump, 0.95f, true), carved, OnGround(x, z, -0.3f), new Vector3(Range(-3, 3), Range(0, 360), Range(-3, 3)));
                if (state is 1 or 5 or 6) // o resto dela, no chão
                {
                    float turn = Range(-70, 70) + (side > 0 ? 180 : 0);
                    var way = new Vector3(Mathf.Cos(Mathf.DegToRad(turn)), 0, -Mathf.Sin(Mathf.DegToRad(turn)));
                    var at = OnGround(x, z, 0.55f) + way * 2.4f;
                    Stand(BuildColumn(Range(3.5f, 6), 0.9f, true, false), carved, at, new Vector3(0, turn, -90 + Range(-4, 3)));
                }
                for (int k = 0; k < 4; k++)
                    Stand(WornBlock(Range(0.4f, 1.3f), Range(0.3f, 0.8f), Range(0.4f, 1.2f)), carved, OnGround(x + Range(-3.2f, 3.2f), z + Range(-3, 3), 0.1f), new Vector3(Range(-25, 25), Range(0, 360), Range(-25, 25)));
            }
        // Muros caídos dos dois lados da entrada da praça.
        foreach (int side in (int[])[-1, 1])
            for (int i = 0; i < 6; i++)
            {
                float x = side * (15.5f + i * 1.55f), high = Mathf.Max(0.7f, 4.2f - i * 0.75f + Range(-0.5f, 0.5f));
                Stand(WornBlock(1.6f, high + 1, 1.5f), masonry, OnGround(x, 17.6f, high / 2 - 0.5f), new Vector3(Range(-3, 3), Range(-4, 4), 0));
            }
        _site = this;

        static Mesh BuildObelisk() => new HullBuilder().Hull(Paint.Armor, 0.08f,
            new(-0.7f, 0, -0.7f), new(0.7f, 0, -0.7f), new(-0.7f, 0, 0.7f), new(0.7f, 0, 0.7f),
            new(-0.42f, 5, -0.42f), new(0.42f, 5, -0.42f), new(-0.42f, 5, 0.42f), new(0.42f, 5, 0.42f), new(0, 5.8f, 0)).Build();
    }

    /// <summary>Posto de mineração abandonado, no fim da estrada, com a linha de postes que a acompanha.</summary>
    private void BuildOutpost()
    {
        var rust = Built("green_metal_rust", "73503c", scale: 0.3f, dust: 0.75f, metal: 0.3f, rough: 0.8f);
        var steel = Built("metal_plate", "6d655e", scale: 0.35f, dust: 0.7f, metal: 0.55f, rough: 0.6f);
        Vector3 At(float x, float z, float lift = 0) => OnGround(Outpost.X + x, Outpost.Y + z, lift);

        // Torre de extração: quatro pernas inclinadas, travessas e a roda no alto.
        var derrick = new HullBuilder();
        Vector3 Leg(int i, float t) => new Vector3((i is 0 or 3 ? -1 : 1) * Mathf.Lerp(3.2f, 0.9f, t), t * 14, (i < 2 ? -1 : 1) * Mathf.Lerp(3.2f, 0.9f, t));
        for (int i = 0; i < 4; i++)
        {
            derrick.Rod(Paint.Armor, Leg(i, -0.05f), Leg(i, 1), 0.19f, 0.15f, 8);
            for (int k = 0; k < 5; k++)
            {
                float a = k / 5f, b = (k + 1) / 5f;
                derrick.Rod(Paint.Armor, Leg(i, b), Leg((i + 1) % 4, b), 0.09f, 0.09f, 6);
                if ((i + k) % 5 != 0) derrick.Rod(Paint.Armor, Leg(i, a), Leg((i + 1) % 4, b), 0.06f, 0.06f, 6);
            }
        }
        derrick.Hull(Paint.Armor, 0.05f, Box(new Vector3(0, 14.2f, 0), new Vector3(1.5f, 0.15f, 1.5f)));
        for (int i = 0; i < 16; i++)
        {
            Vector3 Rim(int k) => new(0, 15.7f + Mathf.Sin(Mathf.Tau * k / 16) * 1.3f, Mathf.Cos(Mathf.Tau * k / 16) * 1.3f);
            derrick.Rod(Paint.Armor, Rim(i), Rim(i + 1), 0.1f, 0.1f, 6);
            if (i % 4 == 0) derrick.Rod(Paint.Armor, new Vector3(0, 15.7f, 0), Rim(i), 0.06f, 0.06f, 6);
        }
        derrick.Rod(Paint.Armor, new Vector3(0, 14.4f, 0), new Vector3(0, 0, 0), 0.05f, 0.05f, 6).Rod(Paint.Armor, new Vector3(0, 1.4f, 0), new Vector3(0, -0.5f, 0), 0.9f, 0.9f, 16);
        Stand(derrick.Build(), rust, At(-3, -3), new Vector3(0, 15, 0));

        // Tanques, um deles tombado.
        Mesh Tank(float radius, float tall)
        {
            var tank = new HullBuilder().Lathe(Paint.Armor, Vector3.Zero, Vector3.Up, 28, new(0, radius), new(tall, radius), new(tall + radius * 0.25f, radius * 0.6f), new(tall + radius * 0.32f, 0));
            for (float y = 0.3f; y < tall; y += tall / 3.2f) tank.Lathe(Paint.Armor, Vector3.Up * y, Vector3.Up, 28, new(0, radius), new(0.02f, radius + 0.08f), new(0.16f, radius + 0.08f), new(0.18f, radius));
            for (int i = 0; i < 12; i++) tank.Rod(Paint.Armor, new Vector3(radius + 0.18f, i * tall / 12, -0.2f), new Vector3(radius + 0.18f, i * tall / 12, 0.2f), 0.025f, 0.025f, 5);
            foreach (float z in (float[])[-0.2f, 0.2f]) tank.Rod(Paint.Armor, new Vector3(radius + 0.18f, 0, z), new Vector3(radius + 0.18f, tall, z), 0.035f, 0.035f, 5);
            return tank.Build();
        }
        Stand(Tank(2, 5), steel, At(-8, 2.5f, -0.2f), new Vector3(0, 40, 1));
        Stand(Tank(2, 6), rust, At(-8.5f, 7.6f, -0.2f), new Vector3(0, 80, -2));
        Stand(Tank(1.3f, 5), rust, At(1.5f, 8.2f, 0.9f), new Vector3(0, 28, 93));

        // Contêineres com as chapas onduladas.
        var crate = new HullBuilder().Hull(Paint.Armor, 0.03f, Box(Vector3.Up * 1.3f, new Vector3(3, 1.22f, 1.16f)));
        foreach (float x in (float[])[-3, 3]) foreach (float z in (float[])[-1.2f, 1.2f]) crate.Hull(Paint.Armor, 0.02f, Box(new Vector3(x, 1.3f, z), new Vector3(0.09f, 1.3f, 0.09f)));
        foreach (float y in (float[])[0.08f, 2.52f]) foreach (float z in (float[])[-1.2f, 1.2f]) crate.Hull(Paint.Armor, 0.02f, Box(new Vector3(0, y, z), new Vector3(3, 0.08f, 0.09f)));
        for (int i = 0; i < 17; i++) crate.Hull(Paint.Armor, 0.02f, Box(new Vector3(-2.72f + i * 0.34f, 1.3f, 0), new Vector3(0.08f, 1.16f, 1.22f)));
        var box = crate.Build();
        (string Color, Vector3 At, Vector3 Turn)[] boxes =
        [
            ("85583f", At(5, -5, -0.1f), new(0, 12, 1)), ("4f6a70", At(5.6f, -1.8f, -0.15f), new(1, -4, 0)),
            ("96835a", At(5.2f, -3.6f, 2.5f), new(0, 26, 2)), ("70453a", At(-1.5f, 11.5f, 0.1f), new(8, -35, 13)),
        ];
        foreach (var (color, at, turn) in boxes) Stand(box, Built("green_metal_rust", color, scale: 0.3f, dust: 0.75f, metal: 0.2f, rough: 0.75f), at, turn);

        // Barracão de chapa, sem parte do telhado.
        var shed = new HullBuilder();
        for (int i = 0; i < 5; i++) foreach (float x in (float[])[-2.4f, 2.4f]) shed.Hull(Paint.Armor, 0.02f, Box(new Vector3(x, 1.5f, -4 + i * 2), new Vector3(0.09f, 1.5f, 0.09f)));
        for (int i = 0; i < 16; i++)
        {
            float z = -3.75f + i * 0.5f;
            if (i is not (5 or 6 or 12)) shed.Hull(Paint.Armor, 0.01f, Box(new Vector3(-2.45f, 1.45f - i % 3 * 0.04f, z), new Vector3(0.03f + i % 2 * 0.03f, 1.45f, 0.25f)));
            if (i is not (9 or 10 or 11 or 12)) shed.Hull(Paint.Armor, 0.01f, Box(new Vector3(2.45f, 1.45f, z), new Vector3(0.03f + i % 2 * 0.03f, 1.45f, 0.25f)));
            if (i is not (3 or 4 or 10)) shed.Hull(Paint.Armor, 0.01f, new(-2.8f, 2.95f, z - 0.25f), new(-2.8f, 2.95f, z + 0.25f), new(0, 4.1f, z - 0.25f), new(0, 4.1f, z + 0.25f), new(-2.8f, 3.02f, z), new(0, 4.18f, z));
            if (i is not (7 or 8 or 13)) shed.Hull(Paint.Armor, 0.01f, new(2.8f, 2.95f, z - 0.25f), new(2.8f, 2.95f, z + 0.25f), new(0, 4.1f, z - 0.25f), new(0, 4.1f, z + 0.25f), new(2.8f, 3.02f, z), new(0, 4.18f, z));
        }
        Stand(shed.Build(), rust, At(-5.5f, -9.5f, -0.1f), new Vector3(0, 70, 0));

        // Antena de treliça caída, com o prato virado para cima.
        var mast = new HullBuilder();
        Vector3 Rail(int i, float x) => new(x, Mathf.Cos(Mathf.Tau * i / 3) * 0.5f, Mathf.Sin(Mathf.Tau * i / 3) * 0.5f);
        for (int i = 0; i < 3; i++)
        {
            mast.Rod(Paint.Armor, Rail(i, 0), Rail(i, 13), 0.06f, 0.05f, 6);
            for (int k = 0; k < 13; k++) mast.Rod(Paint.Armor, Rail(i, k), Rail((i + 1) % 3, k + 1), 0.03f, 0.03f, 5);
        }
        Stand(mast.Build(), steel, At(10, 8, 0.45f), new Vector3(0, 100, 2));
        var dish = new HullBuilder().Lathe(Paint.Armor, Vector3.Zero, Vector3.Up, 32, [.. Enumerable.Range(0, 9).Select(i => new Vector2(i * i / 64f * 1.1f, Mathf.Max(0.01f, i / 8f * 2.8f)))])
            .Rod(Paint.Armor, Vector3.Zero, Vector3.Up * 1.9f, 0.05f, 0.03f, 6).Rod(Paint.Armor, Vector3.Up * 1.8f, Vector3.Up * 2.2f, 0.2f, 0.12f, 10);
        Stand(dish.Build(), steel, At(8.5f, 12, 0.3f), new Vector3(28, 20, -24));

        // Canos que saem da torre, com um trecho solto.
        var pipes = Scan("modular_industrial_pipes_01_group01", 0.5f);
        var joints = Scan("modular_industrial_pipes_01_group02", 0.3f);
        Mesh straight = Model("modular_industrial_pipes_01_pipe02"), valve = Model("modular_industrial_pipes_01_pipe08");
        for (int i = 0; i < 4; i++)
        {
            var node = Stand(straight, pipes, At(-1 + i * 3.4f, 4.6f, 0.5f), new Vector3(i == 3 ? 12 : 0, i == 3 ? 9 : 0, 90));
            node.Scale = Vector3.One * 1.75f;
            Stand(WornBlock(0.5f, 0.7f, 0.8f), steel, At(-1 + i * 3.4f, 4.6f, 0.05f));
        }
        Stand(valve, joints, At(1.2f, 4.6f, 0.75f), new Vector3(0, 0, 90)).Scale = Vector3.One * 2;

        // Cerca de tela caída em parte.
        var posts = new HullBuilder();
        for (int i = 0; i < 9; i++)
        {
            float lean = i is 3 or 4 ? 0.9f : 0.08f * (i % 3 - 1);
            posts.Rod(Paint.Armor, new Vector3(i * 2.4f, -0.3f, 0), new Vector3(i * 2.4f, 2 - Mathf.Abs(lean) * 0.8f, lean * 1.6f), 0.045f, 0.045f, 6);
            if (i == 8 || i == 5) continue;
            float next = i + 1 is 3 or 4 ? 0.9f : 0.08f * ((i + 1) % 3 - 1);
            for (int w = 1; w <= 5; w++)
            {
                float t = w / 5f;
                posts.Rod(Paint.Armor, new Vector3(i * 2.4f, (2 - Mathf.Abs(lean) * 0.8f) * t, lean * 1.6f * t), new Vector3(i * 2.4f + 2.4f, (2 - Mathf.Abs(next) * 0.8f) * t, next * 1.6f * t), 0.013f, 0.013f, 4);
            }
        }
        Stand(posts.Build(), steel, At(-4, -14.5f), new Vector3(0, 4, 0));

        BuildPowerLine();
        BuildWrecks(rust);

        // Barreiras onde a estrada entra no vale.
        var barrier = Model("concrete_road_barrier");
        var concrete = Scan("concrete_road_barrier", 0.5f);
        foreach (var (z, offset, turn) in ((float, float, float)[])[(243, -4.6f, 80), (245.4f, -4.7f, 88), (248, -4.4f, 96), (241, 1.6f, 14), (241.4f, 3.7f, -6), (239.7f, -1.6f, 38), (278, 4.6f, 90), (280.4f, 4.9f, 82)])
            Stand(barrier, concrete, OnGround(RoadX(z) + offset, z, -0.05f), new Vector3(z is 239.7f ? 84 : 0, turn, 0)).Scale = Vector3.One * 1.4f;
    }

    private void BuildPowerLine()
    {
        var pieces = Scan("modular_electricity_poles_pieces", 0.1f);
        var wood = Scan("modular_electricity_poles", 0, brightness: 1.3f);
        var cable = new StandardMaterial3D { AlbedoColor = new Color("1d1a18"), Roughness = 0.8f };
        const float size = 1.55f;
        Transform3D? before = null;
        for (int i = 0; i < SurvivalMap.Poles.Length; i++)
        {
            float z = SurvivalMap.Poles[i], x = RoadX(z) + SurvivalMap.PoleOffset;
            float heading = Mathf.Atan2(RoadX(z + 1) - RoadX(z - 1), 2);
            bool fallen = i == 3;
            var basis = new Basis(Vector3.Up, heading) * new Basis(Vector3.Back, fallen ? 1.32f : Range(-0.07f, 0.07f)) * new Basis(Vector3.Right, Range(-0.05f, 0.05f));
            var node = new MeshInstance3D
            {
                Mesh = Model($"poste_0{i % 3 + 1}"), Transform = new Transform3D(basis.Scaled(Vector3.One * size), OnGround(x, z, -0.4f)),
            };
            node.SetSurfaceOverrideMaterial(0, pieces);
            node.SetSurfaceOverrideMaterial(1, wood);
            AddChild(node);
            var here = node.Transform;
            if (before is { } last && !fallen)
                foreach (float side in (float[])[-0.55f, 0, 0.55f])
                {
                    Vector3 a = last * new Vector3(side, 5.85f, 0), b = here * new Vector3(side, 5.85f, 0);
                    Stand(new HullBuilder().Cable(Paint.Metal, 0.03f, a, a.Lerp(b, 0.25f) + Vector3.Down * 1.0f, a.Lerp(b, 0.5f) + Vector3.Down * 1.35f, a.Lerp(b, 0.75f) + Vector3.Down * 1.0f, b).Build(), cable, Vector3.Zero);
                }
            before = fallen ? null : here;
        }
    }

    /// <summary>Carcaças de robôs de uma batalha antiga, enferrujadas e meio enterradas.</summary>
    private void BuildWrecks(Material rust)
    {
        var look = new TeamLook(new Color("5a4a40"));
        (float Sink, Vector3 Turn)[] poses = [(0.7f, new(12, 130, 62)), (0.9f, new(-14, 40, 24)), (0.9f, new(78, 70, 10))];
        for (int i = 0; i < _map.Wrecks.Length; i++)
        {
            var (id, pos) = _map.Wrecks[i];
            var (sink, turn) = poses[i % poses.Length];
            var holder = new Node3D { Position = OnGround(pos.X, pos.Y, id == "giant" ? 0.8f : 1.1f - sink), RotationDegrees = turn };
            AddChild(holder);
            UnitModels.Create(holder, id, look, Vector3.Forward);
            foreach (var mesh in holder.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>()) mesh.MaterialOverride = rust;
        }
    }

    /// <summary>Cargueiro partido em dois: a popa ficou para trás e o bico se enterrou na areia.</summary>
    private void BuildShip()
    {
        var hull = Built("metal_plate", "8f8478", scale: 0.22f, dust: 0.85f, metal: 0.35f, rough: 0.6f);
        var band = Built("green_metal_rust", "97583c", scale: 0.25f, dust: 0.8f, metal: 0.2f, rough: 0.7f);
        var burnt = Built("green_metal_rust", "2e2724", scale: 0.3f, dust: 0.5f, metal: 0.4f, rough: 0.8f);
        var ship = new Node3D { Position = OnGround(Ship.X, Ship.Y), RotationDegrees = new Vector3(0, 24, 0) };
        AddChild(ship);

        Node3D Part(Vector3 at, Vector3 turn)
        {
            var part = new Node3D { Position = at, RotationDegrees = turn };
            ship.AddChild(part);
            return part;
        }
        // Fuselagem torneada e achatada; Z negativo é o bico.
        MeshInstance3D Shell(Node3D part, Material material, params Vector2[] profile)
        {
            var node = Stand(new HullBuilder().Lathe(Paint.Armor, Vector3.Zero, Vector3.Forward, 14, profile).Build(), material, Vector3.Zero, parent: part);
            node.Scale = new Vector3(1.25f, 0.85f, 1);
            return node;
        }
        void Ribs(Node3D part, float from, float to, float radius)
        {
            var ribs = new HullBuilder();
            for (float z = from; z < to; z += 0.9f)
                for (int i = 0; i < 14; i++)
                {
                    if ((i * 5 + (int)(z * 3)) % 6 == 0) continue;
                    Vector3 On(int k) => new(Mathf.Cos(Mathf.Tau * k / 14) * radius * 1.25f, Mathf.Sin(Mathf.Tau * k / 14) * radius * 0.85f, -z);
                    ribs.Rod(Paint.Armor, On(i), On(i + 1), 0.09f, 0.09f, 5);
                    if (i % 3 == 0) ribs.Rod(Paint.Armor, On(i), On(i) + Vector3.Forward * 0.9f, 0.06f, 0.06f, 5);
                }
            Stand(ribs.Build(), burnt, Vector3.Zero, parent: part);
        }

        var nose = Part(new Vector3(0, 1.5f, -6), new Vector3(-7, 0, 9));
        Shell(nose, hull, new(0, 2.6f), new(3.4f, 2.6f), new(3.5f, 2.72f), new(4.1f, 2.72f), new(4.2f, 2.6f), new(8, 2.35f), new(10, 1.75f), new(11.4f, 0.9f), new(11.9f, 0));
        Shell(nose, band, new(5.4f, 2.62f), new(5.45f, 2.68f), new(6.5f, 2.6f), new(6.55f, 2.5f));
        Ribs(nose, -2.4f, 0.2f, 2.5f);
        Stand(new HullBuilder().Symmetric(Paint.Armor, 0.06f, new(0.5f, 1.9f, -8.6f), new(0.9f, 1.75f, -6), new(0.6f, 2.75f, -6.2f), new(0.8f, 1.9f, -3.6f), new(0.5f, 2.75f, -4.2f)).Build(), burnt, Vector3.Zero, parent: nose);

        var tail = Part(new Vector3(1.6f, 2.1f, 6.4f), new Vector3(5, -17, -13));
        Shell(tail, hull, new(-7, 2.0f), new(-6.8f, 2.7f), new(-2, 2.9f), new(-1.9f, 3.02f), new(-1.2f, 3.02f), new(-1.1f, 2.9f), new(3.6f, 2.65f));
        Shell(tail, band, new(1, 2.84f), new(1.05f, 2.9f), new(2.2f, 2.82f), new(2.25f, 2.7f));
        Ribs(tail, 3.4f, 5.6f, 2.55f);
        // Motores: um arrancado e jogado longe.
        var engine = new HullBuilder().Lathe(Paint.Armor, Vector3.Zero, Vector3.Back, 20, new(-3.4f, 0), new(-3, 0.7f), new(-1.8f, 1.1f), new(1.4f, 1.15f), new(1.5f, 1.3f), new(2, 1.3f), new(3, 1), new(2.95f, 0.85f), new(1.6f, 0.75f), new(1.4f, 0)).Build();
        Stand(engine, burnt, new Vector3(-3.6f, 0.7f, 5), new Vector3(0, 3, 0), tail);
        Stand(engine, burnt, new Vector3(3.6f, 0.7f, 5), new Vector3(0, -3, 0), tail);
        Stand(engine, burnt, OnGround(Ship.X + 14, Ship.Y + 9, 0.4f), new Vector3(-16, 65, 20));
        // Asas: a esquerda inteira, a direita partida.
        Stand(new HullBuilder().Hull(Paint.Armor, 0.06f, new(-2.6f, -0.1f, -2.5f), new(-2.6f, 0.35f, -2), new(-2.6f, 0.2f, 5), new(-9.5f, 0, 3.4f), new(-9.5f, 0.12f, 5.6f), new(-2.6f, -0.15f, 5)).Build(), hull, Vector3.Zero, parent: tail);
        Stand(new HullBuilder().Hull(Paint.Armor, 0.06f, new(2.6f, -0.1f, -2.5f), new(2.6f, 0.35f, -2), new(2.6f, 0.2f, 5), new(5.2f, 0, 0.6f), new(4.4f, 0.12f, 5), new(2.6f, -0.15f, 5)).Build(), hull, Vector3.Zero, parent: tail);
        Stand(new HullBuilder().Hull(Paint.Armor, 0.06f, new(0, 0, 0), new(0, 0.25f, 3), new(5, 0, 2), new(4.6f, 0.15f, 4.2f), new(0, 0, 4.4f)).Build(), hull, OnGround(Ship.X + 10, Ship.Y - 4, 0.3f), new Vector3(14, 130, 22));
        Stand(new HullBuilder().Hull(Paint.Armor, 0.05f, new(-0.12f, 2, 1.5f), new(0.12f, 2, 1.5f), new(-0.12f, 2, 6.4f), new(0.12f, 2, 6.4f), new(-0.06f, 6, 5.4f), new(0.06f, 6, 5.4f), new(-0.06f, 6, 7), new(0.06f, 6, 7)).Build(), band, Vector3.Zero, parent: tail);
        // Chapas espalhadas.
        for (int i = 0; i < 26; i++)
        {
            var at = Ship + Vector2.FromAngle(Range(0, Mathf.Tau)) * Range(4, 15);
            if (WallDistance(at.X, at.Y) > -1) continue;
            Stand(WornBlock(Range(0.5f, 2.4f), 0.16f, Range(0.4f, 1.6f)), Pick([hull, burnt, band]), OnGround(at.X, at.Y, 0.1f), new Vector3(Range(-35, 35), Range(0, 360), Range(-35, 35)));
        }
    }

    /// <summary>Areia que escorre de cima dos paredões até o vale.</summary>
    private void BuildSandfalls()
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/mapa/sandfall.gdshader") };
        material.SetShaderParameter("noise", _noise);
        foreach (var direction in (Vector2[])[new(1, -0.42f), new(-1, 0.2f), new(-0.4f, -0.9f), new(0.85f, 0.5f), new(-0.8f, -0.62f)])
        {
            // Anda do vale para fora até a rocha.
            var way = direction.Normalized();
            Vector2 foot = way * 190;
            if (WallDistance(foot.X, foot.Y) > -1.5f) continue;
            while (WallDistance(foot.X, foot.Y) < -1.5f && foot.Length() < 290) foot += way * 0.5f;
            Vector2 lip = foot;
            while (WallDistance(lip.X, lip.Y) < 4.5f && lip.Length() < 300) lip += way * 0.5f;
            Vector3 top = OnGround(lip.X, lip.Y, 2.2f), end = OnGround(foot.X, foot.Y, 0.15f);
            var side = new Vector3(-way.Y, 0, way.X);
            var st = new SurfaceTool();
            st.Begin(Mesh.PrimitiveType.TriangleStrip);
            for (int i = 0; i <= 16; i++)
            {
                float t = i / 16f;
                // Sai da borda quase na horizontal e cai.
                var p = top.Lerp(end - new Vector3(way.X, 0, way.Y) * 2.5f, Mathf.Sqrt(t) * 0.9f + t * 0.1f) with { Y = Mathf.Lerp(top.Y, end.Y, t * t * 0.7f + t * 0.3f) };
                p.Y = Mathf.Max(p.Y, HeightAt(p.X, p.Z) + 0.35f);
                foreach (int s in (int[])[-1, 1])
                {
                    st.SetNormal(Vector3.Up);
                    st.SetUV(new Vector2((s + 1) / 2f, t));
                    st.AddVertex(p + side * s * Mathf.Lerp(0.9f, 1.9f, t));
                }
            }
            Stand(st.Commit(), material, Vector3.Zero).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            AddDust(18, 3.5f, end + Vector3.Up * 0.6f, new Vector3(2, 0.3f, 2), new Vector2(5, 4), 0.35f, 1.1f, 0.4f);
        }
    }

    /// <summary>Areia soprada rente ao chão e bancos de poeira que cobrem a borda do mundo.</summary>
    private void BuildDust()
    {
        AddDust(900, 9, new Vector3(0, 1, 0), new Vector3(220, 0.8f, 220), new Vector2(7, 2.6f), 0.1f, 4, 0.1f);
        for (int i = 0; i < 14; i++)
        {
            var at = Vector2.FromAngle(Mathf.Tau * (i + 0.5f) / 14) * 300;
            AddDust(9, 30, new Vector3(at.X, 22, at.Y), new Vector3(34, 4, 34), new Vector2(62, 22), 0.18f, 0.7f, 0);
        }
        AddDust(14, 16, new Vector3(RoadX(290), 3, 290), new Vector3(9, 2, 22), new Vector2(18, 8), 0.14f, 1.2f, 0);
    }

    private void AddDust(int amount, float life, Vector3 at, Vector3 spread, Vector2 size, float alpha, float speed, float rise) =>
        AddChild(new GpuParticles3D
        {
            Amount = amount, Lifetime = life, Preprocess = life, Position = at, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            VisibilityAabb = new Aabb(-spread - Vector3.One * 30, spread * 2 + Vector3.One * 60),
            ProcessMaterial = new ParticleProcessMaterial
            {
                EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box, EmissionBoxExtents = spread,
                Direction = new Vector3(1, rise, 0.4f), Spread = 8, Gravity = Vector3.Zero,
                InitialVelocityMin = speed * 0.6f, InitialVelocityMax = speed * 1.2f, ScaleMin = 0.6f, ScaleMax = 1.5f,
                AlphaCurve = new CurveTexture { Curve = Fade() },
            },
            DrawPass1 = new QuadMesh
            {
                Size = size,
                Material = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    AlbedoTexture = _puff ??= SoftPuff(), AlbedoColor = new Color("dfa873") with { A = alpha }, VertexColorUseAsAlbedo = true,
                    BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, ProximityFadeEnabled = true, ProximityFadeDistance = Mathf.Min(6, size.Y * 0.5f),
                },
            },
        });

    private Texture2D? _puff;

    /// <summary>Tufo de poeira: círculo macio rasgado por ruído.</summary>
    private static ImageTexture SoftPuff()
    {
        const int size = 128;
        FastNoiseLite noise = Noise(77, 0.028f, 4);
        var image = Image.CreateEmpty(size, size, true, Image.Format.Rgba8);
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
