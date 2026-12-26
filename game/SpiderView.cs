using System.Collections.Generic;
using System.Linq;
using Godot;

namespace IronGambit;

/// <summary>Aranha de seis pernas. Cada pé fica cravado no chão até o corpo se afastar; aí a perna dá um passo.</summary>
public partial class SpiderView : Node3D, IHeavyView
{
    private const float Pivot = 1.3f; // altura em volta da qual o corpo balança
    private const float ClawLean = -0.07f;
    private static readonly StringName Burn = "burn";
    // Metade direita; a esquerda é espelhada.
    public static readonly Vector3[] Hips = [new(0.6f, 1.27f, -0.72f), new(0.68f, 1.27f, 0.15f), new(0.62f, 1.27f, 1.0f)];
    private static readonly Vector3[] RestFeet = [new(1.55f, 0, -2.2f), new(2.5f, 0, 0.1f), new(1.75f, 0, 2.35f)];

    private sealed class Leg
    {
        public required Vector3 Hip, Rest;
        public required int Group; // as pernas andam em dois trios alternados
        public required MeshInstance3D Coxa, Thigh, Shin, Claw;
        public Vector3 Foot, From;
        public float Step = 1; // 1 = no chão
    }

    private readonly Material _material;
    private readonly List<MeshInstance3D> _parts = [];
    private readonly Node3D _body = new();
    private readonly MeshInstance3D _head;
    private readonly MeshInstance3D[] _guns;
    private readonly OmniLight3D _glow;
    private readonly Leg[] _legs;
    private readonly List<Vector3> _footfalls = [];
    private Vector3 _velocity;
    private float _heading, _aim, _recoil, _time, _fall;
    private int _nextGun, _nextGroup;

    public float CenterHeight => 1.6f;
    public float StepWeight => 0.3f;
    public IEnumerable<Vector3> Footfalls => _footfalls;
    public float FallTime => 0.9f;

    public SpiderView(TeamLook look, Vector3 position, Vector3 facing)
    {
        _material = look.Spider;
        AddChild(_body);
        Part(_body, SpiderModel.Body);
        _head = Part(_body, SpiderModel.Head);
        _guns = [.. Enumerable.Range(0, 2).Select(_ => Part(_head, SpiderModel.Gun))];
        // O olho ilumina o próprio rosto e o chão à frente.
        _head.AddChild(_glow = new OmniLight3D
        {
            Position = SpiderModel.Eye - SpiderModel.Neck + new Vector3(0, -0.05f, -0.3f), LightColor = look.Color, OmniRange = 2.6f,
        });
        _legs = [.. Enumerable.Range(0, 6).Select(CreateLeg)];

        Position = position;
        _heading = _aim = Motion.Yaw(facing);
        _time = GD.Randf() * 10; // cada uma respira em um momento diferente
        foreach (var leg in _legs) leg.Foot = leg.From = RestOf(leg);
        Pose();
    }

    private Leg CreateLeg(int i)
    {
        int row = i / 2, side = i % 2 == 0 ? 1 : -1;
        var mirror = new Vector3(side, 1, 1);
        return new Leg
        {
            Hip = Hips[row] * mirror, Rest = RestFeet[row] * mirror, Group = (row + i) % 2,
            Coxa = Part(this, SpiderModel.CoxaMesh), Thigh = Part(this, SpiderModel.ThighMesh),
            Shin = Part(this, SpiderModel.ShinMesh), Claw = Part(this, SpiderModel.ClawMesh),
        };
    }

    private MeshInstance3D Part(Node parent, Mesh mesh)
    {
        var part = new MeshInstance3D { Mesh = mesh, MaterialOverride = _material };
        parent.AddChild(part);
        _parts.Add(part);
        return part;
    }

    /// <summary>Lugar no mundo onde o pé descansa com o corpo na posição atual.</summary>
    private Vector3 RestOf(Leg leg) => Position + leg.Rest.Rotated(Vector3.Up, _heading);

    public void Animate(Vector3 position, Vector3 velocity, Vector3 facing, float dt)
    {
        Position = position;
        _velocity = _velocity.Lerp(velocity, Motion.Smooth(10, dt));
        _aim = Mathf.LerpAngle(_aim, Motion.Yaw(facing), Motion.Smooth(9, dt));
        _heading = Mathf.LerpAngle(_heading, _aim, Motion.Smooth(3, dt));
        _recoil *= 1 - Motion.Smooth(12, dt);
        _time += dt;
        Walk(dt);
        Pose();
    }

    private void Walk(float dt)
    {
        _footfalls.Clear();
        float speed = _velocity.Length();
        float stepTime = Mathf.Clamp(0.7f / Mathf.Max(speed, 0.01f), 0.14f, 0.26f);

        // Um trio só sai do chão quando o outro está apoiado.
        if (_legs.All(l => l.Step >= 1))
        {
            float limit = speed > 0.3f ? 0.3f : 0.12f;
            bool Late(int group) => _legs.Any(l => l.Group == group && l.Foot.DistanceTo(RestOf(l)) > limit);
            int group = Late(_nextGroup) ? _nextGroup : Late(1 - _nextGroup) ? 1 - _nextGroup : -1;
            if (group >= 0)
            {
                _nextGroup = 1 - group;
                foreach (var leg in _legs.Where(l => l.Group == group)) (leg.From, leg.Step) = (leg.Foot, 0);
            }
        }
        foreach (var leg in _legs.Where(l => l.Step < 1))
        {
            leg.Step = Mathf.Min(1, leg.Step + dt / stepTime);
            // Pisa adiante do descanso, para o corpo passar por cima do pé enquanto ele está cravado.
            Vector3 target = RestOf(leg) + _velocity * ((1 - leg.Step) * stepTime + stepTime * 0.6f);
            float t = Mathf.SmoothStep(0, 1, leg.Step);
            leg.Foot = leg.From.Lerp(target, t) + Vector3.Up * (Mathf.Sin(leg.Step * Mathf.Pi) * 0.42f);
            if (leg.Step < 1) continue;
            leg.Foot.Y = 0;
            if (speed > 0.3f) _footfalls.Add(leg.Foot);
        }
    }

