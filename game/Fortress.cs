using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static IronGambit.HullBuilder;

namespace IronGambit;

/// <summary>
/// Prédio central, torre e bunker em escala real (1 unidade = 1 m; porta de 1,1 × 2,2 m, pavimento de 3 m).
/// Alvenaria com textura própria; só faixas, bandeiras e luzes levam a cor do time.
/// </summary>
internal static class Fortress
{
    /// <summary>Uma malha por material.</summary>
    private sealed class Kit
    {
        public readonly HullBuilder Stone = new(), Concrete = new(), Roof = new(), Iron = new(), Wood = new(), Sacks = new(), Dark = new(),
            Team = new();

        public StructureModels.Model Finish(HullBuilder? turret, Vector3 mount, Vector3[] muzzles, float height)
        {
            var parts = new List<(HullBuilder, Material)>
            {
                (Stone, Masonry("rock_face_03", new Color("8d897b"), 0.32f, new Vector2(1.1f, 0.5f), 0.6f)),
                (Concrete, Masonry("gravelly_sand", new Color("86847a"), 0.22f, new Vector2(2.4f, 1.2f), 0.28f)),
                (Roof, Masonry("rock_boulder_dry", new Color("5d6670"), 0.4f, new Vector2(0.45f, 0.35f), 0.7f)),
                (Iron, Masonry("green_metal_rust", new Color("8a8378"), 0.35f, Vector2.Zero, 0, metal: 0.6f)),
                (Wood, Masonry("rock_boulder_dry", new Color("6a4a2c"), 0.7f, new Vector2(3, 0.22f), 0.8f)),
                (Sacks, Masonry("gravelly_sand", new Color("a49770"), 0.9f, Vector2.Zero, 0)),
                (Dark, new StandardMaterial3D { AlbedoColor = new Color("0b0d0f"), Roughness = 0.3f }),
            };
            return new(Team.Build(), turret?.Build(), mount, muzzles, height)
            {
                Masonry = [.. parts.Where(p => !p.Item1.IsEmpty).Select(p => (p.Item1.Build(), p.Item2))],
            };
        }
    }

    private static readonly Dictionary<(string, Color), ShaderMaterial> Materials = [];

    internal static ShaderMaterial Masonry(string texture, Color tint, float scale, Vector2 course, float joints, float metal = 0)
    {
        if (Materials.TryGetValue((texture, tint), out var material)) return material;
        material = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/masonry.gdshader") };
        material.SetShaderParameter("albedo_map", Terrain.Texture($"{texture}_diffuse"));
        material.SetShaderParameter("normal_map", Terrain.Texture($"{texture}_nor_gl"));
        material.SetShaderParameter("tint", tint);
        material.SetShaderParameter("scale", scale);
        material.SetShaderParameter("course", course);
        material.SetShaderParameter("joints", joints);
        material.SetShaderParameter("metal", metal);
        return Materials[(texture, tint)] = material;
    }

    private static void Box(HullBuilder b, float x, float y, float z, float width, float height, float depth, float bevel = 0.04f)
    {
        var points = new Vector3[8];
        for (int i = 0; i < 8; i++)
            points[i] = new(x + ((i & 1) == 0 ? -width : width) / 2, y + ((i & 2) == 0 ? 0 : height), z + ((i & 4) == 0 ? -depth : depth) / 2);
        b.Hull(Paint.Armor, bevel, points);
    }

    /// <summary>Bloco com o topo recuado, como um muro inclinado.</summary>
    private static void Slope(HullBuilder b, Vector3 foot, float width, float depth, float topWidth, float topDepth, float height)
    {
        var points = new Vector3[8];
        for (int i = 0; i < 8; i++)
        {
            bool top = (i & 2) != 0;
            points[i] = foot + new Vector3(((i & 1) == 0 ? -1 : 1) * (top ? topWidth : width) / 2, top ? height : 0,
                ((i & 4) == 0 ? -1 : 1) * (top ? topDepth : depth) / 2);
        }
        b.Hull(Paint.Armor, 0.06f, points);
    }

