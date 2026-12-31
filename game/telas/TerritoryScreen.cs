using System;
using System.Linq;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>
/// O território: de dia, sem inimigos, o herói explora a partir da base.
/// Automação: [--mapa-aberto] [--revelar] [--colmeia=n] [--ordem=x,y] [--velocidade=n] [--view=giro,inclinação,distância,x,z]
/// </summary>
public partial class TerritoryScreen : Node3D
{
    private const float Pitch = 58, Near = 55;

    private readonly RtsCamera _camera = new() { MaxDistance = 230, SpaceDrags = true };
    private readonly TeamLook[] _teams = [new(TestField.TeamColors[0]), new(TestField.TeamColors[1])];
    private Territory _land = null!;
    private SampleGround _ground = null!;
    private Explore _walk = null!;
    private BattleView _view = null!;
    private MeshInstance3D _heroRing = null!, _goal = null!;
    private Control _labels = null!;
    private TerritoryMap _full = null!;
    private bool _follow = true;
    private float _speed = 1;
    private double _accumulator;
    private int _fog = -1;
    private Vector2 _rightDown, _spaceDown;

    public override void _Ready()
    {
        _land = new Territory(FileAccess.GetFileAsString("res://data/territorio.json"));
        var rules = MatchRules.Parse(FileAccess.GetFileAsString("res://data/partida.json"));
        // Cada visita sorteia onde fica o coração da colmeia.
        ulong seed = Automation.Argument("--colmeia=") is { } hive ? (ulong)Automation.Numbers(hive)[0]
            : Automation.Running ? 1 : (ulong)Time.GetTicksUsec();
        _walk = new Explore(rules, _land, seed);
        FieldMap.BaseLight(this, new Aabb(new Vector3(_land.Base.X - 90, -4, _land.Base.Y - 90), new Vector3(180, 40, 180)));
        // Sem a névoa do ar: ela tingiria o que nunca foi visto e escureceria o mapa visto de longe.
        var air = GetChildren().OfType<WorldEnvironment>().First().Environment;
        (air.VolumetricFogEnabled, air.FogEnabled, air.BackgroundColor) = (false, false, new Color("060505"));
        air.TonemapExposure *= 0.82f;
        AddChild(_ground = new SampleGround(_land, _walk.Hive, _teams[0]));
        AddChild(_camera);
        _camera.PanLimit = Vector2.One * 720;
        _camera.GroundHeight = _ground.HeightAt;
        var effects = new Effects(_camera);
        AddChild(effects);
        AddChild(_view = new BattleView(_walk, _teams, effects));
        AddChild(_heroRing = Ring(1.4f, Ui.Highlight));
        AddChild(_goal = Ring(0.9f, new Color("7dff9a")));
        _goal.Visible = false;
        BuildInterface();
        _camera.SetView(0, Pitch, Near, At(_walk.Hero.Pos));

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
            _follow = false;
            _camera.SetView(v[0], v[1], v[2], new Vector3(v[3], 0, v[4]));
        }
    }

    // Poeira nos pés e tons fechados nas unidades, como na amostra.
    public override void _EnterTree() => RenderingServer.GlobalShaderParameterSet("cena_unida", 1f);
    public override void _ExitTree() => RenderingServer.GlobalShaderParameterSet("cena_unida", 0f);

    /// <summary>Anel no chão, desenhado por cima de tudo: atrás de uma rocha ainda se vê onde o herói está.</summary>
    private static MeshInstance3D Ring(float radius, Color color) => new()
    {
        Mesh = new TorusMesh { InnerRadius = radius - 0.15f, OuterRadius = radius },
        MaterialOverride = new StandardMaterial3D { AlbedoColor = color, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, NoDepthTest = true, RenderPriority = 10 },
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
    };

    private Vector3 At(Vec2 p, float lift = 0) => new(p.X, _ground.HeightAt(p.X, p.Y) + lift, p.Y);

    private void Order(Vec2 point) => _goal.Position = At(_walk.MoveTo(point), 0.2f);

    private void Look(Vec2 point, bool follow = false)
    {
        _follow = follow;
        _camera.FocusOn(new Vector3(point.X, 0, point.Y));
    }

    private void ToHero() => Look(_walk.Hero.Pos, true);
    private void ToBase() => Look(_land.Base);
    private void North() => _camera.TurnTo(0, Pitch);
    private void ToggleMap() => _full.Visible = !_full.Visible;

    public override void _UnhandledInput(InputEvent e)
    {
        // Botão direito: um clique manda andar; arrastando, a câmera gira.
        if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Right } click) return;
        if (click.Pressed) _rightDown = click.Position;
        else if (click.Position.DistanceTo(_rightDown) < 8 && _camera.GroundAt(click.Position) is { } hit) Order(new Vec2(hit.X, hit.Z));
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is not InputEventKey { Echo: false } key) return;
        // Espaço: um toque volta ao herói; segurado, arrasta o mapa.
        if (key.Keycode == Key.Space)
        {
            if (key.Pressed) _spaceDown = GetViewport().GetMousePosition();
            else if (GetViewport().GetMousePosition().DistanceTo(_spaceDown) < 8) ToHero();
            else _follow = false;
            return;
        }
        if (!key.Pressed) return;
        switch (key.Keycode)
        {
            case Key.B or Key.F1: ToBase(); break;
            case Key.N: North(); break;
            case Key.M or Key.Tab: ToggleMap(); break;
            case Key.Escape: _full.Visible = false; break;
        }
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
            foreach (var place in _land.Places)
                _ground.Landmarks[place.Id].Visible = _walk.SeenAt(place.At) != Explore.Unseen;
        }
        // Mexer na câmera solta ela do herói.
        if (new[] { Key.W, Key.A, Key.S, Key.D, Key.Up, Key.Down, Key.Left, Key.Right }.Any(Input.IsPhysicalKeyPressed)
            || Input.IsMouseButtonPressed(MouseButton.Middle)) _follow = false;
        var hero = At(_walk.Hero.Pos);
        if (_follow) _camera.FocusOn(new Vector3(hero.X, 0, hero.Z));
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
        side.OffsetTop = 24;
        side.OffsetRight = -20;
        layer.AddChild(side);
        var small = NewMap(false);
        small.CustomMinimumSize = new Vector2(300, 300);
        side.AddChild(small);
        side.AddChild(Ui.Push("Mapa grande [M]", ToggleMap));
        side.AddChild(Ui.Push("Ver a base [B]", ToBase));
        side.AddChild(Ui.Push("Seguir o herói [espaço]", ToHero));
        side.AddChild(Ui.Push("Norte para cima [N]", North));
        side.AddChild(Ui.Text("Botão direito: clique anda, arraste gira\nQ e E giram, roda aproxima\nWASD, bordas, botão do meio\nou espaço + mouse movem", 15));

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
        map.Look += point => Look(point);
        map.Order += Order;
        return map;
    }

    private void DrawNames()
    {
        if (_full.Visible) return;
        var font = ThemeDB.FallbackFont;
        foreach (var (name, at) in _land.Places.Select(p => (p.Name, Territory.LandmarkAt(p))).Append(("Base", _land.Base)))
        {
            var on3d = At(at, 10);
            if (_walk.SeenAt(at) == Explore.Unseen || _camera.IsPositionBehind(on3d) || _camera.Position.DistanceTo(on3d) > 320) continue;
            var on = _camera.UnprojectPosition(on3d) - new Vector2(100, 0);
            _labels.DrawStringOutline(font, on, name, HorizontalAlignment.Center, 200, 20, 8, new Color(0, 0, 0, 0.85f));
            _labels.DrawString(font, on, name, HorizontalAlignment.Center, 200, 20, Colors.White);
        }
    }
}
