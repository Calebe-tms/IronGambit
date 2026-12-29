using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static IronGambit.HullBuilder;

namespace IronGambit;

/// <summary>
/// O mecha do Rifleman: juntas e pistões escuros, placas verde-oliva, luzes vermelhas e fuzil longo.
/// Medidas do manequim parado, de braços abertos: Y para cima, frente em +Z, braço direito em -X.
/// Cada peça segue um osso.
/// </summary>
public static class VorrakMech
{
    public static Dictionary<string, ArrayMesh> Build()
    {
        var parts = new Dictionary<string, HullBuilder>();
        HullBuilder On(string bone) => parts.TryGetValue(bone, out var part) ? part : parts[bone] = new HullBuilder();

        // Caixa chanfrada; taper encolhe a face de cima.
        void Box(string bone, Paint paint, Vector3 center, Vector3 size, float taper = 1, float bevel = 0.012f)
        {
            var points = new Vector3[8];
            for (int i = 0; i < 8; i++)
            {
                bool top = (i & 2) != 0;
                float shrink = top ? taper : 1;
                points[i] = center + new Vector3(((i & 1) != 0 ? 0.5f : -0.5f) * size.X * shrink,
                    (top ? 0.5f : -0.5f) * size.Y, ((i & 4) != 0 ? 0.5f : -0.5f) * size.Z * shrink);
            }
            On(bone).Hull(paint, bevel, points);
        }

        // Placa vista de frente: contorno em XY, de z0 (atrás) a z1; a face z1 encolhe para o meio.
        void Face(string bone, Paint paint, float z0, float z1, float shrink, float bevel, params Vector2[] outline)
        {
            var middle = outline.Aggregate(Vector2.Zero, (a, b) => a + b) / outline.Length;
            On(bone).Hull(paint, bevel,
                [.. outline.Select(p => new Vector3(p.X, p.Y, z0)),
                 .. outline.Select(p => middle + (p - middle) * shrink).Select(p => new Vector3(p.X, p.Y, z1))]);
        }

        void Rod(string bone, Paint paint, Vector3 from, Vector3 to, float radius) => On(bone).Rod(paint, from, to, radius, radius, 12);

        // Junta redonda: disco escuro, aro pintado e pino no centro.
        void Joint(string bone, Vector3 center, Vector3 axis, float radius, float half)
        {
            Rod(bone, Paint.Metal, center - axis * half, center + axis * half, radius);
            Rod(bone, Paint.Armor, center - axis * (half + 0.008f), center + axis * (half + 0.008f), radius * 0.68f);
            Rod(bone, Paint.Metal, center - axis * (half + 0.016f), center + axis * (half + 0.016f), radius * 0.34f);
        }

        // Cabeça: casco arredondado, visor vermelho em V e respirador.
        Face("head", Paint.Armor, -0.11f, 0.11f, 0.72f, 0.02f,
            new(-0.1f, 1.67f), new(-0.11f, 1.76f), new(-0.06f, 1.835f), new(0.06f, 1.835f), new(0.11f, 1.76f), new(0.1f, 1.67f));
        Box("head", Paint.Armor, new(0, 1.845f, -0.01f), new(0.055f, 0.035f, 0.18f), 0.65f);
        Box("head", Paint.Metal, new(0, 1.675f, 0.075f), new(0.15f, 0.07f, 0.09f), 1, 0.008f);
        Face("head", Paint.Armor, 0.06f, 0.14f, 0.7f, 0.01f,
            new(-0.055f, 1.65f), new(0.055f, 1.65f), new(0.035f, 1.578f), new(-0.035f, 1.578f));
        Face("head", Paint.Armor, 0.08f, 0.135f, 0.75f, 0.008f,
            new(-0.1f, 1.758f), new(0.1f, 1.758f), new(0.02f, 1.722f), new(-0.02f, 1.722f));
        foreach (float x in (float[])[-1, 1])
        {
            Face("head", Paint.Glow, 0.1f, 0.136f, 0.9f, 0.003f,
                new(x * 0.092f, 1.722f), new(x * 0.092f, 1.7f), new(x * 0.008f, 1.662f), new(x * 0.008f, 1.685f));
            Box("head", Paint.Armor, new(x * 0.082f, 1.635f, 0.085f), new(0.045f, 0.09f, 0.07f), 1.2f, 0.008f);
            Joint("head", new(x * 0.11f, 1.69f, -0.01f), Vector3.Right, 0.045f, 0.012f);
        }
        Rod("neck", Paint.Metal, new(0, 1.5f, -0.02f), new(0, 1.64f, 0), 0.05f);

        // Peito: dois peitorais em cunha, peça central saliente e golas.
        Box("spine.003", Paint.Metal, new(0, 1.34f, -0.02f), new(0.24f, 0.28f, 0.17f), 1.15f, 0.02f);
        foreach (float x in (float[])[-1, 1])
        {
            Face("spine.003", Paint.Armor, 0.02f, 0.17f, 0.75f, 0.016f,
                new(x * 0.012f, 1.485f), new(x * 0.17f, 1.5f), new(x * 0.235f, 1.425f), new(x * 0.19f, 1.315f), new(x * 0.075f, 1.29f), new(x * 0.012f, 1.34f));
            Box("spine.003", Paint.Armor, new(x * 0.12f, 1.53f, 0.035f), new(0.085f, 0.065f, 0.11f), 0.8f, 0.01f);
            Box("spine.003", Paint.Metal, new(x * 0.12f, 1.535f, 0.092f), new(0.055f, 0.022f, 0.012f), 1, 0.003f);
            // Costelas laterais.
            Face("spine.003", Paint.Armor, -0.05f, 0.11f, 0.8f, 0.01f,
                new(x * 0.1f, 1.27f), new(x * 0.185f, 1.3f), new(x * 0.15f, 1.2f), new(x * 0.09f, 1.19f));
        }
        Face("spine.003", Paint.Armor, 0.08f, 0.215f, 0.65f, 0.012f,
            new(-0.065f, 1.44f), new(0.065f, 1.44f), new(0.085f, 1.34f), new(0.045f, 1.235f), new(-0.045f, 1.235f), new(-0.085f, 1.34f));
        Face("spine.003", Paint.Armor, 0.07f, 0.17f, 0.75f, 0.01f,
            new(-0.055f, 1.225f), new(0.055f, 1.225f), new(0.038f, 1.15f), new(-0.038f, 1.15f));

        // Abdômen exposto: coluna em anéis, cabos e pistões.
        for (int i = 0; i < 4; i++)
            Box("spine.001", i % 2 == 0 ? Paint.Metal : Paint.Armor, new(0, 1.03f + i * 0.048f, -0.015f), new(i % 2 == 0 ? 0.13f : 0.11f, 0.038f, 0.12f), 1, 0.008f);
        foreach (float x in (float[])[-1, 1])
        {
            Rod("spine.001", Paint.Metal, new(x * 0.075f, 0.99f, 0.05f), new(x * 0.125f, 1.2f, 0.035f), 0.024f);
            Rod("spine.001", Paint.Steel, new(x * 0.079f, 1.0f, 0.05f), new(x * 0.1f, 1.09f, 0.044f), 0.015f);
            On("spine.001").Cable(Paint.Metal, 0.017f, new(x * 0.1f, 0.97f, -0.06f), new(x * 0.15f, 1.09f, -0.08f), new(x * 0.11f, 1.22f, -0.07f));
        }

        // Mochila: bloco central, duas saídas de ar com grade e dois bocais.
        Box("spine.003", Paint.Armor, new(0, 1.37f, -0.165f), new(0.34f, 0.3f, 0.11f), 0.9f, 0.025f);
        Box("spine.003", Paint.Armor, new(0, 1.39f, -0.235f), new(0.12f, 0.27f, 0.07f), 0.8f, 0.02f);
        foreach (float x in (float[])[-1, 1])
        {
            Box("spine.003", Paint.Armor, new(x * 0.125f, 1.43f, -0.225f), new(0.1f, 0.2f, 0.07f), 0.92f, 0.012f);
            for (int i = 0; i < 5; i++)
                Box("spine.003", Paint.Metal, new(x * 0.125f, 1.37f + i * 0.03f, -0.262f), new(0.066f, 0.016f, 0.012f), 1, 0.003f);
            Rod("spine.003", Paint.Metal, new(x * 0.1f, 1.235f, -0.17f), new(x * 0.11f, 1.215f, -0.29f), 0.05f);
            Rod("spine.003", Paint.Armor, new(x * 0.103f, 1.229f, -0.21f), new(x * 0.106f, 1.224f, -0.245f), 0.058f);
            Rod("spine.003", Paint.Steel, new(x * 0.11f, 1.215f, -0.29f), new(x * 0.111f, 1.213f, -0.297f), 0.034f);
        }
        // Tampa com o hexágono partido: é o que se vê de cima.
        Box("spine.003", Paint.Armor, new(0, 1.55f, -0.17f), new(0.2f, 0.045f, 0.17f), 0.85f, 0.01f);
        On("spine.003").BrokenHexagon(new(0, 1.57f, -0.17f), 0.062f, 0.008f);

        // Quadril: cinto, placa da virilha com luz e juntas.
        Box("hips", Paint.Metal, new(0, 0.95f, -0.01f), new(0.19f, 0.11f, 0.15f), 0.9f, 0.015f);
        Box("hips", Paint.Armor, new(0, 1.0f, 0.02f), new(0.21f, 0.05f, 0.15f), 0.9f);
        Face("hips", Paint.Armor, 0.04f, 0.13f, 0.75f, 0.012f,
            new(-0.075f, 0.98f), new(0.075f, 0.98f), new(0.07f, 0.87f), new(0.035f, 0.8f), new(-0.035f, 0.8f), new(-0.07f, 0.87f));
        Box("hips", Paint.Glow, new(0, 0.885f, 0.131f), new(0.052f, 0.016f, 0.01f), 1, 0.003f);
        Box("hips", Paint.Armor, new(0, 0.93f, -0.11f), new(0.17f, 0.13f, 0.07f), 0.8f);

        foreach (var (s, x) in (ReadOnlySpan<(string, float)>)[("L", 1), ("R", -1)])
        {
            Joint("hips", new(x * 0.14f, 0.93f, -0.01f), Vector3.Right, 0.062f, 0.045f);

            // Ombro e ombreira alta, com a fenda vermelha na face de fora.
            Joint("upper_arm." + s, new(x * 0.215f, 1.445f, -0.065f), Vector3.Back, 0.068f, 0.075f);
            Box("upper_arm." + s, Paint.Armor, new(x * 0.245f, 1.565f, -0.065f), new(0.27f, 0.11f, 0.27f), 0.78f, 0.022f);
            Box("upper_arm." + s, Paint.Armor, new(x * 0.19f, 1.637f, -0.065f), new(0.13f, 0.045f, 0.21f), 0.75f);
            Box("upper_arm." + s, Paint.Armor, new(x * 0.345f, 1.55f, -0.065f), new(0.09f, 0.07f, 0.23f), 0.7f);
            Box("upper_arm." + s, Paint.Metal, new(x * 0.27f, 1.624f, -0.065f), new(0.04f, 0.012f, 0.1f), 1, 0.003f);
            Box("upper_arm." + s, Paint.Glow, new(x * 0.272f, 1.631f, -0.065f), new(0.018f, 0.008f, 0.075f), 1, 0.002f);
            Rod("upper_arm." + s, Paint.Metal, new(x * 0.22f, 1.445f, -0.065f), new(x * 0.49f, 1.445f, -0.068f), 0.038f);
            Box("upper_arm." + s, Paint.Armor, new(x * 0.37f, 1.475f, -0.065f), new(0.15f, 0.11f, 0.17f), 0.82f, 0.018f);

            // Cotovelo, antebraço grosso e mão.
            Joint("forearm." + s, new(x * 0.5f, 1.445f, -0.068f), Vector3.Up, 0.055f, 0.052f);
            Rod("forearm." + s, Paint.Metal, new(x * 0.5f, 1.445f, -0.068f), new(x * 0.76f, 1.45f, -0.066f), 0.033f);
            Box("forearm." + s, Paint.Armor, new(x * 0.645f, 1.458f, -0.066f), new(0.21f, 0.15f, 0.17f), 0.9f, 0.022f);
            Box("forearm." + s, Paint.Armor, new(x * 0.625f, 1.545f, -0.066f), new(0.16f, 0.04f, 0.12f), 0.8f);
            Box("forearm." + s, Paint.Metal, new(x * 0.73f, 1.535f, -0.066f), new(0.03f, 0.02f, 0.09f), 1, 0.004f);
            Box("hand." + s, Paint.Metal, new(x * 0.8f, 1.462f, -0.064f), new(0.07f, 0.045f, 0.095f), 0.9f, 0.008f);
            Box("hand." + s, Paint.Armor, new(x * 0.8f, 1.492f, -0.064f), new(0.06f, 0.018f, 0.085f), 0.8f, 0.004f);
            for (int i = 0; i < 3; i++)
                Box("hand." + s, Paint.Metal, new(x * 0.848f, 1.44f, -0.095f + i * 0.031f), new(0.035f, 0.055f, 0.024f), 1, 0.005f);
            Box("hand." + s, Paint.Metal, new(x * 0.81f, 1.428f, -0.015f), new(0.05f, 0.025f, 0.025f), 1, 0.005f);

            // Coxa: placa grande com a fenda vermelha, sobre o osso aparente.
            float leg = x * 0.1f;
            Rod("thigh." + s, Paint.Metal, new(x * 0.11f, 0.93f, -0.01f), new(leg, 0.52f, 0), 0.042f);
            Face("thigh." + s, Paint.Armor, -0.02f, 0.125f, 0.76f, 0.018f,
                new(x * 0.03f, 0.85f), new(x * 0.175f, 0.89f), new(x * 0.22f, 0.78f), new(x * 0.185f, 0.59f), new(x * 0.04f, 0.59f), new(x * 0.018f, 0.76f));
            Box("thigh." + s, Paint.Armor, new(x * 0.11f, 0.73f, -0.065f), new(0.165f, 0.24f, 0.1f), 1.1f, 0.018f);
            Box("thigh." + s, Paint.Metal, new(x * 0.11f, 0.79f, 0.126f), new(0.08f, 0.028f, 0.012f), 1, 0.003f);
            Box("thigh." + s, Paint.Glow, new(x * 0.11f, 0.79f, 0.134f), new(0.062f, 0.013f, 0.008f), 1, 0.002f);

            // Joelho com joelheira; canela que abre para baixo e pistão atrás.
            Joint("shin." + s, new(leg, 0.52f, 0), Vector3.Right, 0.064f, 0.062f);
            Face("shin." + s, Paint.Armor, 0.04f, 0.12f, 0.68f, 0.012f,
                new(x * 0.065f, 0.585f), new(x * 0.135f, 0.585f), new(x * 0.16f, 0.52f), new(x * 0.13f, 0.455f), new(x * 0.07f, 0.455f), new(x * 0.04f, 0.52f));
            Rod("shin." + s, Paint.Metal, new(leg, 0.52f, 0), new(leg, 0.1f, -0.005f), 0.036f);
            Box("shin." + s, Paint.Armor, new(leg, 0.28f, 0.035f), new(0.21f, 0.28f, 0.19f), 0.68f, 0.028f);
            Face("shin." + s, Paint.Armor, 0.09f, 0.16f, 0.6f, 0.008f,
                new(x * 0.06f, 0.44f), new(x * 0.14f, 0.44f), new(x * 0.175f, 0.18f), new(x * 0.025f, 0.18f));
            Box("shin." + s, Paint.Armor, new(leg, 0.34f, -0.075f), new(0.14f, 0.19f, 0.08f), 0.8f);
            Rod("shin." + s, Paint.Metal, new(leg, 0.47f, -0.055f), new(leg, 0.12f, -0.085f), 0.022f);
            Rod("shin." + s, Paint.Steel, new(leg, 0.26f, -0.073f), new(leg, 0.14f, -0.083f), 0.015f);

            // Pé: tornozelo redondo, bota pesada e biqueira dividida.
            Joint("foot." + s, new(x * 0.095f, 0.11f, -0.01f), Vector3.Right, 0.05f, 0.072f);
            Box("foot." + s, Paint.Armor, new(x * 0.1f, 0.058f, 0.035f), new(0.2f, 0.1f, 0.21f), 0.75f, 0.018f);
            Box("foot." + s, Paint.Armor, new(x * 0.097f, 0.04f, -0.08f), new(0.11f, 0.075f, 0.08f), 0.7f);
            foreach (float half in (float[])[-1, 1])
                Box("toe." + s, Paint.Armor, new(x * 0.1f + half * 0.052f, 0.032f, 0.165f), new(0.088f, 0.07f, 0.11f), 0.7f, 0.012f);
        }

        Rifle(On("hand.R"), Box);
        return parts.ToDictionary(p => p.Key, p => p.Value.Build());
    }

