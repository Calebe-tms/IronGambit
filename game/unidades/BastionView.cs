using System.Collections.Generic;
using System.Linq;
using Godot;

namespace IronGambit;

/// <summary>
/// Andador de pernas invertidas (modelo de tools/blender/bastiao.py). Os pés ficam cravados no chão
/// e as pernas se dobram para alcançá-los; o tronco gira para mirar e os canhões atiram alternados.
/// </summary>
public partial class BastionView : Node3D, IHeavyView
{
    private const float Thigh = 1.05f, Shin = 1.15f, HipHeight = 2.18f, AnkleHeight = 0.55f;
    private static readonly StringName Burn = "burn";

    private sealed class Leg
    {
        public required float Side;
        public required Node3D Thigh, Shin, Foot;
        public Vector3 At, From;
        public float Yaw, FromYaw;
        public float Step = 1; // 1 = no chão
    }

    private readonly Node3D _pelvis, _torso;
    private readonly Node3D[] _guns;
    private readonly Vector3[] _gunRest;
    private readonly Vector3 _muzzle;
    private readonly float[] _recoil = new float[2];
    private readonly Leg[] _legs;
    private readonly List<MeshInstance3D> _meshes = [];
    private readonly List<Vector3> _footfalls = [];
    private Vector3 _velocity;
    private float _heading, _aim, _time, _fall;
    private int _nextGun;

    public float CenterHeight => 2.8f;
    public float StepWeight => 0.55f;
    public IEnumerable<Vector3> Footfalls => _footfalls;
    public float FallTime => 1.1f;

    public BastionView(TeamLook look, Vector3 position, Vector3 facing)
    {
        var model = GD.Load<PackedScene>("res://assets/personagens/bastiao/bastiao.glb").Instantiate<Node3D>();
        AddChild(model);
        foreach (var mesh in model.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>())
        {
            for (int s = 0; s < mesh.Mesh.GetSurfaceCount(); s++)
                mesh.SetSurfaceOverrideMaterial(s, look.Armor(mesh.Mesh.SurfaceGetMaterial(s).ResourceName));
            _meshes.Add(mesh);
        }
        Node3D Find(string name) => (Node3D)model.FindChild(name, true, false);
        _pelvis = Find("Pelvis");
        _torso = Find("Torso");
        _guns = [Find("Gun_L"), Find("Gun_R")];
        _gunRest = [.. _guns.Select(g => g.Position)];
        _muzzle = Find("Muzzle_L").Position;
        _legs = [.. new[] { ("L", -1f), ("R", 1f) }.Select(l => new Leg
        {
            Side = l.Item2, Thigh = Find($"Thigh_{l.Item1}"), Shin = Find($"Shin_{l.Item1}"), Foot = Find($"Foot_{l.Item1}"),
        })];

        Position = position;
        _heading = _aim = Motion.Yaw(facing);
        _time = GD.Randf() * 10;
        foreach (var leg in _legs)
        {
            leg.At = leg.From = RestOf(leg);
            leg.Yaw = leg.FromYaw = _heading;
        }
        Pose();
    }

    /// <summary>Lugar no mundo onde o pé descansa com o corpo na posição atual.</summary>
    private Vector3 RestOf(Leg leg) => Position + new Vector3(leg.Side * 0.82f, 0, 0.05f).Rotated(Vector3.Up, _heading);

    public void Animate(Vector3 position, Vector3 velocity, Vector3 facing, float dt)
    {
        Position = position;
        _velocity = _velocity.Lerp(velocity, Motion.Smooth(8, dt));
        bool walking = _velocity.Length() > 0.3f;
        _aim = Mathf.LerpAngle(_aim, Motion.Yaw(facing), Motion.Smooth(6, dt));
        _heading = Mathf.LerpAngle(_heading, walking ? Motion.Yaw(_velocity) : _aim, Motion.Smooth(2.5f, dt));
        for (int i = 0; i < 2; i++) _recoil[i] *= 1 - Motion.Smooth(9, dt);
        _time += dt;
        Walk(dt, walking);
        Pose();
    }