    /// <summary>Ameias em volta de um quadrado de meia medida <paramref name="half"/>.</summary>
    private static void Crenels(HullBuilder b, float half, float y)
    {
        for (float t = -half + 0.4f; t <= half - 0.3f; t += 1.5f)
            foreach (int side in (int[])[-1, 1])
            {
                Box(b, t, y, side * (half - 0.2f), 0.8f, 0.8f, 0.4f);
                Box(b, side * (half - 0.2f), y, t, 0.4f, 0.8f, 0.8f);
            }
    }

    /// <summary>Janelas de tamanho real nas quatro faces de um bloco quadrado.</summary>
    private static void Windows(Kit k, Vector3 center, float half, float y, int count)
    {
        for (int i = 0; i < count; i++)
        {
            float t = (i - (count - 1) / 2f) * (half * 2 - 1.5f) / count;
            foreach (int side in (int[])[-1, 1])
            {
                Window(new(center.X + t, y, center.Z + side * half), new(1, 0, 0), new(0, 0, side));
                Window(new(center.X + side * half, y, center.Z + t), new(0, 0, 1), new(side, 0, 0));
            }
        }

        void Window(Vector3 at, Vector3 along, Vector3 outward)
        {
            Panel(k.Stone, at + Vector3.Down * 0.18f, 1.4f, 0.18f, 0.3f);
            Panel(k.Dark, at, 1, 1.4f, 0.08f);
            Panel(k.Wood, at, 0.1f, 1.4f, 0.14f);
            Panel(k.Stone, at + Vector3.Up * 1.4f, 1.4f, 0.22f, 0.22f);

            void Panel(HullBuilder b, Vector3 foot, float width, float height, float depth)
            {
                var size = along.Abs() * width + outward.Abs() * depth;
                Box(b, foot.X, foot.Y, foot.Z, size.X, height, size.Z, 0.02f);
            }
        }
    }

    private static void Sandbags(HullBuilder b, Vector3 from, Vector3 to, int rows)
    {
        Vector3 line = to - from, along = line.Normalized(), across = along.Cross(Vector3.Up);
        for (int row = 0; row < rows; row++)
            for (float t = 0.35f + row % 2 * 0.3f; t < line.Length() - 0.2f; t += 0.68f)
            {
                Vector3 at = from + along * t + Vector3.Up * (row * 0.24f + 0.13f);
                b.Rod(Paint.Armor, at - along * 0.3f, at + along * 0.3f, 0.17f, 0.17f, 8);
                b.Rod(Paint.Armor, at - across * 0.05f, at + across * 0.05f, 0.2f, 0.2f, 6);
            }
    }

    private static void Crate(Kit k, Vector3 foot, float size)
    {
        Box(k.Wood, foot.X, foot.Y, foot.Z, size, size, size);
        Box(k.Iron, foot.X, foot.Y + size * 0.45f, foot.Z, size + 0.05f, 0.08f, size + 0.05f);
    }

    private static void Barrel(Kit k, Vector3 foot)
    {
        k.Iron.Rod(Paint.Armor, foot, foot + Vector3.Up * 1.1f, 0.38f, 0.38f, 12);
        foreach (float y in (float[])[0.25f, 0.8f]) k.Iron.Rod(Paint.Armor, foot + Vector3.Up * y, foot + Vector3.Up * (y + 0.08f), 0.41f, 0.41f, 12);
    }

    private static void Flag(Kit k, Vector3 foot, float height)
    {
        k.Iron.Rod(Paint.Armor, foot, foot + Vector3.Up * height, 0.08f, 0.05f, 6);
        k.Team.Hull(Paint.Accent, 0.01f, foot + new Vector3(0, height, 0), foot + new Vector3(0, height - 1.4f, 0),
            foot + new Vector3(2.4f, height - 0.2f, 0), foot + new Vector3(2.4f, height - 1.2f, 0),
            foot + new Vector3(0, height, 0.06f), foot + new Vector3(0, height - 1.4f, 0.06f));
    }