    /// <summary>Fuzil longo. No modelo parado o cano segue o braço direito (-X) e o alto da arma é +Z.</summary>
    private static void Rifle(HullBuilder hand, Action<string, Paint, Vector3, Vector3, float, float> box)
    {
        const float y = 1.405f;
        // x cresce para o cano; z para o alto da arma.
        void Box(Paint paint, float x, float z, float length, float height, float width = 0.055f, float taper = 1) =>
            box("hand.R", paint, new(-x, y, z * 1.25f), new(length, width * 1.25f, height * 1.3f), taper, 0.006f);
        void Barrel(Paint paint, float from, float to, float z, float radius) => hand.Rod(paint, new(-from, y, z * 1.25f), new(-to, y, z * 1.25f), radius * 1.2f, radius * 1.2f, 10);

        // Coronha, corpo e gatilho.
        Box(Paint.Metal, 0.56f, -0.005f, 0.1f, 0.105f);
        Box(Paint.Armor, 0.515f, -0.005f, 0.03f, 0.125f, 0.06f);
        Box(Paint.Metal, 0.66f, 0.02f, 0.11f, 0.05f, 0.04f);
        Box(Paint.Metal, 0.89f, 0.01f, 0.37f, 0.095f, 0.066f);
        Box(Paint.Armor, 0.91f, 0.02f, 0.26f, 0.045f, 0.074f);
        Box(Paint.Metal, 0.805f, -0.068f, 0.045f, 0.085f, 0.04f);
        Box(Paint.Metal, 0.855f, -0.05f, 0.075f, 0.014f, 0.022f);
        // Carregador inclinado.
        Box(Paint.Metal, 0.945f, -0.07f, 0.085f, 0.07f, 0.045f);
        Box(Paint.Armor, 0.965f, -0.13f, 0.085f, 0.07f, 0.049f);
        // Trilho e mira.
        Box(Paint.Metal, 0.95f, 0.072f, 0.34f, 0.022f, 0.032f);
        for (int i = 0; i < 6; i++) Box(Paint.Steel, 0.82f + i * 0.052f, 0.087f, 0.018f, 0.012f, 0.028f);
        Box(Paint.Metal, 0.9f, 0.108f, 0.11f, 0.036f, 0.036f);
        // Guarda-mão, cano e quebra-chamas.
        Box(Paint.Metal, 1.2f, 0.015f, 0.25f, 0.075f, 0.058f);
        Box(Paint.Armor, 1.2f, -0.035f, 0.19f, 0.03f, 0.048f);
        Box(Paint.Metal, 1.17f, -0.065f, 0.035f, 0.05f, 0.032f);
        Barrel(Paint.Steel, 1.32f, 1.47f, 0.015f, 0.018f);
        Barrel(Paint.Metal, 1.32f, 1.38f, 0.015f, 0.029f);
        Barrel(Paint.Metal, 1.45f, 1.54f, 0.015f, 0.031f);
        // Luzes nos dois lados.
        foreach (float side in (float[])[-1, 1])
        {
            box("hand.R", Paint.Glow, new(-0.93f, y + side * 0.048f, 0.025f), new(0.09f, 0.006f, 0.012f), 1, 0.002f);
            box("hand.R", Paint.Glow, new(-1.2f, y + side * 0.038f, 0.019f), new(0.12f, 0.006f, 0.01f), 1, 0.002f);
        }
    }
}
