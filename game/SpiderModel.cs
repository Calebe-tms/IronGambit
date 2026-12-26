using System;
using Godot;
using static IronGambit.HullBuilder;

namespace IronGambit;

/// <summary>
/// Peças da aranha: blindagem grafite, juntas pintadas na cor do time e um olho grande. Medidas em metros, frente em -Z,
/// chão em y = 0. Nas pernas, cada peça começa na junta, segue por +X e tem o lado de fora em +Y.
/// </summary>
public static class SpiderModel
{
    public const float Coxa = 0.5f, Thigh = 1.1f, Shin = 1.3f, Claw = 1.02f;
    public static readonly Vector3 Neck = new(0, 1.6f, -0.35f), Eye = new(0, 1.5f, -1.66f);
    /// <summary>Boca dos dois canhões, a partir da base de cada um.</summary>
    public static readonly Vector3 Muzzle = new(0, -0.12f, -0.62f);

    private static readonly Shell HeadShell = new(new(0, 1.6f, -0.62f), new(0.68f, 0.57f, 0.92f), 2.7f);
    private static readonly Shell BackShell = new(new(0, 1.74f, 0.74f), new(0.84f, 0.62f, 1.18f), 2.5f);

    public static readonly ArrayMesh Body = BuildBody(), Head = BuildHead(), Gun = BuildGun();
    public static readonly ArrayMesh CoxaMesh = BuildCoxa(), ThighMesh = BuildThigh(), ShinMesh = BuildShin(), ClawMesh = BuildClaw();

    /// <summary>Base de cada canhão, onde ele recua.</summary>
    public static Vector3 GunRoot(int index) => new(index == 0 ? 0.31f : -0.31f, 1.14f, -1.12f);

