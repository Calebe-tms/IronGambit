using System.Linq;
using Godot;
using static IronGambit.HullBuilder;

namespace IronGambit;

/// <summary>
/// Peças da aranha, tiradas do desenho (frente, verso e lateral). Medidas em metros, frente em -Z, chão em y = 0.
/// Nas pernas, cada peça começa na junta, segue por +X e tem o lado de fora em +Y.
/// </summary>
public static class SpiderModel
{
    public const float Thigh = 1.22f, UpperShin = 1.03f, LowerShin = 0.95f, Spike = 0.62f;
    /// <summary>Dobra fixa no meio da canela, em radianos.</summary>
    public const float ShinBend = 0.4f;
    public static readonly Vector3 Neck = new(0, 1.9f, -0.35f);
    public static readonly Vector3[] Eyes = [new(0.17f, 1.74f, -1.86f), new(-0.17f, 1.74f, -1.86f), new(0.11f, 1.54f, -1.82f), new(-0.11f, 1.54f, -1.82f)];

    public static readonly ArrayMesh Body = BuildBody(), Head = BuildHead();
    public static readonly ArrayMesh HipMesh = BuildHip(), ThighMesh = BuildThigh(), ShinMesh = BuildShin(), SpikeMesh = BuildSpike();
    public static readonly ArrayMesh[] Fangs = [BuildFang(1), BuildFang(-1)];
    /// <summary>Base de cada presa, onde ela gira.</summary>
    public static Vector3 FangRoot(int index) => new(index == 0 ? 0.5f : -0.5f, 1.86f, -1.3f);

    private static ArrayMesh BuildBody()
    {
        var b = new HullBuilder();
        // Carapaça traseira: teto estreito, laterais em ponta.
        b.Symmetric(Paint.Armor,
            new(0.42f, 2.38f, -0.13f), new(0.34f, 2.6f, 0.26f), new(0.34f, 2.65f, 1.42f), new(0.3f, 2.38f, 1.8f),
            new(0.62f, 1.95f, 0.0f), new(0.92f, 2.02f, 0.45f), new(0.92f, 2.06f, 1.2f), new(0.55f, 2.12f, 1.72f),
            new(0.62f, 1.82f, 0.2f), new(0.62f, 1.86f, 1.2f), new(0.4f, 1.9f, 1.62f));
        // Chassi escuro por baixo.
        b.Symmetric(Paint.Metal,
            new(0.4f, 2.1f, -0.55f), new(0.46f, 1.45f, -0.75f), new(0.36f, 1.2f, -0.5f),
            new(0.58f, 2.0f, 0.3f), new(0.6f, 1.45f, 0.2f), new(0.4f, 1.14f, 0.3f),
            new(0.5f, 2.0f, 1.45f), new(0.46f, 1.4f, 1.2f), new(0.34f, 1.16f, 1.0f));
        b.Symmetric(Paint.Armor, new(0.3f, 1.16f, -0.3f), new(0.3f, 1.16f, 0.8f), new(0.22f, 1.06f, -0.15f), new(0.22f, 1.06f, 0.65f));
        // Costelas entre a carapaça e o chassi.
        foreach (float side in (float[])[-1, 1])
            foreach (float z in (float[])[0.35f, 0.7f, 1.05f])
                b.Rod(Paint.Metal, new(side * 0.72f, 1.95f, z), new(side * 0.5f, 1.3f, z - 0.1f), 0.07f, 0.05f, 6);
        // Verso: porta vertical e para-choque.
        b.Symmetric(Paint.Armor,
            new(0.21f, 2.42f, 1.72f), new(0.21f, 2.42f, 1.82f), new(0.21f, 2.12f, 1.94f), new(0.19f, 1.4f, 1.6f),
            new(0.19f, 1.4f, 1.3f), new(0.21f, 2.2f, 1.5f));
        b.Symmetric(Paint.Metal, new(0.3f, 1.42f, 1.2f), new(0.26f, 1.42f, 1.62f), new(0.3f, 1.28f, 1.2f), new(0.26f, 1.28f, 1.62f));
        b.Symmetric(Paint.Armor, new(0.33f, 1.27f, 1.0f), new(0.27f, 1.27f, 1.58f), new(0.25f, 1.12f, 1.0f), new(0.2f, 1.12f, 1.45f));
        // Escotilha e antena.
        b.Symmetric(Paint.Metal, new(0.33f, 2.6f, 0.42f), new(0.33f, 2.63f, 1.32f), new(0.3f, 2.69f, 0.47f), new(0.3f, 2.71f, 1.27f));
        b.Symmetric(Paint.Armor, new(0.27f, 2.68f, 0.52f), new(0.27f, 2.7f, 1.22f), new(0.2f, 2.8f, 0.62f), new(0.2f, 2.82f, 1.12f));
        b.Rod(Paint.Metal, new(0.4f, 2.5f, 1.35f), new(0.42f, 2.72f, 1.41f), 0.06f, 0.045f, 8);
        b.Rod(Paint.Metal, new(0.42f, 2.7f, 1.4f), new(0.5f, 3.08f, 1.6f), 0.022f, 0.018f, 6);
        b.Rod(Paint.Metal, new(0.495f, 3.05f, 1.585f), new(0.52f, 3.16f, 1.64f), 0.034f, 0.034f, 6);
        // Grande junta redonda entre a cabeça e o corpo.
        b.Rod(Paint.Metal, new(-0.62f, 1.9f, -0.35f), new(0.62f, 1.9f, -0.35f), 0.3f, 0.3f, 16);
        b.Rod(Paint.Armor, new(-0.67f, 1.9f, -0.35f), new(0.67f, 1.9f, -0.35f), 0.2f, 0.2f, 12);
        b.Rod(Paint.Metal, new(-0.7f, 1.9f, -0.35f), new(0.7f, 1.9f, -0.35f), 0.1f, 0.1f, 8);
        return b.Build();
    }

