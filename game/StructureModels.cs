using System;
using System.Collections.Generic;
using Godot;
using IronGambit.Sim;
using static IronGambit.HullBuilder;

namespace IronGambit;

/// <summary>Malhas das construções. Metros, frente em -Z, chão em y = 0.</summary>
public static class StructureModels
{
    /// <param name="Body">Parte fixa.</param>
    /// <param name="Turret">Parte que gira para mirar, ou nula.</param>
    /// <param name="Mount">Onde a torre se apoia.</param>
    /// <param name="Muzzles">Bocas das armas a partir do apoio.</param>
    public sealed record Model(ArrayMesh Body, ArrayMesh? Turret, Vector3 Mount, Vector3[] Muzzles, float Height)
    {
        /// <summary>Alvenaria, concreto e madeira, com materiais próprios; Body leva a pintura do time.</summary>
        public (ArrayMesh Mesh, Material Material)[] Masonry { get; init; } = [];
    }

    private static readonly Dictionary<string, Model> Cache = [];

    public static Model Get(StructureDef def)
    {
        // A Sobrevivência usa as mesmas construções em escala real, maiores.
        string key = $"{def.Id}:{def.SizeX}";
        if (Cache.TryGetValue(key, out var model)) return model;
        if (def.Id == "core" && def.SizeX >= 20) return Cache[key] = Fortress.Core();
        if (def.Id == "tower" && def.SizeX >= 6) return Cache[key] = Fortress.Tower();
        if (def.Id == "bunker" && def.SizeX >= 8) return Cache[key] = Fortress.Bunker();
        return Cache[key] = def.Id switch
        {
            "core" => Core(), "hive" => Hive(), "nest" => Nest(), "forge" => Forge(),
            "refinery" => Refinery(), "tower" => Tower(), "bunker" => Bunker(), "wall" => Wall(),
            "generator" => Generator(), "pylon" => Pylon(), "depot" => Depot(),
            _ => throw new KeyNotFoundException($"Construção sem modelo: {def.Id}"),
        };
    }

    private static Vector3[] Box(float x, float y, float z, float halfX, float halfY, float halfZ)
    {
        var corners = new Vector3[8];
        for (int i = 0; i < 8; i++)
            corners[i] = new(x + ((i & 1) == 0 ? -halfX : halfX), y + ((i & 2) == 0 ? -halfY : halfY), z + ((i & 4) == 0 ? -halfZ : halfZ));
        return corners;
    }

    /// <summary>Bloco com o topo menor que a base.</summary>
    private static HullBuilder Block(this HullBuilder b, Paint paint, Vector3 center, float bottomX, float bottomZ, float topX, float topZ, float height, float bevel = 0.08f)
    {
        var points = new Vector3[8];
        for (int i = 0; i < 8; i++)
        {
            bool top = (i & 4) != 0;
            points[i] = center + new Vector3((i & 1) == 0 ? -1 : 1, 0, 0) * (top ? topX : bottomX)
                + new Vector3(0, 0, (i & 2) == 0 ? -1 : 1) * (top ? topZ : bottomZ) + Vector3.Up * (top ? height : 0);
        }
        return b.Hull(paint, bevel, points);
    }

    /// <summary>Peça redonda em pé: pares de altura e raio, fechada embaixo e em cima.</summary>
    internal static HullBuilder Turned(this HullBuilder b, Paint paint, Vector3 origin, int sides, params (float Y, float R)[] profile)
    {
        var points = new List<Vector2> { new(profile[0].Y, 0) };
        foreach (var (y, r) in profile) points.Add(new(y, r));
        points.Add(new(profile[^1].Y, 0));
        return b.Lathe(paint, origin, Vector3.Up, sides, [.. points]);
    }