    private static ArrayMesh BuildBody()
    {
        var b = new HullBuilder().Core(Paint.Metal, BackShell, -0.11f);
        void Panel(Paint paint, float lift, float roll0, float roll1, float z0, float z1)
        {
            foreach (int side in (int[])[1, -1])
                b.Plate(paint, BackShell, lift, 0.009f, BackShell.Station(roll0 * side, z0), BackShell.Station(roll1 * side, z0),
                    BackShell.Station(roll1 * side, z1), BackShell.Station(roll0 * side, z1));
        }
        // Três anéis de placas; o do meio fica mais alto, como escamas.
        foreach (var (z0, z1, lift) in ((float, float, float)[])
            [(-0.88f, -0.3f, 0.02f), (-0.3f, 0.36f, 0.045f), (0.36f, 0.86f, 0.02f), (0.86f, 0.985f, 0)])
        {
            b.Plate(Paint.Armor, BackShell, lift + 0.015f, 0.009f, BackShell.Station(-20, z0), BackShell.Station(20, z0),
                BackShell.Station(20, z1), BackShell.Station(-20, z1));
            float seam = z0 > 0.8f ? 20 : 33; // a faixa pintada para antes da traseira
            if (seam > 20) Panel(Paint.Accent, lift - 0.012f, 20, seam, z0, z1);
            Panel(Paint.Armor, lift, seam, 66, z0, z1);
            Panel(Paint.Armor, lift - 0.01f, 66, 108, z0, z1);
        }
        // Grelhas de ar no dorso.
        for (int i = 0; i < 6; i++)
        {
            float z = 0.42f + i * 0.09f;
            b.Symmetric(Paint.Metal, 0.006f, new(0.13f, 2.38f, z), new(0.13f, 2.38f, z + 0.045f), new(0.13f, 2.45f, z + 0.03f), new(0.13f, 2.45f, z + 0.065f));
        }
        foreach (int side in (int[])[1, -1])
        {
            b.Hull(Paint.Armor, 0.008f, Box(new(side * 0.155f, 2.41f, 0.67f), new(0.018f, 0.055f, 0.3f)));
            // Escapamentos.
            b.Lathe(Paint.Metal, new(side * 0.3f, 1.76f, 1.7f), new(side * 0.12f, 0.05f, 1), 20,
                new(0, 0.17f), new(0.17f, 0.17f), new(0.2f, 0.15f), new(0.33f, 0.135f), new(0.33f, 0.11f), new(0.27f, 0.105f));
            b.Lathe(Paint.Ember, new(side * 0.3f, 1.76f, 1.7f), new(side * 0.12f, 0.05f, 1), 16, new(0.29f, 0.11f), new(0.29f, 0));
        }
        // Porta traseira com frestas e a borda de baixo.
        b.Symmetric(Paint.Armor, 0.012f, new(0.13f, 2.06f, 1.7f), new(0.13f, 1.99f, 1.9f), new(0.15f, 1.62f, 1.96f), new(0.12f, 1.38f, 1.84f), new(0.12f, 1.38f, 1.5f), new(0.13f, 2.06f, 1.5f));
        for (int i = 0; i < 4; i++) b.Symmetric(i == 0 ? Paint.Accent : Paint.Metal, 0.005f, Box(new(0.05f, 1.84f - i * 0.055f, 1.93f + i * 0.007f), new(0.045f, 0.013f, 0.02f)));
        b.Symmetric(Paint.Armor, 0.015f, new(0.55f, 1.6f, 1.45f), new(0.46f, 1.58f, 1.72f), new(0.3f, 1.55f, 1.84f), new(0.44f, 1.36f, 1.4f), new(0.36f, 1.36f, 1.64f), new(0.24f, 1.36f, 1.74f));
        // Chassi por baixo, com um soquete para cada perna.
        b.Symmetric(Paint.Metal, 0.025f,
            new(0.36f, 1.55f, -0.98f), new(0.3f, 1.08f, -0.9f), new(0.5f, 1.55f, -0.6f), new(0.42f, 1.05f, -0.5f),
            new(0.55f, 1.6f, 0.2f), new(0.45f, 1.0f, 0.2f), new(0.5f, 1.6f, 1.3f), new(0.38f, 1.08f, 1.2f), new(0.28f, 1.5f, 1.65f));
        b.Symmetric(Paint.Armor, 0.015f, new(0.3f, 1.06f, -0.6f), new(0.34f, 1.03f, 0.2f), new(0.28f, 1.08f, 1.05f),
            new(0.2f, 0.97f, -0.45f), new(0.24f, 0.94f, 0.2f), new(0.2f, 1.0f, 0.95f));
        foreach (int side in (int[])[1, -1])
        {
            foreach (var hip in SpiderView.Hips)
            {
                Vector3 at = hip with { X = hip.X * side };
                b.Lathe(Paint.Armor, at, new(side, 0, hip.Z * 0.35f), 24, new(-0.35f, 0.3f), new(-0.08f, 0.3f), new(-0.02f, 0.26f), new(-0.02f, 0.2f), new(-0.12f, 0.19f));
            }
            foreach (float z in (float[])[-0.32f, 0.62f])
            {
                b.Cable(Paint.Metal, 0.03f, new(side * 0.42f, 1.12f, z - 0.1f), new(side * 0.66f, 1.2f, z), new(side * 0.7f, 1.42f, z + 0.05f), new(side * 0.55f, 1.62f, z + 0.1f));
                b.Cable(Paint.Steel, 0.018f, new(side * 0.42f, 1.14f, z), new(side * 0.62f, 1.22f, z + 0.08f), new(side * 0.68f, 1.44f, z + 0.12f), new(side * 0.55f, 1.62f, z + 0.16f));
            }
        }
        // Pescoço sanfonado.
        var neck = new Vector2[16];
        for (int i = 0; i < neck.Length; i++) neck[i] = new(i * 0.035f, i % 2 == 0 ? 0.43f : 0.39f);
        return b.Lathe(Paint.Metal, new(0, 1.62f, -0.62f), Vector3.Back, 32, neck).Build();
    }

