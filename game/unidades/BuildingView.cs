using System.Collections.Generic;
using Godot;

namespace IronGambit;

/// <summary>Construção de uma partida: mira com a torre e desaba ao ser destruída.</summary>
public partial class BuildingView : Node3D, IHeavyView
{
    private static readonly TeamLook Look = new(new Color("2f74e6"));
    private readonly StructureModels.Model _model;
    private readonly Node3D _rise = new(), _turret = new();
    private readonly List<MeshInstance3D> _parts = [];
    private float _aim, _fall;
    private int _muzzle;

    public float CenterHeight => _model.Height * 0.45f;
    public IEnumerable<Vector3> Footfalls => [];
    public float FallTime => 0.8f;

    public BuildingView(string id, Vector3 position)
    {
        _model = StructureModels.Get(id, id switch { "core" => 10, "nest" => 9, "tower" => 4, _ => 2.6f });
        Position = position;
        AddChild(_rise);
        _rise.Scale = Vector3.One * _model.Scale;
        Material paint = id == "nest" ? new StandardMaterial3D { AlbedoColor = new Color("5a2a5e"), Roughness = 0.7f, EmissionEnabled = true, Emission = new Color("3a8a20"), EmissionEnergyMultiplier = 0.25f } : Look.Structure;
        Part(_rise, _model.Body, paint);
        if (_model.Turret == null) return;
        _rise.AddChild(_turret);
        _turret.Position = _model.Mount;
        Part(_turret, _model.Turret, paint);
    }

    private void Part(Node parent, Mesh mesh, Material material)
    {
        var part = new MeshInstance3D { Mesh = mesh, MaterialOverride = material };
        parent.AddChild(part);
        _parts.Add(part);
    }

    public void Animate(Vector3 position, Vector3 velocity, Vector3 facing, float dt)
    {
        if (_model.Turret == null || _model.Muzzles.Length == 0) return;
        _aim = Mathf.LerpAngle(_aim, Motion.Yaw(facing), Motion.Smooth(8, dt));
        _turret.Basis = new Basis(Vector3.Up, _aim);
        _turret.Position = _model.Mount.Rotated(Vector3.Up, _aim);
    }

    public Vector3 Fire()
    {
        if (_model.Muzzles.Length == 0) return Position + Vector3.Up * CenterHeight;
        _muzzle = (_muzzle + 1) % _model.Muzzles.Length;
        return _turret.GlobalTransform * _model.Muzzles[_muzzle];
    }

    public void StartFall() { }

    public void AdvanceFall(float dt)
    {
        _fall = Mathf.Min(1, _fall + dt / FallTime);
        _rise.Scale = new Vector3(1, 1 - _fall * _fall * 0.65f, 1) * _model.Scale;
        _rise.Rotation = new Vector3(_fall * 0.08f, 0, _fall * 0.12f);
    }

    public void BecomeWreck()
    {
        foreach (var part in _parts)
        {
            part.SetInstanceShaderParameter("burn", 1f);
            if (part.MaterialOverride is StandardMaterial3D) part.MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("1c1416"), Roughness = 1 };
        }
    }
}
