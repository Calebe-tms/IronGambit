using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>
/// Partida de teste no vale grande. O que acontece é decidido por <see cref="Match"/>; aqui se desenha e se dão ordens.
/// Automação: [--comecar] [--velocidade=n] [--ordem=x,y] [--view=giro,inclinação,distância,x,z]
/// </summary>
public partial class MatchScreen : Node3D
{
    private readonly RtsCamera _camera = new() { MaxDistance = 170, RightDragTurns = false };
    private readonly TeamLook[] _teams = [new(TestField.TeamColors[0]), new(TestField.TeamColors[1])];
    private Effects _effects = null!;
    private DesertMap _desert = null!;
    private MatchRules _rules = null!;
    private Match _match = null!;
    private BattleView _view = null!;
    private MapDef _ground = null!;
    private Node3D _marks = null!;
    private readonly Dictionary<Crate, Node3D> _crates = [];
    private MeshInstance3D _heroRing = null!, _goal = null!, _ghost = null!;
    private Build? _placing;
    private bool _started, _follow = true;
    private float _speed = 1;
    private double _accumulator;
    private ulong _seed = 1;

    private readonly Label _clock = Ui.Text("", 26), _status = Ui.Text("", 20), _notice = Ui.Text("", 24);
    private Control _overlay = null!, _map = null!;
    private PanelContainer _start = null!;
    private Label _startText = null!;
    private Button _startButton = null!;
    private readonly List<(Button Button, Func<bool> Enabled)> _actions = [];

    public override void _Ready()
    {
        var layout = DesertMap.LoadMap("vale");
        _ground = layout.Field();
        _rules = MatchRules.Parse(FileAccess.GetFileAsString("res://data/partida.json"));
        AddChild(_desert = new DesertMap(layout));
        AddChild(_camera);
        AddChild(_effects = new Effects(_camera));
        _camera.PanLimit = Vector2.One * layout.Radius;
        _camera.GroundHeight = _desert.HeightAt;
        BuildInterface();
        NewMatch();
        if (Automation.Argument("--velocidade=") is { } speed) _speed = _effects.Speed = Automation.Numbers(speed)[0];
        if (OS.GetCmdlineUserArgs().Contains("--comecar")) Start();
        if (Automation.Argument("--ordem=") is { } order)
        {
            float[] p = Automation.Numbers(order);
            _match.MoveTo(new Vec2(p[0], p[1]));
        }
        if (Automation.Argument("--view=") is { } view)
        {
            float[] v = Automation.Numbers(view);
            _follow = false;
            _camera.SetView(v[0], v[1], v[2], new Vector3(v[3], 0, v[4]));
        }
    }

    private void NewMatch()
    {
        _view?.QueueFree();
        _marks?.QueueFree();
        _crates.Clear();
        _effects.Clear();
        _match = new Match(_rules, _ground, _seed++);
        AddChild(_view = new BattleView(_match, _teams, _effects) { WreckSeconds = 30 });
        AddChild(_marks = new Node3D());
        _marks.AddChild(_heroRing = Ring(1.4f, Ui.Highlight));
        _marks.AddChild(_goal = Ring(0.7f, new Color("7dff9a")));
        _marks.AddChild(_ghost = new MeshInstance3D { Visible = false });
        _goal.Visible = false;
        _placing = null;
        _accumulator = 0;
        _follow = true;
        _camera.SetView(0, 55, 50, new Vector3(_match.Hero.Pos.X, 0, _match.Hero.Pos.Y));
    }

    private void Start()
    {
        _started = true;
        _start.Visible = false;
    }