    /// <summary>Laje sob a construção, com caixas, tambores e tubos encostados nas bordas.</summary>
    private static HullBuilder Yard(this HullBuilder b, float halfWidth, float halfDepth, int seed)
    {
        b.Block(Paint.Metal, Vector3.Zero, halfWidth, halfDepth, halfWidth - 0.08f, halfDepth - 0.08f, 0.12f, 0.03f);
        var random = new Random(seed);
        foreach (int x in (int[])[-1, 1])
            foreach (int z in (int[])[-1, 1])
            {
                var at = new Vector3(x * (halfWidth - 0.45f), 0.12f, z * (halfDepth - 0.45f));
                switch (random.Next(3))
                {
                    case 0:
                        b.Block(Paint.Armor, at, 0.32f, 0.3f, 0.3f, 0.28f, 0.5f, 0.04f);
                        b.Block(Paint.Accent, at + Vector3.Up * 0.5f, 0.2f, 0.18f, 0.18f, 0.16f, 0.06f, 0.02f);
                        break;
                    case 1:
                        b.Turned(Paint.Steel, at, 10, (0, 0.22f), (0.55f, 0.22f));
                        b.Turned(Paint.Armor, at - new Vector3(x * 0.45f, 0, 0), 10, (0, 0.2f), (0.48f, 0.2f));
                        break;
                    default:
                        b.Rod(Paint.Steel, at, at + Vector3.Up * 1.7f, 0.05f, 0.03f, 6);
                        b.Turned(Paint.Glow, at + Vector3.Up * 1.7f, 8, (0, 0.07f), (0.1f, 0.05f));
                        break;
                }
            }
        // Balizas na frente.
        for (int i = -2; i <= 2; i++)
            b.Hull(Paint.Ember, 0.01f, Box(i * halfWidth * 0.3f, 0.14f, -halfDepth + 0.12f, 0.12f, 0.03f, 0.05f));
        return b;
    }

    private static Model Core()
    {
        var b = new HullBuilder().Yard(4, 4, 1);
        b.Turned(Paint.Metal, Vector3.Zero, 8, (0, 4.2f), (0.5f, 4.1f), (0.7f, 3.6f));
        b.Turned(Paint.Armor, new(0, 0.7f, 0), 8, (0, 3.5f), (1.6f, 3.1f), (2.2f, 2.2f));
        b.Turned(Paint.Accent, new(0, 2.9f, 0), 8, (0, 2.3f), (0.25f, 2.2f));
        b.Turned(Paint.Armor, new(0, 3.15f, 0), 8, (0, 1.7f), (0.9f, 1.2f), (1.1f, 0.7f));
        b.Turned(Paint.Steel, new(0, 4.25f, 0), 12, (0, 0.35f), (1.2f, 0.25f));
        b.Turned(Paint.Glow, new(0, 5.45f, 0), 16, (0, 0.3f), (0.25f, 0.62f), (0.75f, 0.62f), (1f, 0.3f));
        // Quatro contrafortes com antenas.
        foreach (int x in (int[])[-1, 1])
            foreach (int z in (int[])[-1, 1])
            {
                b.Block(Paint.Armor, new(x * 2.7f, 0.4f, z * 2.7f), 0.95f, 0.95f, 0.55f, 0.55f, 2.6f, 0.12f);
                b.Block(Paint.Accent, new(x * 2.7f, 3f, z * 2.7f), 0.6f, 0.6f, 0.45f, 0.45f, 0.3f);
                b.Rod(Paint.Steel, new(x * 2.7f, 3.3f, z * 2.7f), new(x * 2.7f, 5f, z * 2.7f), 0.09f, 0.03f);
                b.Cable(Paint.Metal, 0.11f, new(x * 2.4f, 2.6f, z * 2.4f), new(x * 1.9f, 3.5f, z * 1.9f), new(x * 1.1f, 3.4f, z * 1.1f));
            }
        var turret = new HullBuilder();
        turret.Turned(Paint.Armor, Vector3.Zero, 12, (0, 0.9f), (0.45f, 0.75f));
        foreach (int x in (int[])[-1, 1]) turret.Rod(Paint.Steel, new(x * 0.45f, 0.25f, -0.5f), new(x * 0.45f, 0.25f, -2.4f), 0.16f, 0.12f);
        return new(b.Build(), turret.Build(), new(0, 3.4f, -1.9f), [new(-0.45f, 0.25f, -2.4f), new(0.45f, 0.25f, -2.4f)], 6.5f);
    }

