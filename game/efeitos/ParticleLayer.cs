using System;
using Godot;

namespace IronGambit;

public struct Particle
{
    public Vector3 Position, Velocity;
    public float Age, Life, StartSize, EndSize, Drag, Gravity, Roll, Spin;
    /// <summary>Alfa de Color é a opacidade inicial; some ao fim da vida.</summary>
    public Color Color, EndColor;
}

public enum ParticleShape { Billboard, Streak, Ground }

/// <summary>Muitas partículas do mesmo tipo desenhadas de uma só vez.</summary>
public partial class ParticleLayer : MultiMeshInstance3D
{
    private const int Stride = 16; // 12 da transformação + 4 da cor
    private readonly Particle[] _items;
    private readonly float[] _buffer;
    private readonly ParticleShape _shape;
    private int _count;

    public ParticleLayer(int capacity, ParticleShape shape, Material material)
    {
        _items = new Particle[capacity];
        _buffer = new float[capacity * Stride];
        _shape = shape;
        Multimesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true,
            Mesh = new QuadMesh(), InstanceCount = capacity, VisibleInstanceCount = 0,
        };
        MaterialOverride = material;
        CastShadow = ShadowCastingSetting.Off;
        CustomAabb = new Aabb(new Vector3(-300, -50, -300), new Vector3(600, 200, 600));
    }

    public void Clear() => _count = 0;

    public void Emit(in Particle p)
    {
        // Cheio: substitui a primeira em vez de descartar a nova.
        if (_count == _items.Length) _items[0] = p;
        else _items[_count++] = p;
    }

    public void Update(float dt, Basis camera)
    {
        for (int i = 0; i < _count; i++)
        {
            ref var p = ref _items[i];
            p.Age += dt;
            if (p.Age >= p.Life)
            {
                _items[i--] = _items[--_count];
                continue;
            }
            p.Velocity *= Mathf.Exp(-p.Drag * dt);
            p.Velocity.Y -= p.Gravity * dt;
            p.Position += p.Velocity * dt;
            p.Roll += p.Spin * dt;
            Write(i, p, camera);
        }
        Multimesh.VisibleInstanceCount = _count;
        if (_count > 0) Multimesh.Buffer = _buffer;
    }

    private void Write(int i, in Particle p, Basis camera)
    {
        float t = p.Age / p.Life;
        // Cresce rápido e desacelera, como uma explosão.
        float size = Mathf.Lerp(p.StartSize, p.EndSize, 1 - (1 - t) * (1 - t));
        Vector3 x, y;
        if (_shape == ParticleShape.Streak && p.Velocity.LengthSquared() > 0.01f)
        {
            Vector3 dir = p.Velocity.Normalized();
            x = dir * (size + p.Velocity.Length() * 0.045f);
            y = camera.Z.Cross(dir).Normalized() * size;
        }
        else
        {
            var (sin, cos) = MathF.SinCos(p.Roll);
            Vector3 right = _shape == ParticleShape.Ground ? Vector3.Right : camera.X;
            Vector3 up = _shape == ParticleShape.Ground ? Vector3.Forward : camera.Y;
            x = (right * cos + up * sin) * size;
            y = (up * cos - right * sin) * size;
        }
        Color c = p.Color.Lerp(p.EndColor, t);
        // Marcas no chão só somem no fim; o resto desbota o tempo todo.
        float fade = _shape == ParticleShape.Ground ? Mathf.Min(1, (1 - t) * 8) : 1 - t * t;
        var b = _buffer.AsSpan(i * Stride, Stride);
        b[0] = x.X; b[1] = y.X; b[2] = 0; b[3] = p.Position.X;
        b[4] = x.Y; b[5] = y.Y; b[6] = 0; b[7] = p.Position.Y;
        b[8] = x.Z; b[9] = y.Z; b[10] = 0; b[11] = p.Position.Z;
        b[12] = c.R; b[13] = c.G; b[14] = c.B; b[15] = p.Color.A * fade;
    }
}