    /// <summary>Um pé sai do chão de cada vez: sempre o que ficou mais longe do descanso.</summary>
    private void Walk(float dt, bool walking)
    {
        _footfalls.Clear();
        float stepTime = Mathf.Clamp(0.95f / Mathf.Max(_velocity.Length(), 0.01f), 0.3f, 0.45f);
        if (_legs.All(l => l.Step >= 1))
        {
            float Late(Leg l) => l.At.DistanceTo(RestOf(l)) + Mathf.Abs(Mathf.AngleDifference(l.Yaw, _heading)) * 0.5f;
            var leg = _legs.MaxBy(Late)!;
            if (Late(leg) > (walking ? 0.2f : 0.12f)) (leg.From, leg.FromYaw, leg.Step) = (leg.At, leg.Yaw, 0);
        }
        foreach (var leg in _legs.Where(l => l.Step < 1))
        {
            leg.Step = Mathf.Min(1, leg.Step + dt / stepTime);
            // Pisa adiante do descanso, para o corpo passar por cima do pé cravado.
            Vector3 target = RestOf(leg) + _velocity * ((1 - leg.Step) * stepTime + stepTime * 0.5f);
            float t = Mathf.SmoothStep(0, 1, leg.Step);
            leg.At = leg.From.Lerp(target, t) + Vector3.Up * (Mathf.Sin(leg.Step * Mathf.Pi) * 0.45f);
            leg.Yaw = Mathf.LerpAngle(leg.FromYaw, _heading, t);
            if (leg.Step < 1) continue;
            leg.At.Y = 0;
            if (walking) _footfalls.Add(leg.At);
        }
    }

    private void Pose()
    {
        float speed = Mathf.Min(1, _velocity.Length() / 2);
        float swing = _legs.Max(l => l.Step < 1 ? Mathf.Sin(l.Step * Mathf.Pi) : 0);
        float drop = _fall * _fall; // cai acelerando
        float height = HipHeight + Mathf.Sin(_time * 1.6f) * 0.025f * (1 - speed) + swing * 0.09f - speed * 0.08f - drop * 1.15f;
        // O peso vai para o pé que está apoiado.
        float sway = _legs.Sum(l => l.Step < 1 ? -l.Side * Mathf.Sin(l.Step * Mathf.Pi) : 0);
        var turn = new Basis(Vector3.Up, _heading);
        _pelvis.Transform = new Transform3D(
            turn * Basis.FromEuler(new Vector3(-speed * 0.04f, 0, sway * 0.035f + drop * 0.25f)),
            Vector3.Up * height + turn.X * (sway * 0.09f));

        float look = Mathf.Wrap(_aim - _heading, -Mathf.Pi, Mathf.Pi);
        float kick = _recoil[0] + _recoil[1];
        _torso.Basis = Basis.FromEuler(new Vector3(kick * 0.03f - drop * 0.55f, look + (_recoil[0] - _recoil[1]) * 0.025f, drop * 0.2f));
        for (int i = 0; i < 2; i++)
            _guns[i].Position = _gunRest[i] + new Vector3(0, 0, _recoil[i] * 0.22f);
        foreach (var leg in _legs) PoseLeg(leg);
    }

    /// <summary>Liga o quadril ao tornozelo com o joelho para trás.</summary>
    private void PoseLeg(Leg leg)
    {
        Vector3 hip = _pelvis.Transform * new Vector3(leg.Side * 0.74f, -0.05f, 0);
        var footTurn = new Basis(Vector3.Up, leg.Yaw);
        Vector3 ankle = leg.At - Position + Vector3.Up * AnkleHeight + footTurn.Z * 0.1f;
        Vector3 reach = ankle - hip;
        float distance = Mathf.Clamp(reach.Length(), Shin - Thigh + 0.05f, Thigh + Shin - 0.02f);
        Vector3 direction = reach.Normalized();
        ankle = hip + direction * distance;

        var turn = new Basis(Vector3.Up, _heading);
        Vector3 back = (turn.Z - direction * turn.Z.Dot(direction)).Normalized();
        float open = Mathf.Acos(Mathf.Clamp((Thigh * Thigh + distance * distance - Shin * Shin) / (2 * Thigh * distance), -1, 1));
        Vector3 knee = hip + (direction * Mathf.Cos(open) + back * Mathf.Sin(open)) * Thigh;

        leg.Thigh.Transform = Segment(hip, knee);
        leg.Shin.Transform = Segment(knee, ankle);
        leg.Foot.Transform = new Transform3D(footTurn, ankle);

        // A peça aponta para -Y a partir da junta.
        Transform3D Segment(Vector3 from, Vector3 to)
        {
            Vector3 y = (from - to).Normalized();
            Vector3 x = (turn.X - y * turn.X.Dot(y)).Normalized();
            return new Transform3D(new Basis(x, y, x.Cross(y)), from);
        }
    }

    public Vector3 Fire()
    {
        int gun = _nextGun;
        _nextGun = 1 - _nextGun;
        _recoil[gun] = 1;
        return Transform * _pelvis.Transform * _torso.Transform * (_gunRest[gun] + _muzzle);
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
        foreach (var mesh in _meshes) mesh.SetInstanceShaderParameter(Burn, 1f);
    }
}
