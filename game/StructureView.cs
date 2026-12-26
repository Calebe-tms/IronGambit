using System.Collections.Generic;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>Construção no campo: sobe enquanto é montada, mira com a torre e desaba ao ser destruída.</summary>
public partial class StructureView : Node3D, IHeavyView
{
    private readonly Unit _unit;
    private readonly StructureModels.Model _model;
    private readonly Node3D _rise = new(), _turret = new();
    private readonly List<MeshInstance3D> _parts = [];
    private float _aim, _recoil, _fall;
    private int _nextMuzzle;

    public float CenterHeight => _model.Height * 0.45f;
    public IEnumerable<Vector3> Footfalls => [];
    public float FallTime => 0.8f;

    public StructureView(TeamLook look, Unit unit)
    {
        _unit = unit;
        _model = StructureModels.Get(unit.Structure!);
        Position = BattleView.Ground(unit.Pos);
        float yaw = Motion.Yaw(BattleView.Ground(unit.Facing));
        AddChild(_rise);
        Part(_rise, _model.Body, look.Structure).Rotation = new Vector3(0, yaw, 0);
        foreach (var (mesh, material) in _model.Masonry)
        {
            var part = Part(_rise, mesh, material);
            part.SetMeta("masonry", true);
            part.Rotation = new Vector3(0, yaw, 0);
        }
        if (_model.Turret != null)
        {
            _rise.AddChild(_turret);
            _turret.Position = _model.Mount.Rotated(Vector3.Up, yaw);
            Part(_turret, _model.Turret, look.Structure);
        }
        _aim = yaw;
        _turret.Rotation = new Vector3(0, yaw, 0);
        Raise();
    }

    private MeshInstance3D Part(Node parent, Mesh mesh, Material material)
    {
        var part = new MeshInstance3D { Mesh = mesh, MaterialOverride = material };
        parent.AddChild(part);
        _parts.Add(part);
        return part;
    }

    private void Raise()
    {
        float total = _unit.Structure!.BuildSeconds * Battle.TicksPerSecond;
        float done = total <= 0 ? 1 : 1 - _unit.BuildLeft / total;
        _rise.Scale = new Vector3(1, Mathf.Lerp(0.12f, 1, done), 1);
    }

    public void Animate(Vector3 position, Vector3 velocity, Vector3 facing, float dt)
    {
        Raise();
        _aim = Mathf.LerpAngle(_aim, Motion.Yaw(facing), Motion.Smooth(8, dt));
        _recoil *= 1 - Motion.Smooth(10, dt);
        var basis = new Basis(Vector3.Up, _aim);
        _turret.Basis = basis;
        _turret.Position = _model.Mount.Rotated(Vector3.Up, _aim) * new Vector3(1, 1, 1) + basis.Z * _recoil * 0.15f;
    }

    public Vector3 Fire()
    {
        _recoil = 1;
        if (_model.Muzzles.Length == 0) return Position + Vector3.Up * CenterHeight;
        _nextMuzzle = (_nextMuzzle + 1) % _model.Muzzles.Length;
        return _turret.GlobalTransform * _model.Muzzles[_nextMuzzle];
    }

    public void StartFall() { }

    public void AdvanceFall(float dt)
    {
        _fall = Mathf.Min(1, _fall + dt / FallTime);
        _rise.Scale = new Vector3(1, 1 - _fall * _fall * 0.65f, 1);
        _rise.Rotation = new Vector3(_fall * 0.08f, 0, _fall * 0.12f);
    }

    public void BecomeWreck()
    {
        var charred = new StandardMaterial3D { AlbedoColor = new Color("1b1815"), Roughness = 1 };
        foreach (var part in _parts)
        {
            if (part.MaterialOverride is ShaderMaterial) part.SetInstanceShaderParameter("burn", 1f);
            if (part.HasMeta("masonry")) part.MaterialOverride = charred;
        }
    }
}
