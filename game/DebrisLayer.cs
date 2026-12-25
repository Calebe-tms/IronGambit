using System;
using Godot;

namespace IronGambit;

/// <summary>Pedaços de metal que voam, quicam e ficam no chão por um tempo.</summary>
public partial class DebrisLayer : MultiMeshInstance3D
{
    private struct Piece
    {
        public Vector3 Position, Velocity, Size, Axis;
        public float Angle, Spin, Age, Life;
        public Color Color;
    }

    private const int Capacity = 700;
    private readonly Piece[] _pieces = new Piece[Capacity];
    private int _next;

    public DebrisLayer()
    {
        Multimesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true,
            Mesh = new BoxMesh(), InstanceCount = Capacity,
        };
        MaterialOverride = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Metallic = 0.6f, Roughness = 0.55f };
        CustomAabb = new Aabb(new Vector3(-200, -50, -200), new Vector3(400, 200, 400));
        Clear();
    }

    public void Clear()
    {
        Array.Clear(_pieces);
        for (int i = 0; i < Capacity; i++) Multimesh.SetInstanceTransform(i, new Transform3D(Basis.FromScale(Vector3.Zero), Vector3.Zero));
    }

    public void Emit(Vector3 position, Vector3 velocity, Vector3 size, Color color, float life, Random random)
    {
        int i = _next;
        _next = (_next + 1) % Capacity;
        _pieces[i] = new Piece
        {
            Position = position, Velocity = velocity, Size = size, Color = color, Life = life,
            Axis = new Vector3(random.NextSingle() - 0.5f, random.NextSingle() - 0.5f, random.NextSingle() - 0.4f).Normalized(),
            Angle = random.NextSingle() * Mathf.Tau, Spin = 6 + random.NextSingle() * 14,
        };
        Multimesh.SetInstanceColor(i, color);
    }

    public void Update(float dt)
    {
        for (int i = 0; i < Capacity; i++)
        {
            ref var p = ref _pieces[i];
            if (p.Life <= 0) continue;
            p.Age += dt;
            float floor = Mathf.Min(p.Size.X, Mathf.Min(p.Size.Y, p.Size.Z)) * 0.5f;
            p.Velocity.Y -= 16 * dt;
            p.Position += p.Velocity * dt;
            p.Angle += p.Spin * dt;
            if (p.Position.Y < floor)
            {
                p.Position.Y = floor;
                p.Velocity = new Vector3(p.Velocity.X * 0.55f, Mathf.Abs(p.Velocity.Y) * 0.35f, p.Velocity.Z * 0.55f);
                p.Spin *= 0.5f;
                if (p.Velocity.LengthSquared() < 0.4f) { p.Velocity = Vector3.Zero; p.Spin = 0; }
            }
            float shrink = Mathf.Clamp(p.Life - p.Age, 0, 1);
            if (shrink <= 0) p.Life = 0;
            Multimesh.SetInstanceTransform(i, new Transform3D(new Basis(p.Axis, p.Angle).ScaledLocal(p.Size * shrink), p.Position));
        }
    }
}