    /// <summary>Colmeia: cúpula com bocas de saída dos drones.</summary>
    private static Model Hive()
    {
        var b = new HullBuilder().Yard(3, 3, 2);
        b.Turned(Paint.Metal, Vector3.Zero, 6, (0, 2.95f), (0.35f, 2.9f));
        b.Turned(Paint.Armor, new(0, 0.35f, 0), 6, (0, 2.6f), (1.1f, 2.45f), (2.0f, 1.7f), (2.5f, 0.9f));
        b.Turned(Paint.Accent, new(0, 1.35f, 0), 6, (0, 2.53f), (0.22f, 2.45f));
        b.Turned(Paint.Steel, new(0, 2.85f, 0), 6, (0, 0.55f), (0.35f, 0.4f));
        b.Turned(Paint.Glow, new(0, 3.2f, 0), 6, (0, 0.3f), (0.2f, 0.25f));
        for (int i = 0; i < 3; i++)
        {
            float x = (i - 1) * 1.3f;
            b.Hull(Paint.Metal, 0.05f, Box(x, 0.7f, -2.35f, 0.5f, 0.5f, 0.28f));
            b.Hull(Paint.Ember, 0.02f, Box(x, 0.62f, -2.62f, 0.34f, 0.3f, 0.04f));
            b.Hull(Paint.Accent, 0.04f, Box(x, 1.3f, -2.38f, 0.55f, 0.1f, 0.34f));
        }
        return new(b.Build(), null, default, [], 3.5f);
    }

    /// <summary>Ninho: hangar aberto na frente, com garras, onde as aranhas são montadas.</summary>
    private static Model Nest()
    {
        var b = new HullBuilder().Yard(3, 3, 3);
        b.Block(Paint.Metal, Vector3.Zero, 3, 3, 2.85f, 2.85f, 0.3f);
        foreach (int side in (int[])[-1, 1])
        {
            b.Block(Paint.Armor, new(side * 2.25f, 0.3f, 0.2f), 0.7f, 2.5f, 0.45f, 2.1f, 2.6f, 0.12f);
            b.Block(Paint.Accent, new(side * 2.25f, 2.9f, 0.2f), 0.5f, 2.1f, 0.4f, 1.9f, 0.22f);
            b.Cable(Paint.Metal, 0.18f, new(side * 2.2f, 3.1f, -1.4f), new(side * 1.5f, 4.1f, -2.2f), new(side * 0.9f, 3.0f, -2.75f));
            b.Cable(Paint.Metal, 0.18f, new(side * 2.2f, 3.1f, 1.2f), new(side * 1.3f, 4.2f, 0.8f), new(0, 3.9f, 0.4f));
        }
        b.Block(Paint.Armor, new(0, 0.3f, 2.15f), 2.3f, 0.6f, 1.9f, 0.4f, 2.9f, 0.12f);
        b.Block(Paint.Armor, new(0, 2.9f, 1.0f), 1.9f, 1.4f, 1.4f, 1.0f, 0.45f);
        b.Hull(Paint.Ember, 0.02f, Box(0, 1.3f, 1.5f, 1.2f, 0.55f, 0.04f));
        b.Hull(Paint.Glow, 0.02f, Box(0, 3.45f, 1.0f, 0.5f, 0.06f, 0.2f));
        return new(b.Build(), null, default, [], 4.3f);
    }

    /// <summary>Forja: galpão alto com chaminés.</summary>
    private static Model Forge()
    {
        var b = new HullBuilder().Yard(3, 3, 4);
        b.Block(Paint.Metal, Vector3.Zero, 3, 3, 2.9f, 2.9f, 0.4f);
        b.Block(Paint.Armor, new(0, 0.4f, 0.1f), 2.75f, 2.6f, 2.4f, 2.2f, 3.0f, 0.18f);
        b.Block(Paint.Accent, new(0, 3.4f, 0.1f), 2.45f, 2.25f, 2.3f, 2.1f, 0.22f);
        b.Block(Paint.Armor, new(0, 3.62f, 0.3f), 1.7f, 1.6f, 1.2f, 1.1f, 0.8f, 0.14f);
        foreach (int side in (int[])[-1, 1])
        {
            b.Turned(Paint.Metal, new(side * 1.75f, 3.5f, 1.5f), 14, (0, 0.55f), (1.8f, 0.42f), (2.0f, 0.55f), (2.3f, 0.5f));
            b.Turned(Paint.Ember, new(side * 1.75f, 5.82f, 1.5f), 14, (0, 0.38f), (0.02f, 0.38f));
            b.Cable(Paint.Steel, 0.14f, new(side * 2.4f, 0.6f, -1.8f), new(side * 2.8f, 2f, -0.8f), new(side * 2.6f, 2.6f, 0.9f), new(side * 1.75f, 3.7f, 1.5f));
        }
        // Portão grande.
        b.Hull(Paint.Metal, 0.08f, Box(0, 1.55f, -2.45f, 1.55f, 1.25f, 0.18f));
        for (int i = 0; i < 4; i++) b.Hull(Paint.Ember, 0.02f, Box(0, 0.75f + i * 0.55f, -2.66f, 1.3f, 0.08f, 0.03f));
        return new(b.Build(), null, default, [], 5.5f);
    }

