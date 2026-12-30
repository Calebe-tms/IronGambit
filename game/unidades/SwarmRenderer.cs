using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace IronGambit;

/// <summary>Desenha todos os drones de um time em um único lote. As patas são animadas no shader.</summary>
public partial class SwarmRenderer : MultiMeshInstance3D
{
    private const int Stride = 16; // 12 da transformação + 4 de estado
    private const float ModelScale = 0.88f;
    // Onde o drone está dentro do arquivo original, com os pés em y = 0.
    private static readonly Vector3 ModelOrigin = new(2.26f, 0, -5.36f);
    private static readonly Vector3 Muzzle = new Vector3(0, 0.94f, -0.5f) * ModelScale;

    private readonly float[] _buffer;
    private int _used;
    private readonly Stack<int> _free = [];

    public SwarmRenderer(TeamLook look, int capacity)
    {
        _buffer = new float[capacity * Stride];
        Multimesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true,
            Mesh = BuildMesh(look), InstanceCount = capacity,
        };
        CustomAabb = new Aabb(new Vector3(-300, -5, -300), new Vector3(600, 20, 600));
    }

    /// <summary>Reaproveita o lugar de quem já morreu.</summary>
    public IUnitView Add(Vector3 position, Vector3 facing) =>
        new Drone(this, _free.TryPop(out int index) ? index : _used++, position, facing);

    /// <summary>Envia o estado de todos à placa de vídeo; chamar uma vez por quadro.</summary>
    public void Flush() => Multimesh.Buffer = _buffer;

    private static ArrayMesh BuildMesh(TeamLook look)
    {
        var scene = GD.Load<PackedScene>("res://assets/personagens/enxame/spider_drone.glb").Instantiate<Node3D>();
        var result = new ArrayMesh();
        // O modelo olha para +Z; o jogo usa -Z.
        var toGame = new Transform3D(new Basis(Vector3.Up, Mathf.Pi).Scaled(Vector3.One * ModelScale), Vector3.Zero)
            * new Transform3D(Basis.Identity, -ModelOrigin);
        foreach (var node in scene.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>())
        {
            var local = node.Transform;
            for (var p = node.GetParent() as Node3D; p != null; p = p.GetParent() as Node3D) local = p.Transform * local;
            bool isBody = node.Name == "Object_2";
            AddSurface(result, node.Mesh, toGame * local, isBody);
            var material = look.Repaint("swarm", node.Mesh.SurfaceGetMaterial(0));
            material.SetShaderParameter("paint", isBody ? 0.85f : 0.45f);
            result.SurfaceSetMaterial(result.GetSurfaceCount() - 1, material);
        }
        scene.Free();
        return result;
    }

    private static void AddSurface(ArrayMesh target, Mesh source, Transform3D transform, bool isBody)
    {
        var arrays = source.SurfaceGetArrays(0);
        var vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
        var tangents = arrays[(int)Mesh.ArrayType.Tangent].AsFloat32Array();
        var parts = new Vector2[vertices.Length];
        Basis rotation = transform.Basis.Orthonormalized();
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 v = vertices[i] = transform * vertices[i];
            normals[i] = (rotation * normals[i]).Normalized();
            var t = rotation * new Vector3(tangents[i * 4], tangents[i * 4 + 1], tangents[i * 4 + 2]);
            (tangents[i * 4], tangents[i * 4 + 1], tangents[i * 4 + 2]) = (t.X, t.Y, t.Z);

            Vector3 model = v / ModelScale;
            bool isLeg = !isBody && Mathf.Abs(model.X) > 0.335f;
            float part = isBody ? 0 : !isLeg ? 1 : model.X * model.Z > 0 ? 2 : 3;
            float reach = new Vector2(model.X, model.Z).Length();
            parts[i] = new Vector2(part, isLeg ? Mathf.Clamp((reach - 0.42f) / 0.36f, 0, 1) : 0);
        }
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.Tangent] = tangents;
        arrays[(int)Mesh.ArrayType.TexUV2] = parts;
        target.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
    }

    private sealed class Drone : IUnitView
    {
        private const float StepLength = 0.2f; // igual a "stride" no shader
        private readonly SwarmRenderer _owner;
        private readonly int _index;
        private Vector3 _velocity;
        private float _heading, _aim, _phase, _recoil;

        public Vector3 Position { get; private set; }
        public float CenterHeight => 0.55f;
        public IEnumerable<Vector3> Footfalls => [];

        public Drone(SwarmRenderer owner, int index, Vector3 position, Vector3 facing)
        {
            (_owner, _index) = (owner, index);
            _heading = _aim = Motion.Yaw(facing);
            _phase = index * 1.7f; // dessincroniza os passos
            Animate(position, Vector3.Zero, facing, 0);
        }

        public void Animate(Vector3 position, Vector3 velocity, Vector3 facing, float dt)
        {
            Position = position;
            _velocity = _velocity.Lerp(velocity, Motion.Smooth(12, dt));
            float speed = _velocity.Length();
            _heading = Mathf.LerpAngle(_heading, Motion.Yaw(speed > 0.6f ? _velocity : facing), Motion.Smooth(8, dt));
            _aim = Mathf.LerpAngle(_aim, Motion.Yaw(facing), Motion.Smooth(14, dt));
            _recoil *= 1 - Motion.Smooth(12, dt);
            // Cada meio ciclo o pé percorre dois passos: os pés não deslizam no chão.
            _phase = Mathf.PosMod(_phase + speed * dt * Mathf.Pi / (2 * StepLength), Mathf.Tau);

            var b = _owner._buffer.AsSpan(_index * Stride, Stride);
            var (sin, cos) = MathF.SinCos(_heading);
            b[0] = cos; b[1] = 0; b[2] = sin; b[3] = position.X;
            b[4] = 0; b[5] = 1; b[6] = 0; b[7] = position.Y;
            b[8] = -sin; b[9] = 0; b[10] = cos; b[11] = position.Z;
            b[12] = _phase; b[13] = Mathf.Min(1, speed / 1.5f); b[14] = _aim - _heading; b[15] = _recoil;
        }

        public Vector3 Fire()
        {
            _recoil = 1;
            return Position + Muzzle.Rotated(Vector3.Up, _aim);
        }

        public void Hide()
        {
            _owner._buffer.AsSpan(_index * Stride, 12).Clear();
            _owner._free.Push(_index);
        }
    }
}