    private static void Pyramid(HullBuilder b, Vector3 center, float half, float height) => b.Hull(Paint.Armor, 0.05f,
        center + new Vector3(-half, 0, -half), center + new Vector3(half, 0, -half), center + new Vector3(-half, 0, half),
        center + new Vector3(half, 0, half), center + Vector3.Up * height);

    /// <summary>Fortaleza de 24 × 24 m: muralha com quatro torreões e uma torre de menagem de quatro pavimentos.</summary>
    public static StructureModels.Model Core()
    {
        var k = new Kit();
        Box(k.Concrete, 0, 0, 0, 23.8f, 0.3f, 23.8f);

        // Muralha, com o portão na frente (-Z).
        foreach (int side in (int[])[-1, 1])
        {
            Slope(k.Stone, new(side * 10.6f, 0.3f, 0), 1.8f, 19, 1.2f, 19, 5);
            Box(k.Stone, side * 6.1f, 0.3f, -10.6f, 7, 5, 1.4f);
            Sandbags(k.Sacks, new(side * 2.4f, 0.3f, -11.5f), new(side * 7, 0.3f, -11.5f), 4);
        }
        Slope(k.Stone, new(0, 0.3f, 10.6f), 19, 1.8f, 19, 1.2f, 5);
        foreach (int side in (int[])[-1, 1])
        {
            for (float t = -8.5f; t <= 8.5f; t += 1.7f)
            {
                Box(k.Stone, side * 10.9f, 5.3f, t, 0.5f, 0.8f, 0.9f);
                Box(k.Stone, t, 5.3f, side * 10.9f, 0.9f, 0.8f, 0.5f);
            }
            Box(k.Stone, side * 2.2f, 0.3f, -10.6f, 1.2f, 6.4f, 2);
        }
        Box(k.Stone, 0, 4.9f, -10.6f, 5.6f, 1.8f, 2);
        Box(k.Dark, 0, 0.3f, -10.2f, 3.2f, 4.2f, 0.3f);
        foreach (int side in (int[])[-1, 1]) Box(k.Wood, side * 0.8f, 0.3f, -10.4f, 1.55f, 4.1f, 0.2f);
        Box(k.Team, 0, 5.5f, -11.65f, 4.4f, 0.5f, 0.1f);

        // Torreões dos cantos.
        foreach (int x in (int[])[-1, 1])
            foreach (int z in (int[])[-1, 1])
            {
                var at = new Vector3(x * 9.4f, 0.3f, z * 9.4f);
                Box(k.Stone, at.X, 0.3f, at.Z, 5, 10, 5);
                Box(k.Concrete, at.X, 10.3f, at.Z, 5.6f, 0.5f, 5.6f);
                Windows(k, at, 2.5f, 7, 1);
                foreach (int sx in (int[])[-1, 1])
                    foreach (int sz in (int[])[-1, 1])
                        Box(k.Wood, at.X + sx * 2.4f, 10.8f, at.Z + sz * 2.4f, 0.25f, 2.3f, 0.25f);
                Pyramid(k.Roof, new(at.X, 13.1f, at.Z), 3.1f, 3.6f);
                Box(k.Team, at.X, 9.3f, at.Z, 5.12f, 0.45f, 5.12f);
            }

        // Torre de menagem.
        Box(k.Stone, 0, 0.3f, 1, 12.6f, 1.2f, 12.6f);
        Box(k.Stone, 0, 0.3f, 1, 12, 13, 12);
        foreach (float y in (float[])[4.2f, 7.6f, 11]) Windows(k, new(0, 0, 1), 6, y, 4);
        foreach (float y in (float[])[3.4f, 6.8f, 10.2f]) Box(k.Concrete, 0, y, 1, 12.35f, 0.3f, 12.35f);
        Box(k.Concrete, 0, 13.3f, 1, 13.2f, 0.6f, 13.2f);
        Crenels(k.Concrete, 6.6f, 13.9f);
        Box(k.Wood, 0, 0.3f, -5.15f, 1.4f, 2.4f, 0.2f);
        Box(k.Stone, 0, 2.7f, -5.2f, 2.2f, 0.4f, 0.5f);

        // Segundo corpo, telhado e antena.
        Box(k.Stone, 0, 13.9f, 2.5f, 7, 5, 7);
        Windows(k, new(0, 0, 2.5f), 3.5f, 15.2f, 2);
        Box(k.Concrete, 0, 18.9f, 2.5f, 7.8f, 0.4f, 7.8f);
        Box(k.Team, 0, 18.2f, 2.5f, 7.15f, 0.5f, 7.15f);
        Pyramid(k.Roof, new(0, 19.3f, 2.5f), 4.2f, 4.5f);
        k.Iron.Rod(Paint.Armor, new(0, 23.5f, 2.5f), new(0, 29, 2.5f), 0.18f, 0.06f, 8);
        foreach (float y in (float[])[25.5f, 27]) Box(k.Iron, 0, y, 2.5f, 2.2f, 0.1f, 0.1f);
        StructureModels.Turned(k.Team, Paint.Glow, new(0, 29, 2.5f), 10, (0, 0.2f), (0.4f, 0.25f), (0.6f, 0.05f));

        Flag(k, new(-6, 13.9f, -4.5f), 5);
        Flag(k, new(6, 13.9f, -4.5f), 5);
        for (int i = 0; i < 3; i++) Crate(k, new(5 + i * 1.3f, 0.3f, -8), 1.1f);
        Crate(k, new(5.6f, 1.4f, -8), 0.9f);
        for (int i = 0; i < 4; i++) Barrel(k, new(-8 + i * 0.95f, 0.3f, -7.8f));

        var turret = new HullBuilder();
        StructureModels.Turned(turret, Paint.Armor, Vector3.Zero, 14, (0, 1.6f), (0.9f, 1.4f), (1.4f, 0.8f));
        foreach (int x in (int[])[-1, 1]) turret.Rod(Paint.Steel, new(x * 0.5f, 0.6f, -1.1f), new(x * 0.5f, 0.6f, -4.2f), 0.2f, 0.14f);
        return k.Finish(turret, new(0, 13.9f, -2.8f), [new(-0.5f, 0.6f, -4.2f), new(0.5f, 0.6f, -4.2f)], 24);
    }