    private static ArrayMesh BuildHead()
    {
        var b = new HullBuilder().Core(Paint.Metal, HeadShell, -0.1f);
        void Panel(Paint paint, float lift, params (float Yaw, float Pitch)[] c)
        {
            foreach (int side in (int[])[1, -1])
                b.Plate(paint, HeadShell, lift, 0.008f, Array.ConvertAll(c, p => Shell.Look(p.Yaw * side, p.Pitch)));
        }
        void Middle(Paint paint, float lift, float near, float low, float far, float high) => b.Plate(paint, HeadShell, lift, 0.008f,
            Shell.Look(-near, low), Shell.Look(near, low), Shell.Look(far, high), Shell.Look(-far, high));

        // Testa em cunha, teto e laterais.
        Middle(Paint.Armor, 0.035f, 13, 14, 23, 38);
        Middle(Paint.Armor, 0.03f, 23, 38, 42, 66);
        Middle(Paint.Armor, 0.02f, 42, 66, 150, 58);
        Panel(Paint.Armor, 0.012f, (13, 14), (48, 8), (62, 36), (23, 38));
        Panel(Paint.Armor, 0.012f, (23, 38), (62, 36), (85, 52), (42, 66));
        Panel(Paint.Armor, 0.012f, (42, 66), (85, 52), (125, 40), (150, 58));
        Panel(Paint.Armor, 0.022f, (48, 8), (118, 6), (125, 40), (62, 36));
        Panel(Paint.Accent, -0.005f, (50, 2), (118, 0), (118, 6), (48, 8));
        Panel(Paint.Armor, 0.018f, (14, -16), (50, -20), (48, 8), (13, 14));
        Panel(Paint.Armor, 0.01f, (50, -20), (120, -22), (118, 0), (50, 2));
        // Sobrancelhas que avançam sobre o olho.
        foreach (int side in (int[])[1, -1])
        {
            b.Hull(Paint.Armor, 0.01f, new(side * 0.07f, 1.86f, -1.42f), new(side * 0.07f, 1.79f, -1.66f), new(side * 0.3f, 1.66f, -1.6f), new(side * 0.36f, 1.74f, -1.38f),
                new(side * 0.07f, 1.75f, -1.64f), new(side * 0.28f, 1.61f, -1.57f), new(side * 0.33f, 1.62f, -1.36f), new(side * 0.07f, 1.75f, -1.4f));
            b.Hull(Paint.Armor, 0.01f, new(side * 0.31f, 1.62f, -1.6f), new(side * 0.4f, 1.62f, -1.4f), new(side * 0.33f, 1.32f, -1.56f), new(side * 0.4f, 1.3f, -1.36f),
                new(side * 0.25f, 1.6f, -1.5f), new(side * 0.25f, 1.34f, -1.5f), new(side * 0.2f, 1.27f, -1.52f), new(side * 0.24f, 1.24f, -1.36f));
            foreach (var bolt in (Vector3[])[new(0.34f, 1.56f, -1.58f), new(0.35f, 1.38f, -1.55f)]) Bolt(b, bolt with { X = bolt.X * side }, Vector3.Forward, 0.014f);
        }
        // Trava central acima do olho.
        b.Symmetric(Paint.Metal, 0.008f, new(0.05f, 1.88f, -1.44f), new(0.06f, 1.76f, -1.7f), new(0.06f, 1.72f, -1.69f), new(0.05f, 1.72f, -1.4f));
        b.Symmetric(Paint.Accent, 0.005f, Box(new(0.012f, 1.79f, -1.655f), new(0.022f, 0.014f, 0.02f)));

        // Olho: anéis de aço escuro em degraus e uma lente funda.
        Vector3 eye = Eye with { Z = 0 };
        b.Lathe(Paint.Metal, eye, Vector3.Forward, 40, new(1.35f, 0.27f), new(1.58f, 0.27f), new(1.62f, 0.25f), new(1.62f, 0.225f), new(1.6f, 0.22f));
        b.Lathe(Paint.Armor, eye, Vector3.Forward, 40, new(1.58f, 0.23f), new(1.655f, 0.215f), new(1.67f, 0.2f), new(1.67f, 0.175f), new(1.61f, 0.155f));
        b.Lathe(Paint.Glow, eye, Vector3.Forward, 40, new(1.61f, 0.16f), new(1.622f, 0.13f), new(1.632f, 0.09f), new(1.637f, 0.045f), new(1.64f, 0));
        for (int i = 0; i < 8; i++)
        {
            var (sin, cos) = MathF.SinCos(Mathf.Tau * (i + 0.5f) / 8);
            Bolt(b, new(cos * 0.24f, Eye.Y + sin * 0.24f, -1.62f), Vector3.Forward, 0.011f);
        }

        // Focinho afunilado, com barras na frente.
        b.Symmetric(Paint.Metal, 0.015f, new(0.24f, 1.32f, -1.46f), new(0.2f, 1.0f, -1.38f), new(0.1f, 0.88f, -1.3f),
            new(0.3f, 1.35f, -0.9f), new(0.24f, 1.02f, -0.95f), new(0.12f, 0.92f, -1.0f));
        for (int i = -2; i <= 2; i++)
        {
            float x = i * 0.075f, reach = 0.02f * Mathf.Abs(i);
            b.Hull(i == 0 ? Paint.Armor : Paint.Steel, 0.006f, new(x - 0.022f, 1.27f, -1.6f + reach), new(x + 0.022f, 1.27f, -1.6f + reach), new(x - 0.022f, 1.25f, -1.4f), new(x + 0.022f, 1.25f, -1.4f),
                new(x * 0.85f - 0.02f, 1.08f, -1.54f + reach), new(x * 0.85f + 0.02f, 1.08f, -1.54f + reach),
                new(x * 0.6f - 0.014f, 0.89f + reach, -1.38f), new(x * 0.6f + 0.014f, 0.89f + reach, -1.38f), new(x * 0.6f, 0.92f, -1.3f));
        }
        foreach (int side in (int[])[1, -1])
            b.Hull(Paint.Armor, 0.01f, new(side * 0.2f, 1.3f, -1.53f), new(side * 0.27f, 1.32f, -1.42f), new(side * 0.32f, 1.34f, -1.0f), new(side * 0.17f, 1.04f, -1.45f),
                new(side * 0.23f, 1.02f, -1.34f), new(side * 0.26f, 1.06f, -1.02f), new(side * 0.2f, 1.3f, -1.0f), new(side * 0.15f, 1.06f, -1.05f));
        return b.Build(Neck);
    }