    private void Pose()
    {
        float speed = Mathf.Min(1, _velocity.Length() / 2);
        float swing = _legs.Max(l => l.Step < 1 ? Mathf.Sin(l.Step * Mathf.Pi) : 0);
        float drop = _fall * _fall; // cai acelerando
        float height = Mathf.Sin(_time * 1.7f) * 0.025f * (1 - speed) - swing * 0.05f - drop * 0.82f;
        var turn = new Basis(Vector3.Up, _heading);
        var tilt = Basis.FromEuler(new Vector3(_recoil * 0.05f - speed * 0.05f + drop * 0.1f, 0, Mathf.Sin(_time * 1.1f) * 0.012f + drop * 0.16f));
        _body.Transform = new Transform3D(turn * tilt, turn * new Vector3(0, 0, _recoil * 0.1f) + Vector3.Up * (Pivot + height))
            * new Transform3D(Basis.Identity, Vector3.Down * Pivot);
        float look = Mathf.Clamp(Mathf.Wrap(_aim - _heading, -Mathf.Pi, Mathf.Pi), -0.45f, 0.45f);
        _head.Transform = new Transform3D(Basis.FromEuler(new Vector3(-drop * 0.3f, look, 0)), SpiderModel.Neck);
        // Só o canhão que atirou por último recua.
        for (int i = 0; i < 2; i++)
            _guns[i].Position = SpiderModel.GunRoot(i) - SpiderModel.Neck + Vector3.Back * (i == _nextGun ? 0 : _recoil * 0.12f);
        _glow.LightEnergy = (1.1f + Mathf.Sin(_time * 2.3f) * 0.12f + _recoil) * (1 - drop);
        foreach (var leg in _legs) PoseLeg(leg, drop);
    }

    /// <summary>Dobra a perna para ligar o quadril ao pé, com o joelho para cima.</summary>
    private void PoseLeg(Leg leg, float drop)
    {
        Vector3 hip = _body.Transform * leg.Hip;
        Vector3 foot = leg.Foot - Position;
        foot += (leg.Rest * new Vector3(0.22f, 0, 0.12f)).Rotated(Vector3.Up, _heading) * drop;
        Vector3 outward = ((foot - hip) with { Y = 0 }).Normalized();
        Vector3 root = hip + outward * SpiderModel.Coxa;
        Vector3 reach = foot - root;
        var ankle = new Vector2(reach.Dot(outward) - SpiderModel.Claw * Mathf.Sin(ClawLean), reach.Y + SpiderModel.Claw * Mathf.Cos(ClawLean));

        const float thigh = SpiderModel.Thigh, length = SpiderModel.Shin;
        float distance = Mathf.Clamp(ankle.Length(), length - thigh + 0.01f, length + thigh - 0.01f);
        ankle = ankle.Normalized() * distance;
        float open = Mathf.Acos((thigh * thigh + distance * distance - length * length) / (2 * thigh * distance));
        float thighAngle = ankle.Angle() + open;
        Vector2 knee = Vector2.FromAngle(thighAngle) * thigh;
        float shinAngle = (ankle - knee).Angle();

        leg.Coxa.Transform = Segment(Vector2.Left * SpiderModel.Coxa, 0);
        leg.Thigh.Transform = Segment(Vector2.Zero, thighAngle);
        leg.Shin.Transform = Segment(knee, shinAngle);
        leg.Claw.Transform = Segment(ankle, ClawLean - Mathf.Pi / 2);

        Transform3D Segment(Vector2 at, float angle)
        {
            var (sin, cos) = (Mathf.Sin(angle), Mathf.Cos(angle));
            Vector3 x = outward * cos + Vector3.Up * sin, y = Vector3.Up * cos - outward * sin;
            return new Transform3D(new Basis(x, y, x.Cross(y)), root + outward * at.X + Vector3.Up * at.Y);
        }
    }

    /// <summary>Os dois canhões do focinho atiram em rodízio.</summary>
    public Vector3 Fire()
    {
        Vector3 muzzle = SpiderModel.GunRoot(_nextGun) + SpiderModel.Muzzle - SpiderModel.Neck;
        _nextGun = 1 - _nextGun;
        _recoil = 1;
        return Transform * _body.Transform * _head.Transform * muzzle;
    }

    public void StartFall()
    {
        foreach (var leg in _legs) (leg.Step, leg.Foot.Y) = (1, 0);
    }

    public void AdvanceFall(float dt)
    {
        _fall = Mathf.Min(1, _fall + dt / FallTime);
        Pose();
    }

    public void BecomeWreck()
    {
        _glow.Hide();
        foreach (var part in _parts) part.SetInstanceShaderParameter(Burn, 1f);
    }
}
