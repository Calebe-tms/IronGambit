using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>Posicionamento das construções: a sombra no chão e o alcance.</summary>
public partial class BuildCursor : Node3D
{
    public const string Sell = "sell";
    private static readonly Color Allowed = new(0.35f, 1, 0.55f, 0.4f), Denied = new(1, 0.25f, 0.2f, 0.45f);

    private readonly TeamLook _look;
    private readonly Dictionary<string, StructureDef> _defs;
    private readonly StandardMaterial3D _ghostPaint = Flat(Allowed), _rangePaint = Flat(new Color(1, 1, 1, 0.55f));
    private readonly MeshInstance3D _ghost = new(), _turret = new(), _footprint = new(), _range = new();
    private readonly TorusMesh _rangeMesh = new() { Rings = 96, RingSegments = 4 };
    private IBuildSite _siege = null!;
    private StructureDef? _def;
    private string? _picked;
    private Vec2 _lastDrag;

    public event Action<Order>? Ordered;
    /// <summary>O que está escolhido e, com o mouse no campo, por que não dá para construir ali.</summary>
    public event Action<string?, string>? PickedChanged;

    /// <summary>Aviso para quando o lugar fica fora de onde se pode construir.</summary>
    public string OutOfZoneMessage { get; init; } = "Longe demais";
    public bool Picking => _picked != null;

    public BuildCursor(TeamLook look, IEnumerable<StructureDef> defs)
    {
        _look = look;
        _defs = defs.ToDictionary(d => d.Id);
        foreach (var node in (MeshInstance3D[])[_ghost, _turret, _footprint, _range])
        {
            node.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            node.Visible = false;
            AddChild(node);
        }
        _ghost.MaterialOverride = _turret.MaterialOverride = _footprint.MaterialOverride = _ghostPaint;
        _range.MaterialOverride = _rangePaint;
        _range.Mesh = _rangeMesh;

    }

    private static StandardMaterial3D Flat(Color color) => new()
    {
        AlbedoColor = color, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
    };

    public void Reset(IBuildSite siege)
    {
        _siege = siege;
        Pick(null);
    }

    public void Pick(string? id)
    {
        _picked = id == _picked ? null : id;
        _def = _picked != null && _defs.TryGetValue(_picked, out var def) ? def : null;
        _ghost.Visible = _turret.Visible = _footprint.Visible = _range.Visible = false;
        if (_def != null)
        {
            var model = StructureModels.Get(_def);
            _ghost.Mesh = model.Body;
            _turret.Mesh = model.Turret;
            _ghost.Scale = _turret.Scale = Vector3.One * model.Scale;
            _footprint.Mesh = new PlaneMesh { Size = new Vector2(_def.SizeX, _def.SizeY) };
            if (_def.Armed) (_rangeMesh.InnerRadius, _rangeMesh.OuterRadius) = (_def.Range + _def.Body.Radius - 0.12f, _def.Range + _def.Body.Radius);
        }
        PickedChanged?.Invoke(_picked, "");
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (_picked == null) return;
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click) Use(click.Position);
        // Só as muralhas se desenham arrastando.
        else if (_def?.Kind == StructureKind.Wall && e is InputEventMouseMotion motion && (motion.ButtonMask & MouseButtonMask.Left) != 0
            && GroundAt(motion.Position) is { } at && Building.Snap(_def, at) != _lastDrag)
            Use(motion.Position);
    }

    private void Use(Vector2 mouse)
    {
        if (_siege.Finished || GroundAt(mouse) is not { } at) return;
        if (_picked == Sell)
        {
            Ordered?.Invoke(new Order(0, OrderKind.Sell, "", at));
            return;
        }
        _lastDrag = Building.Snap(_def!, at);
        Ordered?.Invoke(new Order(0, OrderKind.Build, _def!.Id, _lastDrag));
    }

    public override void _Process(double delta)
    {
        if (_picked == null) return;
        bool visible = GetViewport().GuiGetHoveredControl() == null;
        Vec2? mouse = visible ? GroundAt(GetViewport().GetMousePosition()) : null;
        _ghost.Visible = _turret.Visible = _footprint.Visible = _range.Visible = false;
        if (mouse is not { } at) return;
        if (_def == null)
        {
            PointAtSale(at);
            return;
        }

        Vec2 pos = Building.Snap(_def, at);
        var check = _siege.CanBuild(0, _def, pos);
        var model = StructureModels.Get(_def);
        float yaw = Motion.Yaw(Vector3.Right);
        Vector3 ground = BattleView.Ground(pos);
        _ghost.Visible = _footprint.Visible = true;
        _ghost.Position = ground;
        _ghost.Rotation = _turret.Rotation = new Vector3(0, yaw, 0);
        _turret.Visible = model.Turret != null;
        _turret.Position = ground + model.Mount.Rotated(Vector3.Up, yaw) * model.Scale;
        _footprint.Position = ground + Vector3.Up * 0.07f;
        _range.Visible = _def.Armed;
        _range.Position = ground + Vector3.Up * 0.1f;
        _ghostPaint.AlbedoColor = check == BuildCheck.Ok ? Allowed : Denied;
        PickedChanged?.Invoke(_picked, check switch
        {
            BuildCheck.NoMoney => "Metal insuficiente",
            BuildCheck.OutOfZone => OutOfZoneMessage,
            BuildCheck.Occupied => "Lugar ocupado",
            BuildCheck.Limit => $"Máximo de {_def.Limit}",
            BuildCheck.BlocksPath => "Fecharia a saída das suas tropas",
            _ => "",
        });
    }

    private void PointAtSale(Vec2 at)
    {
        if (_siege.StructureAt(at) is not { Team: 0, Structure: { Kind: not StructureKind.Core } def } unit)
        {
            PickedChanged?.Invoke(_picked, "Clique em uma construção sua");
            return;
        }
        _footprint.Visible = true;
        _footprint.Mesh = new PlaneMesh { Size = new Vector2(def.SizeX + 0.4f, def.SizeY + 0.4f) };
        _footprint.Position = BattleView.Ground(unit.Pos) + Vector3.Up * 0.12f;
        _ghostPaint.AlbedoColor = Denied;
        PickedChanged?.Invoke(_picked, $"Vender {def.Name}: +{(int)(def.Cost * Building.SellRefund * unit.Hp / unit.Def.MaxHp)} de metal");
    }

    private Vec2? GroundAt(Vector2 mouse)
    {
        var camera = GetViewport().GetCamera3D();
        return new Plane(Vector3.Up, 0).IntersectsRay(camera.ProjectRayOrigin(mouse), camera.ProjectRayNormal(mouse)) is { } hit
            ? new Vec2(hit.X, hit.Z) : null;
    }
}
