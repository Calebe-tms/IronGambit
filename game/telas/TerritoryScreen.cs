using System;
using System.Linq;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>
/// O território: de dia, sem inimigos, o Corredor explora a partir da base.
/// Automação: [--mapa-aberto] [--revelar] [--colmeia=n] [--ordem=x,y] [--velocidade=n] [--view=giro,inclinação,distância,x,z]
/// </summary>
public partial class TerritoryScreen : Node3D
{
    private const float Pitch = 58, Near = 55;

    private readonly RtsCamera _camera = new();
    private readonly TeamLook[] _teams = [new(TestField.TeamColors[0]), new(TestField.TeamColors[1])];
    private Territory _land = null!;
    private FlatMap _ground = null!;
    private Explore _walk = null!;
    private BattleView _view = null!;
    private MeshInstance3D _heroRing = null!, _goal = null!;
    private Control _labels = null!;
    private TerritoryMap _full = null!;
    private float _speed = 1;
    private double _accumulator;
    private int _fog = -1;
    
    public override void _Ready()
    {
        _land = new Territory(FileAccess.GetFileAsString("res://data/territorio.json"));
        var walker = UnitDef.ParseAll(FileAccess.GetFileAsString("res://data/units.json"))["corredor"];
        // Cada visita sorteia onde fica o coração da colmeia.
        ulong seed = Automation.Argument("--colmeia=") is { } hive ? (ulong)Automation.Numbers(hive)[0]
            : Automation.Running ? 1 : (ulong)Time.GetTicksUsec();
        _walk = new Explore(walker, _land, seed);
        World.AddLighting(this);
        AddChild(_ground = FlatMap.Of(_land, _walk.Hive));
        AddChild(_camera);
        _camera.PanLimit = Vector2.One * 720;
        _camera.Hero = () => At(_walk.Hero.Pos);
        _camera.Home = ToBase;
        _camera.ToggleMap = ToggleMap;
        _camera.Ordered += point => Order(new Vec2(point.X, point.Z));
        var effects = new Effects(_camera);
        AddChild(effects);
        AddChild(_view = new BattleView(_walk, _teams, effects));
        AddChild(_heroRing = Ring(1.4f, Ui.Highlight));
        AddChild(_goal = Ring(0.9f, new Color("7dff9a")));
        _goal.Visible = false;
        BuildInterface();
        _camera.SetView(0, Pitch, Near, At(_walk.Hero.Pos));
        _camera.Follow();

        if (Automation.Argument("--velocidade=") is { } speed) _speed = Automation.Numbers(speed)[0];
        var args = OS.GetCmdlineUserArgs();
        if (args.Contains("--revelar")) _walk.RevealAll();
        if (Automation.Argument("--ordem=") is { } order)
        {
            float[] p = Automation.Numbers(order);
            Order(new Vec2(p[0], p[1]));
        }
        if (args.Contains("--mapa-aberto")) _full.Visible = true;
        if (Automation.Argument("--view=") is { } view)
        {
            float[] v = Automation.Numbers(view);
            _camera.SetView(v[0], v[1], v[2], new Vector3(v[3], 0, v[4]));
        }
    }

    /// <summary>Anel no chão, desenhado por cima de tudo: atrás de uma rocha ainda se vê onde o herói está.</summary>
    private static MeshInstance3D Ring(float radius, Color color) => new()
    {
        Mesh = new TorusMesh { InnerRadius = radius - 0.15f, OuterRadius = radius },
        MaterialOverride = new StandardMaterial3D { AlbedoColor = color, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, NoDepthTest = true, RenderPriority = 10 },
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
    };

    private static Vector3 At(Vec2 p, float lift = 0) => new(p.X, lift, p.Y);

    private void Order(Vec2 point) => _goal.Position = At(_walk.MoveTo(point), 0.2f);

    private void Look(Vec2 point) => _camera.FocusOn(At(point));
    private void ToBase() => Look(_land.Base);
    private void ToggleMap() => _full.Visible = !_full.Visible;

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Keycode: Key.Escape }) _full.Visible = false;
    }

    public override void _Process(double delta)
    {
        float dt = (float)Math.Min(delta, 0.25) * _speed;
        _accumulator = Math.Min(_accumulator + dt, 0.5);
        while (_accumulator >= Battle.Dt)
        {
            _accumulator -= Battle.Dt;
            _walk.Step();
            _view.Sync();
        }
        _view.Draw((float)(_accumulator / Battle.Dt), dt);
        if (_fog != _walk.FogRevision)
        {
            _fog = _walk.FogRevision;
            _ground.SetFog(_walk.Fog);
        }
        var hero = At(_walk.Hero.Pos);
        _heroRing.Position = hero + Vector3.Up * 0.2f;
        // De longe os anéis crescem para continuar visíveis.
        float size = Mathf.Max(1, _camera.Position.DistanceTo(hero) / 70);
        _heroRing.Scale = _goal.Scale = new Vector3(size, 1, size);
        _goal.Visible = _walk.Walking;
        _labels.QueueRedraw();
    }

    private void BuildInterface()
    {
        var layer = new CanvasLayer();
        AddChild(layer);
        _labels = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        _labels.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _labels.Draw += DrawNames;
        layer.AddChild(_labels);

        var side = Ui.Column(8);
        side.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        side.GrowHorizontal = Control.GrowDirection.Begin;
        side.OffsetTop = LabApp.BarHeight + 20;
        side.OffsetRight = -20;
        layer.AddChild(side);
        var small = NewMap(false);
        small.CustomMinimumSize = new Vector2(300, 300);
        side.AddChild(small);
        side.AddChild(Ui.Push("Mapa grande [M]", ToggleMap));
        side.AddChild(Ui.Push("Ver a base [B]", ToBase));
        side.AddChild(Ui.Push("Seguir o Corredor [espaço]", _camera.Follow));
        side.AddChild(Ui.Push("Norte para cima [N]", _camera.FaceNorth));
        side.AddChild(Ui.Text(_camera.Help, 15));

        _full = NewMap(true);
        _full.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _full.OffsetTop = 90;
        (_full.OffsetLeft, _full.OffsetRight, _full.OffsetBottom) = (60, -340, -30);
        _full.Visible = false;
        layer.AddChild(_full);
    }

    private TerritoryMap NewMap(bool names)
    {
        var map = new TerritoryMap(_land, _walk) { Names = names, CameraAt = () => new Vector2(_camera.Focus.X, _camera.Focus.Z) };
        map.Look += Look;
        map.Order += Order;
        return map;
    }

    private void DrawNames()
    {
        if (_full.Visible) return;
        var font = ThemeDB.FallbackFont;
        foreach (var (name, at) in _land.Places.Select(p => (p.Name, Territory.LandmarkAt(p))).Append(("Base", _land.Base)))
        {
            var on3d = At(at, 1);
            if (_walk.SeenAt(at) == Explore.Unseen || _camera.IsPositionBehind(on3d) || _camera.Position.DistanceTo(on3d) > 320) continue;
            var on = _camera.UnprojectPosition(on3d) - new Vector2(100, 0);
            _labels.DrawStringOutline(font, on, name, HorizontalAlignment.Center, 200, 20, 8, new Color(0, 0, 0, 0.85f));
            _labels.DrawString(font, on, name, HorizontalAlignment.Center, 200, 20, Colors.White);
        }
    }
}