    /// <summary>Torre de vigia de 6 × 6 m: treliça de 10 m, passarela e um canhão com escudo para quatro pessoas.</summary>
    public static StructureModels.Model Tower()
    {
        var k = new Kit();
        const float deck = 10;
        Vector3 Leg(int x, int z, float y) => new Vector3(x, 0, z) * Mathf.Lerp(2.6f, 1.8f, y / deck) + Vector3.Up * y;

        foreach (int x in (int[])[-1, 1])
            foreach (int z in (int[])[-1, 1])
            {
                Box(k.Concrete, x * 2.6f, 0, z * 2.6f, 0.8f, 0.5f, 0.8f);
                k.Iron.Rod(Paint.Armor, Leg(x, z, 0), Leg(x, z, deck), 0.18f, 0.15f, 8);
            }
        for (int level = 0; level < 3; level++)
        {
            float low = 0.4f + level * 3.2f, high = low + 3.2f;
            foreach (var (ax, az, bx, bz) in ((int, int, int, int)[])[(-1, -1, 1, -1), (1, -1, 1, 1), (1, 1, -1, 1), (-1, 1, -1, -1)])
            {
                k.Iron.Rod(Paint.Armor, Leg(ax, az, low), Leg(bx, bz, high), 0.07f, 0.07f, 6);
                k.Iron.Rod(Paint.Armor, Leg(bx, bz, low), Leg(ax, az, high), 0.07f, 0.07f, 6);
                k.Iron.Rod(Paint.Armor, Leg(ax, az, high), Leg(bx, bz, high), 0.1f, 0.1f, 6);
            }
        }

        // Passarela com guarda-corpo na altura de uma pessoa.
        Box(k.Wood, 0, deck, 0, 5.2f, 0.3f, 5.2f);
        for (float t = -2.5f; t <= 2.51f; t += 1.25f)
            foreach (int side in (int[])[-1, 1])
            {
                Box(k.Iron, t, deck + 0.3f, side * 2.5f, 0.1f, 1.1f, 0.1f, 0.02f);
                Box(k.Iron, side * 2.5f, deck + 0.3f, t, 0.1f, 1.1f, 0.1f, 0.02f);
            }
        foreach (int side in (int[])[-1, 1])
        {
            Box(k.Iron, 0, deck + 1.35f, side * 2.5f, 5.1f, 0.1f, 0.1f, 0.02f);
            Box(k.Iron, side * 2.5f, deck + 1.35f, 0, 0.1f, 0.1f, 5.1f, 0.02f);
            Box(k.Team, 0, deck - 0.05f, side * 2.62f, 5.3f, 0.35f, 0.06f, 0.01f);
            Box(k.Team, side * 2.62f, deck - 0.05f, 0, 0.06f, 0.35f, 5.3f, 0.01f);
        }
        Sandbags(k.Sacks, new(-2.3f, deck + 0.3f, -2.2f), new(2.3f, deck + 0.3f, -2.2f), 3);

        // Escada de marinheiro atrás.
        foreach (int side in (int[])[-1, 1]) k.Iron.Rod(Paint.Armor, new(side * 0.3f, 0, 2.95f), new(side * 0.3f, deck + 1.3f, 2.35f), 0.05f, 0.05f, 6);
        for (float y = 0.3f; y < deck; y += 0.35f)
        {
            float z = Mathf.Lerp(2.95f, 2.35f, y / (deck + 1.3f));
            k.Iron.Rod(Paint.Armor, new(-0.3f, y, z), new(0.3f, y, z), 0.025f, 0.025f, 5);
        }
        Crate(k, new(1.7f, deck + 0.3f, 1.6f), 0.8f);

        var turret = new HullBuilder();
        StructureModels.Turned(turret, Paint.Metal, Vector3.Zero, 12, (0, 0.6f), (0.9f, 0.45f));
        turret.Hull(Paint.Armor, 0.06f, new(-1.4f, 0.5f, -0.7f), new(1.4f, 0.5f, -0.7f), new(-1.2f, 2.2f, -0.45f), new(1.2f, 2.2f, -0.45f),
            new(-1.4f, 0.5f, -0.55f), new(1.4f, 0.5f, -0.55f), new(-1.2f, 2.2f, -0.3f), new(1.2f, 2.2f, -0.3f));
        turret.Hull(Paint.Metal, 0.06f, new(-0.45f, 0.9f, -0.4f), new(0.45f, 0.9f, -0.4f), new(-0.45f, 1.6f, -0.4f), new(0.45f, 1.6f, -0.4f),
            new(-0.45f, 0.9f, 1.1f), new(0.45f, 0.9f, 1.1f), new(-0.45f, 1.6f, 1.1f), new(0.45f, 1.6f, 1.1f));
        turret.Rod(Paint.Steel, new(0, 1.3f, -0.6f), new(0, 1.3f, -3.8f), 0.18f, 0.13f);
        turret.Rod(Paint.Metal, new(0, 1.3f, -3.8f), new(0, 1.3f, -4.2f), 0.2f, 0.2f);
        StructureModels.Turned(turret, Paint.Accent, new(0, 2.2f, -0.4f), 8, (0, 0.2f), (0.15f, 0.15f));
        return k.Finish(turret, new(0, deck + 0.3f, 0), [new(0, 1.3f, -4.2f)], 13);
    }