    private static ArrayMesh BuildHead()
    {
        var b = new HullBuilder();
        // Capô: trapézio que se estreita até o nariz.
        b.Symmetric(Paint.Armor,
            new(0.32f, 1.95f, -1.86f), new(0.5f, 2.36f, -1.05f), new(0.46f, 2.45f, -0.6f), new(0.42f, 2.36f, -0.3f),
            new(0.3f, 1.86f, -1.84f), new(0.62f, 1.92f, -1.15f), new(0.68f, 2.02f, -0.55f));
        b.Symmetric(Paint.Metal,
            new(0.29f, 1.9f, -1.74f), new(0.25f, 1.42f, -1.66f), new(0.36f, 1.4f, -0.9f), new(0.5f, 1.95f, -0.9f),
            new(0.4f, 1.55f, -0.5f), new(0.5f, 2.05f, -0.45f));
        // Chapas laterais e queixo.
        foreach (float side in (float[])[-1, 1])
            b.Hull(Paint.Armor, [.. ((Vector3[])[
                new(0.44f, 1.86f, -1.35f), new(0.53f, 1.88f, -0.8f), new(0.36f, 1.55f, -1.3f), new(0.45f, 1.6f, -0.8f),
                new(0.3f, 1.86f, -1.35f), new(0.3f, 1.55f, -0.8f)]).Select(p => p with { X = p.X * side })]);
        b.Symmetric(Paint.Armor, new(0.22f, 1.42f, -1.72f), new(0.24f, 1.42f, -1.3f), new(0.14f, 1.3f, -1.66f), new(0.16f, 1.3f, -1.3f));
        foreach (var eye in Eyes)
        {
            b.Rod(Paint.Metal, eye with { Z = -1.6f }, eye, 0.1f, 0.1f, 12);
            b.Rod(Paint.Glow, eye, eye + new Vector3(0, 0, -0.02f), 0.072f, 0.05f, 12);
        }
        return Offset(b, Neck);
    }

    private static ArrayMesh BuildFang(int side)
    {
        var b = new HullBuilder();
        Vector3 P(float x, float y, float z) => new(x * side, y, z);
        b.Rod(Paint.Metal, P(-0.12f, 0, 0), P(0.06f, 0, 0), 0.12f, 0.12f, 10);
        b.Hull(Paint.Metal, P(-0.05f, 0.14f, 0.05f), P(0.06f, 0.14f, 0.05f), P(-0.05f, 0.05f, -0.12f), P(0.06f, 0.05f, -0.12f),
            P(-0.05f, -0.42f, -0.2f), P(0.07f, -0.42f, -0.2f), P(-0.05f, -0.4f, -0.34f), P(0.07f, -0.4f, -0.34f));
        // Garra que fecha para dentro.
        b.Hull(Paint.Armor, P(-0.08f, -0.33f, -0.18f), P(0.1f, -0.36f, -0.18f), P(-0.08f, -0.33f, -0.38f), P(0.1f, -0.36f, -0.38f),
            P(-0.1f, -0.62f, -0.24f), P(0.05f, -0.66f, -0.26f), P(-0.1f, -0.62f, -0.4f), P(0.05f, -0.66f, -0.4f), P(-0.27f, -0.95f, -0.42f));
        return b.Build();
    }

