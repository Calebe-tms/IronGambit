using System.Collections.Generic;
using Godot;
using IronGambit.Sim;
using static IronGambit.HullBuilder;

namespace IronGambit;

/// <summary>Carrinho coletor; a carga aparece na caçamba.</summary>
public partial class CollectorView : Node3D, IUnitView
{
    private readonly Unit _unit;
    private readonly MeshInstance3D _cargo;
    private float _heading;

    public float CenterHeight => 0.7f;
    public IEnumerable<Vector3> Footfalls => [];

    public CollectorView(TeamLook look, Unit unit)
    {
        _unit = unit;
        Position = BattleView.Ground(unit.Pos);
        var body = new HullBuilder();
        foreach (int side in (int[])[-1, 1])
            body.Hull(Paint.Metal, 0.08f, Box(side * 0.55f, 0.3f, 0, 0.18f, 0.3f, 0.75f));
        body.Hull(Paint.Armor, 0.08f, Box(0, 0.65f, 0, 0.45f, 0.2f, 0.7f));
        body.Hull(Paint.Accent, 0.08f, Box(0, 1.05f, -0.45f, 0.4f, 0.22f, 0.25f));
        body.Hull(Paint.Glow, 0.02f, Box(0, 1.1f, -0.72f, 0.25f, 0.06f, 0.03f));
        AddChild(new MeshInstance3D { Mesh = body.Build(), MaterialOverride = look.Structure });
        var load = new HullBuilder();
        load.Hull(Paint.Ember, 0.12f, Box(0, 1.05f, 0.25f, 0.35f, 0.22f, 0.4f));
        AddChild(_cargo = new MeshInstance3D { Mesh = load.Build(), MaterialOverride = look.Structure, Visible = false });
    }

    private static Vector3[] Box(float x, float y, float z, float halfX, float halfY, float halfZ)
    {
        var corners = new Vector3[8];
        for (int i = 0; i < 8; i++)
            corners[i] = new(x + ((i & 1) == 0 ? -halfX : halfX), y + ((i & 2) == 0 ? -halfY : halfY), z + ((i & 4) == 0 ? -halfZ : halfZ));
        return corners;
    }

    public void Animate(Vector3 position, Vector3 velocity, Vector3 facing, float dt)
    {
        Position = position;
        _heading = Mathf.LerpAngle(_heading, Motion.Yaw(velocity.LengthSquared() > 0.3f ? velocity : facing), Motion.Smooth(10, dt));
        Rotation = new Vector3(0, _heading, 0);
        _cargo.Visible = _unit.Cargo > 0;
    }

    public Vector3 Fire() => Position + Vector3.Up * CenterHeight;
}