    private static MeshInstance3D Ring(float radius, Color color) => new()
    {
        Mesh = new TorusMesh { InnerRadius = radius - 0.12f, OuterRadius = radius },
        MaterialOverride = new StandardMaterial3D { AlbedoColor = color, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
    };

    private static Vector3 At(Vec2 p, float y = 0) => new(p.X, y, p.Y);

    private Vec2? Pointed(Vector2 mouse) =>
        new Plane(Vector3.Up, 0).IntersectsRay(_camera.ProjectRayOrigin(mouse), _camera.ProjectRayNormal(mouse)) is { } hit ? new Vec2(hit.X, hit.Z) : null;

    private void Order(Vec2 point)
    {
        if (!_started || _match.HeroDown) return;
        _match.MoveTo(point);
        _goal.Position = At(point, 0.1f);
        _goal.Visible = true;
    }

    private void Choose(Build? build)
    {
        _placing = _placing == build ? null : build;
        _ghost.Visible = false;
        if (_placing is not { } b) return;
        float r = _match.Def(Match.IdOf(b)).Radius;
        _ghost.Mesh = new CylinderMesh { TopRadius = r, BottomRadius = r, Height = 0.3f };
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true } click && Pointed(click.Position) is { } point)
        {
            if (click.ButtonIndex == MouseButton.Right)
            {
                if (_placing != null) Choose(null);
                else Order(point);
            }
            else if (click.ButtonIndex == MouseButton.Left && _placing is { } build && _started)
            {
                // Uma por vez; com Shift, segue colocando.
                if (_match.Place(build, point) && !click.ShiftPressed) Choose(null);
            }
        }
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false } key) return;
        switch (key.Keycode)
        {
            case Key.Space: _follow = true; break;
            case Key.B: ViewBase(); break;
            case Key.F when _started:
                if (Pointed(GetViewport().GetMousePosition()) is { } at && _match.Grenade(at)) _effects.ShellHit(At(at, 0.5f));
                break;
            case Key.T when _started: _match.Return(); _follow = true; break;
            case Key.H when _started: _match.ToggleHold(); break;
            case Key.Escape: Choose(null); break;
        }
    }

    private void ViewBase()
    {
        _follow = false;
        _camera.FocusOn(Vector3.Zero);
    }

    public override void _Process(double delta)
    {
        float dt = (float)Math.Min(delta, 0.25);
        if (_started && !_match.Finished) _accumulator = Math.Min(_accumulator + dt * _speed, 0.5);
        while (_accumulator >= Battle.Dt)
        {
            _accumulator -= Battle.Dt;
            _match.Step();
            _view.Sync();
        }
        _view.Draw(_started && !_match.Finished ? (float)(_accumulator / Battle.Dt) : 1, dt * _speed);
        // Mexer na câmera solta ela do herói; espaço prende de novo.
        if (new[] { Key.W, Key.A, Key.S, Key.D, Key.Up, Key.Down, Key.Left, Key.Right }.Any(Input.IsPhysicalKeyPressed)) _follow = false;
        var hero = At(_match.Hero.Pos);
        if (_follow) _camera.FocusOn(hero);
        _heroRing.Position = hero + Vector3.Up * 0.1f;
        _heroRing.Scale = Vector3.One * (_match.HeroDown ? 1.6f + 0.2f * Mathf.Sin(Time.GetTicksMsec() * 0.008f) : 1);
        if (_goal.Visible && (hero - _goal.Position with { Y = 0 }).Length() < 1.5f) _goal.Visible = false;
        DrawCrates();
        DrawGhost();
        Report();
        _overlay.QueueRedraw();
        _map.QueueRedraw();
    }

    private void DrawCrates()
    {
        foreach (var crate in _match.Crates)
        {
            if (_crates.ContainsKey(crate)) continue;
            var node = new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(1.4f, 1.1f, 1.4f) }, Position = At(crate.Pos, 0.55f),
                MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("ffc23c"), Metallic = 0.5f, EmissionEnabled = true, Emission = new Color("ff9a1c"), EmissionEnergyMultiplier = 0.4f },
            };
            _marks.AddChild(node);
            _crates[crate] = node;
        }
        foreach (var (crate, node) in _crates.ToArray())
        {
            if (_match.Crates.Contains(crate)) continue;
            node.QueueFree();
            _crates.Remove(crate);
        }
    }

    private void DrawGhost()
    {
        _ghost.Visible = _placing != null && Pointed(GetViewport().GetMousePosition()) != null;
        if (!_ghost.Visible || _placing is not { } build) return;
        Vec2 at = Pointed(GetViewport().GetMousePosition())!.Value;
        _ghost.Position = At(at, 0.2f);
        bool ok = _match.CanPlace(build, at) && _match.Money >= _match.Cost(build);
        _ghost.MaterialOverride = new StandardMaterial3D
        {
            AlbedoColor = ok ? new Color(0.3f, 1, 0.4f, 0.55f) : new Color(1, 0.25f, 0.2f, 0.55f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };
    }

    private void Report()
    {
        var m = _match;
        int total = m.Rules.Waves.Length;
        _clock.Text = m.WavesSent >= total ? $"Última onda em curso ({total} de {total})"
            : $"Onda {m.WavesSent + 1} de {total} em {(int)m.WaveIn / 60}:{(int)m.WaveIn % 60:00}, vinda de: {(m.NextFrom is { } from ? m.NameOfNest(from) : "?")}";
        _clock.Modulate = m.WaveIn is > 0 and <= 30 ? new Color("ff7a5a") : Colors.White;
        _status.Text = $"Núcleo {Math.Max(0, m.Core.Hp):F0}/{m.Core.Def.MaxHp:F0}     Sucata {m.Money}     Carga {m.Carried.Sum()} ({m.Carried.Count})     "
            + $"Squad {m.SlotsUsed}/{m.Slots}     Herói {(m.HeroDown ? "CAÍDO" : $"{m.Hero.Hp:F0}")}     Ninhos {m.Nests.Count(n => n.Alive)}"
            + (m.Channel > 0 ? $"     Retornando em {m.Channel:F1} s" : "") + (m.Holding ? "     Squad parado" : "");
        _notice.Text = m.Tick - m.Notice.Tick < 5 * Battle.TicksPerSecond ? m.Notice.Text : "";
        foreach (var (button, enabled) in _actions) button.Disabled = !_started || m.Finished || !enabled();
        if (!m.Finished || _start.Visible) return;
        _start.Visible = true;
        _startText.Text = (m.Winner == 0 ? "VITÓRIA" : "DERROTA: o Núcleo caiu")
            + $"\n\nOndas enfrentadas: {m.WavesSent}\nNinhos destruídos: {m.Nests.Count(n => !n.Alive)}\nTempo: {m.Tick / Battle.TicksPerSecond / 60} min";
        _startButton.Text = "Jogar de novo";
    }

    private void BuildInterface()
    {
        var layer = new CanvasLayer();
        AddChild(layer);
        _overlay = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        _overlay.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _overlay.Draw += () => Bars.Draw(_overlay, _camera, _match);
        layer.AddChild(_overlay);

        foreach (var (label, top) in ((Label, float)[])[(_clock, 92), (_status, 130), (_notice, 170)])
        {
            label.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
            label.GrowHorizontal = Control.GrowDirection.Both;
            label.OffsetTop = top;
            label.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.85f));
            label.AddThemeConstantOverride("outline_size", 8);
            layer.AddChild(label);
        }

        var bar = Ui.Row(8);
        bar.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
        bar.GrowHorizontal = Control.GrowDirection.Both;
        bar.GrowVertical = Control.GrowDirection.Begin;
        bar.OffsetBottom = -20;
        layer.AddChild(bar);
        void Action(string text, Func<bool> enabled, Action action)
        {
            var button = Ui.Push(text, action);
            button.AddThemeFontSizeOverride("font_size", 16);
            button.CustomMinimumSize = new Vector2(126, 62);
            bar.AddChild(button);
            _actions.Add((button, enabled));
        }
        Action($"Guarda ({_Cost(r => r.GuardCost)})", () => _match.Money >= _rules.GuardCost, () => Choose(Build.Guard));
        Action($"Torre ({_Cost(r => r.TowerCost)})", () => _match.Money >= _rules.TowerCost, () => Choose(Build.Tower));
        Action($"Muralha ({_Cost(r => r.WallCost)})", () => _match.Money >= _rules.WallCost, () => Choose(Build.Wall));
        Action($"Consertar\nNúcleo ({_Cost(r => r.RepairCost)})", () => _match.Money >= _rules.RepairCost && _match.Core.Hp < _match.Core.Def.MaxHp, () => _match.Repair());
        Action($"Recrutar\nRifleman ({_Cost(r => r.RecruitRifleman)})", () => CanRecruit(_rules.RecruitRifleman), () => _match.Recruit("rifleman"));
        Action($"Recrutar\nMédico ({_Cost(r => r.RecruitMedic)})", () => CanRecruit(_rules.RecruitMedic), () => _match.Recruit("medic"));
        Action("Granada [F]\nno mouse", () => !_match.HeroDown && _match.GrenadeWait <= 0, () => { });
        Action("Voltar à\nbase [T]", () => !_match.HeroDown && !_match.AtBase, () => { _match.Return(); _follow = true; });
        Action("Segurar ou\nseguir [H]", () => true, () => _match.ToggleHold());
        Action("Chamar\nonda agora", () => _match.WavesSent < _rules.Waves.Length && _match.WaveIn > 5, () => _match.CallWave());

        var side = Ui.Column(8);
        side.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        side.GrowHorizontal = Control.GrowDirection.Begin;
        side.OffsetTop = 24;
        side.OffsetRight = -20;
        layer.AddChild(side);
        _map = new Control { CustomMinimumSize = new Vector2(280, 280) };
        _map.Draw += DrawMap;
        _map.GuiInput += MapInput;
        side.AddChild(_map);
        var speeds = new ButtonGroup();
        var row = Ui.Row(6);
        side.AddChild(row);
        foreach (var (text, speed) in ((string, float)[])[("II", 0), ("1x", 1), ("2x", 2), ("4x", 4)])
        {
            var button = Ui.Toggle(text, speeds, speed == 1, () => _speed = _effects.Speed = speed);
            button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            row.AddChild(button);
        }
        side.AddChild(Ui.Push("Ver a base [B]", ViewBase));
        side.AddChild(Ui.Push("Seguir o herói [espaço]", () => _follow = true));
        side.AddChild(Ui.Push("Recomeçar", () =>
        {
            _started = false;
            NewMatch();
            ShowStart();
        }));

        _start = Ui.Panel(560).Panel;
        var column = (VBoxContainer)_start.GetChild(0).GetChild(0);
        column.AddChild(_startText = Ui.Text("", 20));
        column.AddChild(_startButton = Ui.Primary("Começar", () =>
        {
            if (_match.Finished) NewMatch();
            Start();
        }));
        _start.SetAnchorsPreset(Control.LayoutPreset.Center);
        _start.GrowHorizontal = _start.GrowVertical = Control.GrowDirection.Both;
        layer.AddChild(_start);
        ShowStart();

        string _Cost(Func<MatchRules, int> pick) => pick(_rules).ToString();
        bool CanRecruit(int cost) => _match.AtBase && _match.SlotsUsed < _match.Slots && _match.Money >= cost;
    }

    private void ShowStart()
    {
        _start.Visible = true;
        _startButton.Text = "Começar";
        _startText.Text = "PARTIDA DE TESTE\n\n"
            + "Defenda o Núcleo (no centro) e destrua os três ninhos,\nou aguente as seis ondas.\n\n"
            + "Botão direito: mover o herói (o squad segue e atira sozinho)\n"
            + "F: granada onde está o mouse\n"
            + "T: voltar à base (5 s; dano interrompe; leva só 2 cargas)\n"
            + "H: squad segura a posição ou volta a seguir\n"
            + "Construir: clique no botão e depois no chão (Shift coloca várias)\n"
            + "Caixas amarelas: estoques. Traga até a base\n"
            + "Recrutar: herói na base e vaga livre (cada ninho dá uma)\n"
            + "Escudo dourado: atire por trás ou use a granada\n\n"
            + "Câmera: bordas ou WASD, roda, Q e E giram, espaço volta ao herói";
    }

    private void DrawMap()
    {
        float size = _map.Size.X, scale = size / 2 / _ground.Radius;
        Vector2 Spot(Vec2 p) => new Vector2(size / 2 + p.X * scale, size / 2 + p.Y * scale);
        _map.DrawCircle(Vector2.One * (size / 2), size / 2, new Color(0.16f, 0.1f, 0.06f, 0.9f));
        foreach (var o in _ground.Obstacles) _map.DrawCircle(Spot(o.Pos), o.Radius * scale, new Color(0.42f, 0.27f, 0.18f));
        foreach (var c in _match.Crates) _map.DrawRect(new Rect2(Spot(c.Pos) - Vector2.One * 2, Vector2.One * 4), Ui.Highlight);
        foreach (var u in _match.Units)
        {
            if (!u.Alive) continue;
            var color = TestField.TeamColors[u.Team].Lightened(0.3f);
            float r = u.Def.Id switch { "core" => 7, "nest" => 7, "hero" => 4.5f, "wall" => 1.5f, _ => 2.2f };
            _map.DrawCircle(Spot(u.Pos), r, u.Def.Id == "hero" ? Ui.Highlight : color);
        }
        if (_match.NextFrom is { } from && _match.WavesSent < _rules.Waves.Length)
        {
            Vec2 way = from.Pos * (1 / from.Pos.Length);
            _map.DrawLine(Spot(way * _rules.WaveSpawnDistance), Spot(way * 25), new Color("ff5a3a"), 3);
            _map.DrawCircle(Spot(way * 25), 5, new Color("ff5a3a"));
        }
        if (_match.HeroDown) _map.DrawArc(Spot(_match.Hero.Pos), 9, 0, Mathf.Tau, 24, Ui.Highlight, 2);
    }

    private void MapInput(InputEvent e)
    {
        if (e is not InputEventMouseButton { Pressed: true } click) return;
        float size = _map.Size.X, scale = size / 2 / _ground.Radius;
        var point = new Vec2((click.Position.X - size / 2) / scale, (click.Position.Y - size / 2) / scale);
        if (click.ButtonIndex == MouseButton.Right) Order(point);
        else if (click.ButtonIndex == MouseButton.Left)
        {
            _follow = false;
            _camera.FocusOn(At(point));
        }
        _map.AcceptEvent();
    }
}