    private static ArrayMesh BuildGun()
    {
        var b = new HullBuilder();
        b.Rod(Paint.Metal, new(-0.08f, 0, 0), new(0.08f, 0, 0), 0.08f, 0.08f, 18);
        b.Rod(Paint.Steel, new(-0.13f, 0, 0), new(0.13f, 0, 0), 0.045f, 0.045f, 14); // eixo preso ao focinho
        b.Symmetric(Paint.Armor, 0.01f, new(0.055f, 0.05f, 0.08f), new(0.055f, 0.03f, -0.2f), new(0.075f, -0.05f, 0.1f), new(0.075f, -0.07f, -0.28f),
            new(0.065f, -0.2f, 0.04f), new(0.065f, -0.2f, -0.24f));
        b.Symmetric(Paint.Accent, 0.005f, Box(new(0.05f, -0.1f, -0.1f), new(0.031f, 0.018f, 0.09f)));
        // Cano com freio de boca.
        return b.Lathe(Paint.Steel, new(0, -0.12f, 0), Vector3.Forward, 20, new(0.2f, 0.05f), new(0.32f, 0.05f), new(0.33f, 0.034f), new(0.5f, 0.034f),
            new(0.51f, 0.048f), new(0.62f, 0.048f), new(0.62f, 0.028f), new(0.52f, 0.026f), new(0.52f, 0)).Build();
    }

    private static ArrayMesh BuildCoxa()
    {
        var b = new HullBuilder();
        // Rótula, sanfona e garfo que segura a coxa.
        b.Lathe(Paint.Metal, default, Vector3.Right, 28, new(-0.2f, 0.08f), new(-0.14f, 0.16f), new(-0.05f, 0.21f), new(0.03f, 0.21f), new(0.1f, 0.18f));
        var bellows = new Vector2[10];
        for (int i = 0; i < bellows.Length; i++) bellows[i] = new(0.08f + i * 0.02f, i % 2 == 0 ? 0.165f : 0.145f);
        b.Lathe(Paint.Metal, default, Vector3.Right, 24, bellows);
        b.Lathe(Paint.Armor, default, Vector3.Right, 28, new(0.23f, 0.12f), new(0.23f, 0.185f), new(0.3f, 0.19f), new(0.34f, 0.16f), new(0.34f, 0.08f));
        foreach (int side in (int[])[1, -1])
        {
            float z = side * 0.125f;
            b.Hull(Paint.Armor, 0.008f, new(0.26f, 0.13f, z - 0.025f), new(0.26f, 0.13f, z + 0.025f), new(0.26f, -0.13f, z - 0.025f), new(0.26f, -0.13f, z + 0.025f),
                new(Coxa, 0.13f, z - 0.025f), new(Coxa, 0.13f, z + 0.025f), new(Coxa, -0.13f, z - 0.025f), new(Coxa, -0.13f, z + 0.025f),
                new(Coxa + 0.12f, 0.05f, z - 0.025f), new(Coxa + 0.12f, 0.05f, z + 0.025f), new(Coxa + 0.12f, -0.05f, z - 0.025f), new(Coxa + 0.12f, -0.05f, z + 0.025f));
        }
        return Joint(b, new(Coxa, 0), 0.135f, 0.155f).Build();
    }

