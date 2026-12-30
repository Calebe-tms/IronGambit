using System.Collections.Generic;
using System.Linq;
using Godot;

namespace IronGambit;

/// <summary>
/// Quadrúpede blindado (modelo de tools/blender/tarantula.py). As quatro pernas andam em pares
/// diagonais com os pés cravados no chão; o corpo mira por conta própria e os canhões atiram alternados.
/// </summary>
public partial class TarantulaView : Node3D, IHeavyView
{
    private const float Coxa = 0.6f, Femur = 1.4f, Tibia = 1.7f, HullHeight = 1.6f, Ankle = 0.45f;
    private static readonly StringName Burn = "burn";
    // Metade direita; a esquerda é espelhada.
    private static readonly Vector3[] Hips = [new(0.95f, 0, -0.85f), new(0.95f, 0, 0.85f)];
    private static readonly Vector3[] Feet = [new(2.75f, 0, -2.55f), new(2.75f, 0, 2.55f)];

    private sealed class Leg
    {
        public required Vector3 Hip, Rest;
        public required int Group;
        public required Node3D Coxa, Femur, Tibia, Foot;
        public Vector3 At, From;
        public float Step = 1; // 1 = no chão
    }

    private readonly Node3D _hull, _turret;
    private readonly Node3D[] _barrels;
    private readonly Vector3[] _barrelRest;
    private readonly Vector3 _muzzle;
    private readonly float[] _recoil = new float[2];
    private readonly Leg[] _legs;
    private readonly List<MeshInstance3D> _meshes = [];
    private readonly List<Vector3> _footfalls = [];
    private Vector3 _velocity;
    private float _heading, _aim, _time, _fall;
    private int _nextBarrel, _nextGroup;

    public float CenterHeight => 2.5f;
    public float StepWeight => 0.3f;
    public IEnumerable<Vector3> Footfalls => _footfalls;
    public float FallTime => 1.2f;

    public TarantulaView(TeamLook look, Vector3 position, Vector3 facing)
    {
        var model = GD.Load<PackedScene>("res://assets/personagens/tarantula/tarantula.glb").Instantiate<Node3D>();
        AddChild(model);
        foreach (var mesh in model.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>())
            for (int s = 0; s < mesh.Mesh.GetSurfaceCount(); s++)
                mesh.SetSurfaceOverrideMaterial(s, look.Livery(mesh.Mesh.SurfaceGetMaterial(s).ResourceName));
        Node3D Find(string name) => (Node3D)model.FindChild(name, true, false);
        _hull = Find("Hull");
        _turret = Find("Turret");
        _barrels = [Find("Barrel_L"), Find("Barrel_R")];
        _barrelRest = [.. _barrels.Select(b => b.Position)];
        _muzzle = Find("Muzzle_L").Position;

        // O arquivo traz uma perna só; cada uma das quatro é uma cópia.
        Node3D[] templates = [Find("Coxa"), Find("Femur"), Find("Tibia"), Find("Foot")];
        _legs = [.. Enumerable.Range(0, 4).Select(i =>
        {
            int row = i / 2, side = i % 2 == 0 ? 1 : -1;
            var mirror = new Vector3(side, 1, 1);
            var parts = templates.Select(t => (Node3D)t.Duplicate()).ToArray();
            foreach (var p in parts) model.AddChild(p);
            return new Leg
            {
                Hip = Hips[row] * mirror, Rest = Feet[row] * mirror, Group = (row + i) % 2,
                Coxa = parts[0], Femur = parts[1], Tibia = parts[2], Foot = parts[3],
            };
        })];
        foreach (var t in templates)
        {
            model.RemoveChild(t);
            t.QueueFree();
        }
        _meshes.AddRange(model.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>());

        Position = position;
        _heading = _aim = Motion.Yaw(facing);
        _time = GD.Randf() * 10;
        foreach (var leg in _legs) leg.At = leg.From = RestOf(leg);
        Pose();
    }

    /// <summary>Lugar no mundo onde o pé descansa com o corpo na posição atual.</summary>
    private Vector3 RestOf(Leg leg) => Position + leg.Rest.Rotated(Vector3.Up, _heading);

    public void Animate(Vector3 position, Vector3 velocity, Vector3 facing, float dt)
    {
        Position = position;
        _velocity = _velocity.Lerp(velocity, Motion.Smooth(8, dt));
        bool walking = _velocity.Length() > 0.3f;
        _aim = Mathf.LerpAngle(_aim, Motion.Yaw(facing), Motion.Smooth(5, dt));
        _heading = Mathf.LerpAngle(_heading, walking ? Motion.Yaw(_velocity) : _aim, Motion.Smooth(1.6f, dt));
        for (int i = 0; i < 2; i++) _recoil[i] *= 1 - Motion.Smooth(4, dt);
        _time += dt;
        Walk(dt, walking);
        Pose();
    }