    private static ArrayMesh BuildHip() => Joint(new HullBuilder(), Vector2.Zero, 0.2f, 0.2f)
        .Slab(Paint.Metal, 0.12f, 0.03f, new(-0.35f, 0.12f), new(0, 0.14f), new(0, -0.14f), new(-0.35f, -0.12f))
        .Build();

    private static ArrayMesh BuildThigh() => Joint(new HullBuilder(), new(Thigh, 0), 0.15f, 0.165f)
        .Slab(Paint.Metal, 0.09f, 0.02f, new(0, 0.08f), new(Thigh, 0.05f), new(Thigh, -0.09f), new(0.1f, -0.14f))
        .Slab(Paint.Armor, 0.15f, 0.05f, new(0.2f, -0.05f), new(0.17f, 0.12f), new(0.4f, 0.19f), new(Thigh - 0.12f, 0.2f),
            new(Thigh + 0.13f, 0.12f), new(Thigh + 0.02f, 0.02f), new(Thigh - 0.3f, -0.07f))
        .Build();

    private static ArrayMesh BuildShin()
    {
        var dir = new Vector2(Mathf.Cos(ShinBend), -Mathf.Sin(ShinBend));
        var up = new Vector2(-dir.Y, dir.X);
        Vector2 Low(float x, float y) => new Vector2(UpperShin, 0) + dir * x + up * y;
        var b = Joint(new HullBuilder(), new(UpperShin, 0), 0.125f, 0.145f);
        Joint(b, Low(LowerShin, 0), 0.085f, 0.1f);
        return b
            .Slab(Paint.Metal, 0.08f, 0.02f, new(0, 0.07f), new(UpperShin, 0.06f), new(UpperShin, -0.08f), new(0, -0.1f))
            .Slab(Paint.Armor, 0.14f, 0.045f, new(0.16f, -0.07f), new(0.12f, 0.14f), new(0.3f, 0.19f), new(UpperShin - 0.12f, 0.16f),
                new(UpperShin - 0.04f, 0.1f), new(UpperShin - 0.14f, -0.08f))
            .Slab(Paint.Metal, 0.065f, 0.02f, Low(0, 0.06f), Low(LowerShin, 0.04f), Low(LowerShin, -0.05f), Low(0, -0.07f))
            .Slab(Paint.Armor, 0.125f, 0.04f, Low(0.1f, -0.06f), Low(0.02f, 0.12f), Low(0.2f, 0.17f), Low(LowerShin - 0.14f, 0.1f),
                Low(LowerShin - 0.04f, 0.04f), Low(LowerShin - 0.12f, -0.07f))
            .Build();
    }

    private static ArrayMesh BuildSpike() => new HullBuilder()
        .Slab(Paint.Metal, 0.085f, 0.03f, new(-0.02f, 0.07f), new(0.14f, 0.1f), new(0.2f, 0.06f), new(0.2f, -0.06f), new(0.1f, -0.08f), new(-0.02f, -0.06f))
        .Rod(Paint.Metal, new(0.12f, 0, 0), new(Spike, 0, 0), 0.075f, 0.012f, 6)
        .Build();

    /// <summary>Disco de junta com uma calota mais clara.</summary>
    private static HullBuilder Joint(HullBuilder b, Vector2 at, float radius, float halfWidth)
    {
        Vector3 p = new(at.X, at.Y, 0), w = new(0, 0, halfWidth);
        return b.Rod(Paint.Metal, p - w, p + w, radius, radius, 12)
            .Rod(Paint.Armor, p - w * 1.15f, p + w * 1.15f, radius * 0.55f, radius * 0.55f, 8);
    }

    /// <summary>Move a origem da malha para o ponto onde a peça gira.</summary>
    private static ArrayMesh Offset(HullBuilder builder, Vector3 pivot)
    {
        var arrays = builder.Build().SurfaceGetArrays(0);
        arrays[(int)Mesh.ArrayType.Vertex] = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array().Select(v => v - pivot).ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