    private static ArrayMesh BuildThigh()
    {
        var b = new HullBuilder()
            .Slab(Paint.Metal, 0.075f, 0.02f, new(-0.02f, 0.09f), new(Thigh, 0.07f), new(Thigh, -0.07f), new(-0.02f, -0.09f))
            .Slab(Paint.Armor, 0.13f, 0.035f, new(0.2f, -0.06f), new(0.15f, 0.06f), new(0.27f, 0.17f), new(0.52f, 0.185f), new(0.56f, 0.13f), new(0.5f, -0.07f))
            .Slab(Paint.Armor, 0.122f, 0.03f, new(0.53f, -0.07f), new(0.585f, 0.13f), new(0.62f, 0.17f), new(0.82f, 0.15f), new(0.93f, 0.06f), new(0.88f, -0.05f))
            .Slab(Paint.Accent, 0.1f, 0.015f, new(0.16f, -0.05f), new(0.92f, -0.04f), new(0.84f, -0.115f), new(0.26f, -0.13f))
            .Slab(Paint.Metal, 0.136f, 0.006f, new(0.27f, 0.045f), new(0.29f, 0.095f), new(0.49f, 0.1f), new(0.46f, 0.05f))
            .Slab(Paint.Accent, 0.14f, 0.004f, new(0.29f, 0.055f), new(0.3f, 0.085f), new(0.47f, 0.09f), new(0.45f, 0.06f));
        // Amortecedor por dentro da perna.
        b.Rod(Paint.Metal, new(0.14f, -0.15f, 0), new(0.55f, -0.165f, 0), 0.04f, 0.04f);
        b.Rod(Paint.Steel, new(0.5f, -0.163f, 0), new(1.0f, -0.12f, 0), 0.022f, 0.022f);
        foreach (int side in (int[])[1, -1])
        {
            b.Cable(Paint.Metal, 0.016f, new(0.05f, 0.08f, side * 0.06f), new(0.25f, 0.2f, side * 0.05f), new(0.7f, 0.19f, side * 0.05f), new(1.0f, 0.08f, side * 0.06f));
            foreach (var at in (Vector2[])[new(0.25f, -0.01f), new(0.46f, -0.02f), new(0.6f, 0.0f), new(0.8f, 0.09f)])
                Bolt(b, new(at.X, at.Y, side * 0.122f), new(0, 0, side), 0.013f);
        }
        return Joint(b, new(Thigh, 0), 0.16f, 0.15f).Build();
    }

    private static ArrayMesh BuildShin()
    {
        var b = new HullBuilder()
            .Slab(Paint.Metal, 0.075f, 0.02f, new(0, 0.09f), new(Shin, 0.05f), new(Shin, -0.05f), new(0, -0.09f))
            // Blindagem de fora, larga no joelho.
            .Slab(Paint.Armor, 0.155f, 0.045f, new(0.16f, -0.02f), new(0.1f, 0.13f), new(0.24f, 0.235f), new(0.62f, 0.22f), new(0.7f, 0.12f), new(0.62f, -0.03f))
            .Slab(Paint.Armor, 0.135f, 0.04f, new(0.66f, -0.03f), new(0.735f, 0.12f), new(0.72f, 0.19f), new(1.0f, 0.15f), new(1.17f, 0.06f), new(1.1f, -0.04f))
            .Slab(Paint.Armor, 0.07f, 0.02f, new(0.2f, 0.22f), new(0.3f, 0.265f), new(0.56f, 0.25f), new(0.64f, 0.2f))
            // Painéis pintados por dentro.
            .Slab(Paint.Accent, 0.118f, 0.02f, new(0.2f, -0.01f), new(0.62f, -0.01f), new(0.56f, -0.13f), new(0.3f, -0.145f))
            .Slab(Paint.Accent, 0.1f, 0.018f, new(0.68f, -0.01f), new(1.08f, -0.02f), new(1.0f, -0.095f), new(0.72f, -0.115f))
            .Slab(Paint.Metal, 0.16f, 0.006f, new(0.27f, 0.045f), new(0.25f, 0.12f), new(0.56f, 0.12f), new(0.6f, 0.045f))
            .Slab(Paint.Accent, 0.164f, 0.004f, new(0.29f, 0.057f), new(0.275f, 0.108f), new(0.55f, 0.108f), new(0.575f, 0.057f));
        foreach (int side in (int[])[1, -1])
        {
            foreach (var at in (Vector2[])[new(0.24f, 0.15f), new(0.55f, 0.155f), new(0.23f, 0.02f)]) Bolt(b, new(at.X, at.Y, side * 0.155f), new(0, 0, side), 0.013f);
            foreach (var at in (Vector2[])[new(0.76f, 0.03f), new(1.03f, 0.06f)]) Bolt(b, new(at.X, at.Y, side * 0.135f), new(0, 0, side), 0.012f);
            b.Rod(Paint.Steel, new(0.75f, -0.05f, side * 0.075f), new(1.22f, -0.075f, side * 0.075f), 0.016f, 0.016f, 10);
        }
        return Joint(b, new(Shin, 0), 0.12f, 0.125f).Build();
    }