    private void Walk(float dt, bool walking)
    {
        _footfalls.Clear();
        float stepTime = Mathf.Clamp(0.9f / Mathf.Max(_velocity.Length(), 0.01f), 0.3f, 0.55f);
        // Um grupo só sai do chão quando o outro está apoiado.
        if (_legs.All(l => l.Step >= 1))
        {
            float limit = walking ? 0.3f : 0.15f;
            bool Late(int group) => _legs.Any(l => l.Group == group && l.At.DistanceTo(RestOf(l)) > limit);
            int group = Late(_nextGroup) ? _nextGroup : Late(1 - _nextGroup) ? 1 - _nextGroup : -1;
            if (group >= 0)
            {
                _nextGroup = 1 - group;
                foreach (var leg in _legs.Where(l => l.Group == group)) (leg.From, leg.Step) = (leg.At, 0);
            }
        }
        foreach (var leg in _legs.Where(l => l.Step < 1))
        {
            leg.Step = Mathf.Min(1, leg.Step + dt / stepTime);
            Vector3 target = RestOf(leg) + _velocity * ((1 - leg.Step) * stepTime + stepTime * 0.5f);
            leg.At = leg.From.Lerp(target, Mathf.SmoothStep(0, 1, leg.Step)) + Vector3.Up * (Mathf.Sin(leg.Step * Mathf.Pi) * 0.6f);
            if (leg.Step < 1) continue;
            leg.At.Y = 0;
            if (walking) _footfalls.Add(leg.At);
        }
    }

    private void Pose()
    {
        float speed = Mathf.Min(1, _velocity.Length() / 1.5f);
        float swing = _legs.Max(l => l.Step < 1 ? Mathf.Sin(l.Step * Mathf.Pi) : 0);
        float drop = _fall * _fall; // cai acelerando
        float height = HullHeight + Mathf.Sin(_time * 1.3f) * 0.03f * (1 - speed) + swing * 0.05f - drop * 0.95f;
        float kick = _recoil[0] + _recoil[1];
        var turn = new Basis(Vector3.Up, _heading);
        _hull.Transform = new Transform3D(
            turn * Basis.FromEuler(new Vector3(drop * 0.08f, 0, Mathf.Sin(_time * 0.9f) * 0.008f + drop * 0.12f)),
            Vector3.Up * height);

        float look = Mathf.Wrap(_aim - _heading, -Mathf.Pi, Mathf.Pi);
        _turret.Basis = Basis.FromEuler(new Vector3(kick * 0.025f - drop * 0.2f, look, 0));
        for (int i = 0; i < 2; i++)
            _barrels[i].Position = _barrelRest[i] + new Vector3(0, 0, _recoil[i] * 0.4f);
        foreach (var leg in _legs) PoseLeg(leg, drop);
    }

    /// <summary>Quadril, coxa apontada para o pé e duas peças dobradas com o joelho para cima.</summary>
    private void PoseLeg(Leg leg, float drop)
    {
        Vector3 hip = _hull.Transform * leg.Hip;
        Vector3 ankle = leg.At - Position + Vector3.Up * Ankle;
        ankle += (leg.Rest * new Vector3(0.15f, 0, 0.1f)).Rotated(Vector3.Up, _heading) * drop;
        Vector3 outward = ((ankle - hip) with { Y = 0 }).Normalized();
        Vector3 root = hip + outward * Coxa;

        Vector3 reach = ankle - root;
        var flat = new Vector2(reach.Dot(outward), reach.Y);
        float distance = Mathf.Clamp(flat.Length(), Tibia - Femur + 0.05f, Femur + Tibia - 0.05f);
        flat = flat.Normalized() * distance;
        float open = Mathf.Acos(Mathf.Clamp((Femur * Femur + distance * distance - Tibia * Tibia) / (2 * Femur * distance), -1, 1));
        Vector2 knee2 = Vector2.FromAngle(flat.Angle() + open) * Femur;
        Vector3 knee = root + outward * knee2.X + Vector3.Up * knee2.Y;
        ankle = root + outward * flat.X + Vector3.Up * flat.Y;

        Vector3 side = outward.Cross(Vector3.Up);
        leg.Coxa.Transform = Along(hip, outward);
        leg.Femur.Transform = Along(root, (knee - root).Normalized());
        leg.Tibia.Transform = Along(knee, (ankle - knee).Normalized());
        leg.Foot.Transform = new Transform3D(new Basis(outward, Vector3.Up, side), ankle);

        // A peça aponta para +X a partir da junta.
        Transform3D Along(Vector3 from, Vector3 x) => new(new Basis(x, side.Cross(x), side), from);
    }

    public Vector3 Fire()
    {
        int barrel = _nextBarrel;
        _nextBarrel = 1 - _nextBarrel;
        _recoil[barrel] = 1;
        return Transform * _hull.Transform * _turret.Transform * (_barrelRest[barrel] + _muzzle);
    }

    public void StartFall()
    {
        foreach (var leg in _legs) (leg.Step, leg.At.Y) = (1, 0);
    }

    public void AdvanceFall(float dt)
    {
        _fall = Mathf.Min(1, _fall + dt / FallTime);
        Pose();
    }

    public void BecomeWreck()
    {
        foreach (var mesh in _meshes.Where(IsInstanceValid)) mesh.SetInstanceShaderParameter(Burn, 1f);
    }
}