    /// <summary>Bunker de 8 × 8 m por fora e 3,5 m: paredes de 1 m, frestas de tiro e porta atrás.</summary>
    public static StructureModels.Model Bunker()
    {
        var k = new Kit();
        Box(k.Concrete, 0, 0, 0, 7.9f, 0.2f, 7.9f);
        Slope(k.Concrete, new(0, 0.2f, 0), 7.6f, 7.6f, 6.6f, 6.6f, 2.3f);
        Slope(k.Concrete, new(0, 2.5f, 0), 7.4f, 7.4f, 6.8f, 6.8f, 0.8f);
        k.Team.Hull(Paint.Accent, 0.02f, new(-3.72f, 2.5f, -3.72f), new(3.72f, 2.5f, -3.72f), new(-3.72f, 2.5f, 3.72f), new(3.72f, 2.5f, 3.72f),
            new(-3.69f, 2.68f, -3.69f), new(3.69f, 2.68f, -3.69f), new(-3.69f, 2.68f, 3.69f), new(3.69f, 2.68f, 3.69f));

        // Frestas na frente e nos lados.
        foreach (float x in (float[])[-1.9f, 0, 1.9f])
        {
            Box(k.Dark, x, 1.45f, -3.45f, 1.1f, 0.3f, 0.35f, 0.02f);
            Box(k.Concrete, x, 1.75f, -3.5f, 1.4f, 0.2f, 0.55f);
        }
        foreach (int side in (int[])[-1, 1])
            foreach (float z in (float[])[-1.6f, 1.2f])
            {
                Box(k.Dark, side * 3.45f, 1.45f, z, 0.35f, 0.3f, 1.1f, 0.02f);
                Box(k.Concrete, side * 3.5f, 1.75f, z, 0.55f, 0.2f, 1.4f);
            }

        // Porta de aço atrás, com marco.
        Box(k.Concrete, 0, 0.2f, 3.55f, 2, 2.6f, 0.6f);
        Box(k.Iron, 0, 0.2f, 3.82f, 1.1f, 2.2f, 0.12f);
        Box(k.Dark, 0, 1.8f, 3.9f, 0.5f, 0.12f, 0.04f, 0.01f);

        Sandbags(k.Sacks, new(-3.2f, 3.3f, -3), new(3.2f, 3.3f, -3), 2);
        foreach (int side in (int[])[-1, 1])
        {
            Sandbags(k.Sacks, new(side * 3, 3.3f, -2.6f), new(side * 3, 3.3f, 0.5f), 2);
            Sandbags(k.Sacks, new(side * 1.3f, 0.2f, 3.8f), new(side * 3.9f, 0.2f, 3.8f), 4);
            k.Iron.Rod(Paint.Armor, new(side * 2.2f, 3.3f, 2.2f), new(side * 2.2f, 4.2f, 2.2f), 0.18f, 0.18f, 8);
            StructureModels.Turned(k.Iron, Paint.Armor, new(side * 2.2f, 4.2f, 2.2f), 8, (0, 0.34f), (0.18f, 0.08f));
        }
        Crate(k, new(-1, 3.3f, 1.8f), 0.8f);
        Crate(k, new(0, 3.3f, 2), 0.6f);

        var turret = new HullBuilder();
        StructureModels.Turned(turret, Paint.Armor, Vector3.Zero, 10, (0, 1.1f), (0.45f, 0.95f), (0.75f, 0.5f));
        foreach (int side in (int[])[-1, 1]) turret.Rod(Paint.Steel, new(side * 0.3f, 0.35f, -0.8f), new(side * 0.3f, 0.35f, -2.2f), 0.09f, 0.07f);
        return k.Finish(turret, new(0, 3.3f, 0), [new(-0.3f, 0.35f, -2.2f), new(0.3f, 0.35f, -2.2f)], 4.4f);
    }
}
