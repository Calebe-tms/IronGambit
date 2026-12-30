using System;
using Godot;

namespace IronGambit;

/// <summary>Pedaços de metal que voam, quicam e ficam no chão por um tempo.</summary>
public partial class DebrisLayer : Node3D
{
    private struct Piece
    {
        public Vector3 Position, Velocity, Size, Axis;
        public float Angle, Spin, Age, Life;
        public Color Color;
    }

    private const int Capacity = 900, Shapes = 3;
    private readonly Piece[] _pieces = new Piece[Capacity];
    private readonly MultiMesh[] _meshes = new MultiMesh[Shapes];
    private int _next;

    public DebrisLayer()
    {
        var material = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Metallic = 0.7f, Roughness = 0.45f };
        // Chapa rasgada, viga e bloco amassado: cada pedaço usa um dos três.
        ArrayMesh[] shapes =
        [
            Shard([new(0.6f, 0.05f), new(0.15f, 0.45f), new(-0.55f, 0.3f), new(-0.3f, -0.1f), new(-0.45f, -0.5f), new(0.25f, -0.3f)], 0.12f, 0.18f),
            Shard([new(0.75f, 0.08f), new(0.6f, 0.17f), new(-0.7f, 0.1f), new(-0.62f, -0.12f), new(0.7f, -0.1f)], 0.18f, 0.05f),
            Shard([new(0.45f, 0.1f), new(0.1f, 0.4f), new(-0.4f, 0.2f), new(-0.25f, -0.35f), new(0.3f, -0.3f)], 0.45f, 0.2f),
        ];
        var bounds = new Aabb(new Vector3(-300, -50, -300), new Vector3(600, 200, 600));
        for (int s = 0; s < Shapes; s++)
        {
            _meshes[s] = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true,
                Mesh = shapes[s], InstanceCount = Capacity / Shapes,
            };
            AddChild(new MultiMeshInstance3D { Multimesh = _meshes[s], MaterialOverride = material, CustomAabb = bounds });
        }
        Clear();
    }

    public void Clear()
    {
        Array.Clear(_pieces);
        for (int i = 0; i < Capacity; i++) Place(i, new Transform3D(Basis.FromScale(Vector3.Zero), Vector3.Zero));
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
        _meshes[i % Shapes].SetInstanceColor(i / Shapes, color);
    }

    public void Update(float dt)
    {
        for (int i = 0; i < Capacity; i++)
        {
            ref var p = ref _pieces[i];
            if (p.Life <= 0) continue;
            p.Age += dt;
            float floor = p.Size.Y * 0.12f;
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
            // Parado, o pedaço deita no chão em vez de ficar de quina.
            var basis = p.Spin == 0 && p.Velocity == Vector3.Zero ? new Basis(Vector3.Up, p.Angle) : new Basis(p.Axis, p.Angle);
            Place(i, new Transform3D(basis.ScaledLocal(p.Size * shrink), p.Position));
        }
    }

    private void Place(int i, Transform3D transform) => _meshes[i % Shapes].SetInstanceTransform(i / Shapes, transform);

    /// <summary>Prisma irregular: contorno visto de cima, espessura e quanto o topo entorta.</summary>
    private static ArrayMesh Shard(Vector2[] outline, float thickness, float bend)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        st.SetSmoothGroup(uint.MaxValue); // faces planas
        int n = outline.Length;
        // O contorno precisa girar no sentido do ângulo crescente para as faces olharem para fora.
        Vector2[] ring = [.. outline];
        Array.Sort(ring, (a, b) => a.Angle().CompareTo(b.Angle()));
        Vector3 Low(int i) => new(ring[i].X, -thickness / 2 + ring[i].X * ring[i].Y * bend * 3, ring[i].Y);
        Vector3 High(int i) => Low(i) + new Vector3(0, thickness * (i % 2 == 0 ? 1 : 0.6f), 0);
        void Triangle(Vector3 a, Vector3 b, Vector3 c) { st.AddVertex(a); st.AddVertex(b); st.AddVertex(c); }
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            Triangle(new Vector3(0, thickness / 2, 0), High(i), High(j));
            Triangle(new Vector3(0, -thickness / 2, 0), Low(j), Low(i));
            Triangle(High(i), Low(i), Low(j));
            Triangle(High(i), Low(j), High(j));
        }
        st.GenerateNormals();
        return st.Commit();
    }
}