    private static Model Refinery()
    {
        var b = new HullBuilder().Yard(2, 2, 5);
        b.Block(Paint.Metal, Vector3.Zero, 2, 2, 1.9f, 1.9f, 0.25f);
        foreach (var (x, z) in ((float, float)[])[(-0.9f, 0.6f), (0.9f, 0.6f)])
        {
            b.Turned(Paint.Armor, new(x, 0.25f, z), 16, (0, 0.82f), (2.2f, 0.82f), (2.6f, 0.45f));
            b.Turned(Paint.Accent, new(x, 1.5f, z), 16, (0, 0.86f), (0.3f, 0.86f));
            b.Cable(Paint.Steel, 0.1f, new(x, 2.8f, z), new(x * 0.7f, 3.2f, -0.1f), new(x * 0.3f, 1.6f, -1.0f));
        }
        b.Block(Paint.Armor, new(0, 0.25f, -1.1f), 1.2f, 0.7f, 0.9f, 0.5f, 1.2f);
        b.Turned(Paint.Glow, new(0, 1.45f, -1.1f), 12, (0, 0.28f), (0.14f, 0.2f));
        b.Rod(Paint.Metal, new(0, 0.25f, 1.6f), new(0, 4f, 1.6f), 0.18f, 0.12f);
        b.Turned(Paint.Ember, new(0, 4f, 1.6f), 12, (0, 0.16f), (0.25f, 0.02f));
        return new(b.Build(), null, default, [], 3.4f);
    }

    private static Model Tower()
    {
        var b = new HullBuilder().Yard(2, 2, 6);
        b.Turned(Paint.Metal, Vector3.Zero, 6, (0, 2f), (0.45f, 1.85f));
        b.Turned(Paint.Armor, new(0, 0.45f, 0), 6, (0, 1.45f), (0.8f, 1.0f), (3.6f, 0.75f), (4.1f, 1.15f));
        b.Turned(Paint.Accent, new(0, 3.2f, 0), 6, (0, 0.9f), (0.3f, 0.9f));
        for (int i = 0; i < 3; i++)
        {
            float a = i * Mathf.Tau / 3;
            var out_ = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
            b.Rod(Paint.Steel, out_ * 1.7f + Vector3.Up * 0.3f, out_ * 0.85f + Vector3.Up * 3.3f, 0.13f, 0.1f);
        }
        var t = new HullBuilder();
        t.Block(Paint.Armor, new(0, 0, 0.1f), 0.95f, 1.0f, 0.65f, 0.7f, 0.95f, 0.14f);
        t.Block(Paint.Accent, new(0, 0.95f, 0.2f), 0.45f, 0.5f, 0.35f, 0.4f, 0.14f);
        t.Rod(Paint.Metal, new(0, 0.45f, -0.7f), new(0, 0.45f, -1.6f), 0.3f, 0.26f);
        t.Rod(Paint.Steel, new(0, 0.45f, -1.6f), new(0, 0.45f, -3.1f), 0.17f, 0.14f);
        t.Rod(Paint.Metal, new(0, 0.45f, -3.1f), new(0, 0.45f, -3.45f), 0.23f, 0.23f);
        t.Turned(Paint.Glow, new(0, 1.09f, 0.3f), 10, (0, 0.13f), (0.1f, 0.08f));
        return new(b.Build(), t.Build(), new(0, 4.55f, 0), [new(0, 0.45f, -3.45f)], 5.6f);
    }