    private static ArrayMesh BuildClaw()
    {
        var b = new HullBuilder()
            .Slab(Paint.Armor, 0.1f, 0.03f, new(0.03f, -0.1f), new(-0.02f, 0.06f), new(0.1f, 0.155f), new(0.3f, 0.135f), new(0.44f, 0.03f), new(0.34f, -0.095f))
            .Slab(Paint.Accent, 0.105f, 0.004f, new(0.14f, -0.005f), new(0.12f, 0.045f), new(0.29f, 0.05f), new(0.32f, -0.005f));
        // Punhal facetado de aço, que se curva para dentro.
        b.Hull(Paint.Armor, 0.007f, new(0.25f, 0.115f, 0), new(0.25f, 0.02f, 0.075f), new(0.25f, 0.02f, -0.075f), new(0.25f, -0.085f, 0),
            new(0.62f, 0.07f, 0), new(0.62f, 0.01f, 0.045f), new(0.62f, 0.01f, -0.045f), new(0.62f, -0.055f, 0));
        return b.Hull(Paint.Steel, 0.005f, new(0.6f, 0.066f, 0), new(0.6f, 0.01f, 0.042f), new(0.6f, 0.01f, -0.042f), new(0.6f, -0.052f, 0),
            new(Claw, 0.004f, 0.004f), new(Claw, 0.004f, -0.004f), new(Claw, -0.004f, 0)).Build();
    }

    /// <summary>Junta: tambor, aro de blindagem e miolo rebaixado com a cor do time.</summary>
    private static HullBuilder Joint(HullBuilder b, Vector2 at, float radius, float halfWidth)
    {
        foreach (int side in (int[])[1, -1])
        {
            Vector3 p = new(at.X, at.Y, 0), axis = new(0, 0, side);
            float w = halfWidth;
            b.Lathe(Paint.Metal, p, axis, 28, new(0, radius * 0.94f), new(w * 0.7f, radius * 0.94f), new(w * 0.72f, radius));
            b.Lathe(Paint.Armor, p, axis, 28, new(w * 0.7f, radius), new(w, radius), new(w + 0.022f, radius * 0.84f), new(w + 0.022f, radius * 0.66f), new(w, radius * 0.62f));
            b.Lathe(Paint.Accent, p, axis, 24, new(w, radius * 0.64f), new(w + 0.012f, radius * 0.54f), new(w + 0.012f, radius * 0.28f));
            b.Lathe(Paint.Metal, p, axis, 6, new(w, radius * 0.3f), new(w + 0.026f, radius * 0.28f), new(w + 0.026f, 0));
        }
        return b;
    }

    /// <summary>Parafuso sextavado.</summary>
    private static void Bolt(HullBuilder b, Vector3 at, Vector3 axis, float radius) =>
        b.Lathe(Paint.Steel, at, axis, 6, new(-0.01f, radius), new(0.008f, radius), new(0.008f, 0));

    private static Vector3[] Box(Vector3 center, Vector3 half)
    {
        var corners = new Vector3[8];
        for (int i = 0; i < 8; i++) corners[i] = center + half * new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1);
        return corners;
    }
}
