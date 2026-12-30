using System;
using System.Collections.Generic;
using Godot;

namespace IronGambit;

/// <summary>
/// Desenha todos os Skitterlings (Nhar'ek) em um único lote. A malha é feita aqui e as seis patas
/// são animadas no shader.
/// </summary>
public partial class SkitterRenderer : MultiMeshInstance3D
{
    private const int Stride = 16; // 12 da transformação + 4 de estado
    /// <summary>Verde-ácido dos Nhar'ek.</summary>
    public static readonly Color Acid = new("8cff3a");
    private static readonly Color Shell = new("4a2266"), Dark = new("1d1224"), Claw = new("b9a58c");

    private readonly float[] _buffer;
    private int _used;
    private readonly Stack<int> _free = [];

    public SkitterRenderer(int capacity)
    {
        _buffer = new float[capacity * Stride];
        var mesh = BuildMesh();
        mesh.SurfaceSetMaterial(0, new ShaderMaterial { Shader = GD.Load<Shader>("res://game/unidades/skitter.gdshader") });
        Multimesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true,
            Mesh = mesh, InstanceCount = capacity,
        };
        CustomAabb = new Aabb(new Vector3(-300, -5, -300), new Vector3(600, 20, 600));
    }

    public IUnitView Add(Vector3 position, Vector3 facing) =>
        new Skitterling(this, _free.TryPop(out int index) ? index : _used++, position, facing);

    public void Flush() => Multimesh.Buffer = _buffer;

    /// <summary>Frente em -Z, pés em y = 0, cerca de 1,2 m de comprimento. Alfa da cor: brilho. UV: grupo e peso da pata.</summary>
    private static ArrayMesh BuildMesh()
    {
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);

        // Pirâmide facetada entre dois pontos.
        void Limb(Vector3 from, Vector3 to, float fromRadius, float toRadius, Color color, int sides = 5,
            float group = 0, float fromWeight = 0, float toWeight = 0, float glow = 0)
        {
            Vector3 axis = (to - from).Normalized();
            Vector3 u = axis.Cross(Mathf.Abs(axis.Y) < 0.9f ? Vector3.Up : Vector3.Right).Normalized(), v = axis.Cross(u);
            Vector3 Ring(Vector3 center, float radius, int i) =>
                center + (u * Mathf.Cos(i * Mathf.Tau / sides) + v * Mathf.Sin(i * Mathf.Tau / sides)) * radius;
            void Triangle(Vector3 a, float wa, Vector3 b, float wb, Vector3 c, float wc)
            {
                Vector3 normal = (c - a).Cross(b - a);
                if (normal.LengthSquared() < 1e-12f) return;
                normal = normal.Normalized();
                // Vira para fora do eixo; o Godot espera sentido horário.
                if (normal.Dot((a + b + c) / 3 - (from + to) / 2) < 0) (normal, b, c, wb, wc) = (-normal, c, b, wc, wb);
                foreach (var (p, weight) in ((Vector3, float)[])[(a, wa), (b, wb), (c, wc)])
                {
                    tool.SetColor(color.SrgbToLinear() with { A = glow }); // a cor do vértice é lida como linear
                    tool.SetNormal(normal);
                    tool.SetUV(new Vector2(group, weight));
                    tool.AddVertex(p);
                }
            }
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = Ring(from, fromRadius, i), b = Ring(from, fromRadius, i + 1), c = Ring(to, toRadius, i), d = Ring(to, toRadius, i + 1);
                Triangle(a, fromWeight, b, fromWeight, c, toWeight);
                Triangle(b, fromWeight, d, toWeight, c, toWeight);
                Triangle(from, fromWeight, b, fromWeight, a, fromWeight);
                Triangle(to, toWeight, c, toWeight, d, toWeight);
            }
        }

        // Abdômen, tórax e cabeça.
        Limb(new(0, 0.34f, 0.72f), new(0, 0.46f, 0.34f), 0.02f, 0.24f, Shell, 7);
        Limb(new(0, 0.46f, 0.34f), new(0, 0.38f, 0.04f), 0.24f, 0.09f, Shell, 7);
        Limb(new(0, 0.38f, 0.06f), new(0, 0.42f, -0.3f), 0.15f, 0.13f, Dark, 6);
        Limb(new(0, 0.42f, -0.28f), new(0, 0.36f, -0.56f), 0.17f, 0.06f, Shell, 6);
        // Linha verde nas costas: é o que se vê de cima.
        Limb(new(0, 0.71f, 0.34f), new(0, 0.6f, 0.06f), 0.035f, 0.02f, Acid, 4, glow: 1);
        Limb(new(0, 0.52f, 0.66f), new(0, 0.71f, 0.34f), 0.012f, 0.035f, Acid, 4, glow: 1);
        foreach (int side in (int[])[-1, 1])
        {
            // Olho e mandíbula.
            Limb(new(side * 0.09f, 0.46f, -0.44f), new(side * 0.12f, 0.48f, -0.5f), 0.04f, 0.01f, Acid, 4, glow: 1);
            Limb(new(side * 0.07f, 0.34f, -0.52f), new(side * 0.17f, 0.3f, -0.72f), 0.045f, 0.03f, Claw, 4);
            Limb(new(side * 0.17f, 0.3f, -0.72f), new(side * 0.04f, 0.27f, -0.85f), 0.03f, 0.004f, Claw, 4);
            for (int i = 0; i < 3; i++)
            {
                float z = -0.2f + i * 0.2f, spread = (i - 1) * 0.28f;
                // Pernas alternadas, como inseto: três no chão enquanto três avançam.
                float group = (i + (side > 0 ? 1 : 0)) % 2;
                Vector3 hip = new(side * 0.12f, 0.38f, z), knee = new(side * 0.44f, 0.58f, z + spread * 0.7f), foot = new(side * 0.66f, 0, z + spread * 1.5f);
                Limb(hip, knee, 0.055f, 0.04f, Dark, 4, group, 0, 0.45f);
                Limb(knee, foot, 0.04f, 0.008f, Shell, 4, group, 0.45f, 1);
            }
        }
        return tool.Commit();
    }

    private sealed class Skitterling : IUnitView
    {
        private const float StepLength = 0.22f;
        private readonly SkitterRenderer _owner;
        private readonly int _index;
        private float _heading, _phase, _bite;

        public Vector3 Position { get; private set; }
        public float CenterHeight => 0.45f;
        public IEnumerable<Vector3> Footfalls => [];

        public Skitterling(SkitterRenderer owner, int index, Vector3 position, Vector3 facing)
        {
            (_owner, _index) = (owner, index);
            _heading = Motion.Yaw(facing);
            _phase = index * 1.7f; // dessincroniza os passos
            Animate(position, Vector3.Zero, facing, 0);
        }

        public void Animate(Vector3 position, Vector3 velocity, Vector3 facing, float dt)
        {
            Position = position;
            float speed = velocity.Length();
            _heading = Mathf.LerpAngle(_heading, Motion.Yaw(speed > 0.6f ? velocity : facing), Motion.Smooth(10, dt));
            _bite *= 1 - Motion.Smooth(9, dt);
            _phase = Mathf.PosMod(_phase + speed * dt * Mathf.Pi / (2 * StepLength), Mathf.Tau);

            var b = _owner._buffer.AsSpan(_index * Stride, Stride);
            var (sin, cos) = MathF.SinCos(_heading);
            b[0] = cos; b[1] = 0; b[2] = sin; b[3] = position.X;
            b[4] = 0; b[5] = 1; b[6] = 0; b[7] = position.Y;
            b[8] = -sin; b[9] = 0; b[10] = cos; b[11] = position.Z;
            b[12] = _phase; b[13] = Mathf.Min(1, speed / 1.5f); b[14] = _bite; b[15] = 0;
        }

        public Vector3 Fire()
        {
            _bite = 1;
            return Position + new Vector3(0, 0.3f, -0.7f).Rotated(Vector3.Up, _heading);
        }

        public void Hide()
        {
            _owner._buffer.AsSpan(_index * Stride, 12).Clear();
            _owner._free.Push(_index);
        }
    }
}