    private static Model Bunker()
    {
        var b = new HullBuilder().Yard(3, 2, 7);
        b.Block(Paint.Metal, Vector3.Zero, 2.95f, 1.95f, 2.85f, 1.85f, 0.3f);
        b.Block(Paint.Armor, new(0, 0.3f, 0), 2.8f, 1.8f, 2.1f, 1.1f, 1.5f, 0.2f);
        b.Hull(Paint.Metal, 0.03f, Box(0, 1.25f, -1.45f, 1.9f, 0.14f, 0.12f)); // fresta de tiro
        b.Hull(Paint.Ember, 0.01f, Box(0, 1.25f, -1.58f, 1.6f, 0.05f, 0.02f));
        b.Block(Paint.Accent, new(0, 1.8f, 0), 1.9f, 0.9f, 1.75f, 0.8f, 0.14f);
        foreach (int side in (int[])[-1, 1])
        {
            b.Turned(Paint.Armor, new(side * 1.25f, 1.9f, 0), 8, (0, 0.62f), (0.35f, 0.5f));
            for (int i = 0; i < 3; i++) b.Block(Paint.Metal, new(side * (2.75f - i * 0.02f), 0.3f, -1.1f + i * 1.1f), 0.2f, 0.35f, 0.1f, 0.3f, 0.9f);
        }
        var t = new HullBuilder();
        foreach (int side in (int[])[-1, 1])
        {
            t.Hull(Paint.Armor, 0.06f, Box(side * 1.25f, 0.2f, 0, 0.3f, 0.2f, 0.4f));
            t.Rod(Paint.Steel, new(side * 1.25f, 0.22f, -0.35f), new(side * 1.25f, 0.22f, -1.5f), 0.08f, 0.07f);
        }
        return new(b.Build(), t.Build(), new(0, 2.25f, 0), [new(-1.25f, 0.22f, -1.5f), new(1.25f, 0.22f, -1.5f)], 2.8f);
    }

    /// <summary>Gerador: tambor com anéis acesos.</summary>
    private static Model Generator()
    {
        var b = new HullBuilder().Yard(2, 2, 8);
        b.Turned(Paint.Metal, Vector3.Zero, 10, (0, 1.6f), (0.4f, 1.5f));
        b.Turned(Paint.Armor, new(0, 0.4f, 0), 10, (0, 1.2f), (2.2f, 1.1f));
        for (int i = 0; i < 3; i++) b.Turned(Paint.Glow, new(0, 0.8f + i * 0.55f, 0), 16, (0, 1.28f), (0.14f, 1.28f));
        b.Turned(Paint.Accent, new(0, 2.6f, 0), 10, (0, 1.15f), (0.35f, 0.8f));
        b.Rod(Paint.Steel, new(0, 2.9f, 0), new(0, 3.9f, 0), 0.14f, 0.08f);
        return new(b.Build(), null, default, [], 3.9f);
    }

    /// <summary>Poste: leva a energia adiante.</summary>
    private static Model Pylon()
    {
        var b = new HullBuilder();
        b.Block(Paint.Metal, Vector3.Zero, 0.9f, 0.9f, 0.7f, 0.7f, 0.3f);
        b.Rod(Paint.Steel, new(0, 0.3f, 0), new(0, 5, 0), 0.22f, 0.12f);
        b.Block(Paint.Accent, new(0, 4.2f, 0), 0.9f, 0.12f, 0.9f, 0.12f, 0.16f);
        b.Turned(Paint.Glow, new(0, 5, 0), 10, (0, 0.2f), (0.35f, 0.32f), (0.6f, 0.1f));
        return new(b.Build(), null, default, [], 5.6f);
    }

    /// <summary>Depósito: caçambas abertas com o metal dentro e um guindaste.</summary>
    private static Model Depot()
    {
        var b = new HullBuilder().Yard(2, 2, 9);
        foreach (int side in (int[])[-1, 1])
        {
            b.Block(Paint.Armor, new(side * 0.95f, 0.12f, 0.2f), 0.75f, 1.4f, 0.85f, 1.5f, 1.1f);
            b.Block(Paint.Ember, new(side * 0.95f, 1.22f, 0.2f), 0.6f, 1.2f, 0.2f, 0.5f, 0.5f);
        }
        b.Rod(Paint.Steel, new(0, 0.12f, -1.5f), new(0, 3.2f, -1.5f), 0.16f, 0.12f);
        b.Rod(Paint.Accent, new(0, 3.2f, -1.5f), new(0, 3.2f, 0.4f), 0.14f, 0.1f);
        return new(b.Build(), null, default, [], 3.4f);
    }

    private static Model Wall()
    {
        var b = new HullBuilder();
        b.Block(Paint.Metal, Vector3.Zero, 1, 1, 0.95f, 0.8f, 0.35f, 0.06f);
        b.Block(Paint.Armor, new(0, 0.35f, 0), 0.98f, 0.75f, 0.92f, 0.4f, 1.5f, 0.1f);
        b.Block(Paint.Accent, new(0, 1.85f, 0), 0.8f, 0.42f, 0.75f, 0.35f, 0.18f, 0.05f);
        return new(b.Build(), null, default, [], 2f);
    }
}
