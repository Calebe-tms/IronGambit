using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>Exposição: um robô por vez no palco, para ver de todos os ângulos e em cada ação.</summary>
public partial class Showroom : Node3D
{
    private enum Act { Idle, Walk, Fire, Destroy }

    private const float WreckTime = 5; // tempo para ver a carcaça antes de o robô voltar
    private const float ShotReach = 14;
    private static readonly Color Background = new("20262f"), Accent = new("3f8cff");
    private static readonly Vector3 Facing = Vector3.Back;

    private readonly IReadOnlyList<UnitDef> _defs;
    private readonly TeamLook[] _teams = [.. Main.TeamColors.Select(c => new TeamLook(c))];
    private readonly OrbitCamera _camera = new();
    private readonly Effects _effects;
    private readonly ShaderMaterial _stage = new() { Shader = GD.Load<Shader>("res://game/stage.gdshader") };
    private readonly BoxMesh _tracerMesh = new() { Size = new Vector3(0.07f, 0.07f, 1.1f) };
    private readonly BoxMesh _shellMesh = new() { Size = new Vector3(0.22f, 0.22f, 0.9f) };
    private readonly List<(MeshInstance3D Node, float Speed)> _shots = [];
    private readonly CanvasLayer _layer = new();
    private readonly Label _name = Ui.Text("", 32);
    private readonly List<(ProgressBar Bar, Label Value, Func<UnitDef, float> Stat)> _stats = [];
    private readonly Dictionary<Act, Button> _acts = [];
    private readonly Button _autoTurn;

    // Quem anda desloca este nó para trás: o robô caminha de verdade sem sair do palco.
    private Node3D _carrier = new();
    private IUnitView _view = null!;
    private SwarmRenderer? _swarm;
    private UnitDef _def;
    private int _team;
    private Act _act;
    private float _time, _walked, _nextShot, _nextBurst;
    private bool _wrecked;

    public event Action<UnitDef>? SimulatePressed;

    public Showroom(IEnumerable<UnitDef> defs)
    {
        _defs = [.. defs];
        _def = _defs[^1];
        BuildStage();
        AddChild(_carrier);
        AddChild(_camera);
        AddChild(_effects = new Effects(_camera));
        AddChild(_layer);

        var root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _layer.AddChild(root);
        BuildRoster(root);
        BuildSheet(root);

        var views = Bar(root, Control.LayoutPreset.CenterTop, 104);
        foreach (var (name, yaw, pitch) in ((string, float, float)[])[("Frente", 0, 6), ("Lado", 90, 6), ("Verso", 180, 6), ("Cima", 0, 88)])
            views.AddChild(Ui.Push(name, () =>
            {
                StopTurning();
                _camera.LookFrom(yaw, pitch);
            }));
        views.AddChild(_autoTurn = Ui.Toggle("Giro automático", null, true, () => _camera.AutoTurn = _autoTurn!.ButtonPressed));
        _camera.Dragged += StopTurning;

        var acts = Bar(root, Control.LayoutPreset.CenterBottom, -28);
        var group = new ButtonGroup();
        foreach (var (act, name) in ((Act, string)[])[(Act.Idle, "Parado"), (Act.Walk, "Andar"), (Act.Fire, "Atirar"), (Act.Destroy, "Destruir")])
            acts.AddChild(_acts[act] = Ui.Toggle(name, group, act == Act.Idle, () => Play(act)));
        var help = Ui.Text("Arraste para girar   ·   Roda para aproximar   ·   Dois cliques para voltar");
        help.HorizontalAlignment = HorizontalAlignment.Center;
        help.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
        help.GrowHorizontal = Control.GrowDirection.Both;
        help.OffsetTop = help.OffsetBottom = -116;
        help.Modulate = new Color(1, 1, 1, 0.7f);
        root.AddChild(help);
        Choose(_def);
    }

    private void StopTurning()
    {
        _camera.AutoTurn = false;
        _autoTurn.SetPressedNoSignal(false);
    }

    private static HBoxContainer Bar(Control root, Control.LayoutPreset preset, float offset)
    {
        var bar = Ui.Row(10);
        bar.SetAnchorsPreset(preset);
        bar.GrowHorizontal = Control.GrowDirection.Both;
        if (offset < 0) bar.GrowVertical = Control.GrowDirection.Begin;
        bar.OffsetTop = bar.OffsetBottom = offset;
        root.AddChild(bar);
        bar.ChildEnteredTree += child => ((Control)child).CustomMinimumSize = new Vector2(110, 46);
        return bar;
    }

    private void BuildStage()
    {
        AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = Background,
                Sky = new Sky { SkyMaterial = new PanoramaSkyMaterial { Panorama = GD.Load<Texture2D>("res://assets/polyhaven/goegap_road.hdr") } },
                AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color("aebfd8"), AmbientLightEnergy = 0.45f,
                ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
                TonemapMode = Godot.Environment.ToneMapper.Aces, TonemapWhite = 6,
                GlowEnabled = true, GlowIntensity = 0.6f, GlowBloom = 0.02f, GlowHdrThreshold = 1.3f,
                SsaoEnabled = true, SsaoRadius = 0.8f, SsaoIntensity = 2,
            },
        });
        // Luz principal, preenchimento frio e contraluz que recorta a silhueta.
        AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-48, 40, 0), LightColor = new Color("fff1de"), LightEnergy = 1.5f,
            ShadowEnabled = true, DirectionalShadowMaxDistance = 40, LightAngularDistance = 1.5f,
        });
        AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-15, -60, 0), LightColor = new Color("9dbdff"), LightEnergy = 0.5f });
        AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-30, 190, 0), LightColor = new Color("cfe0ff"), LightEnergy = 1.1f });
        _stage.SetShaderParameter("background", Background);
        _stage.SetShaderParameter("accent", Accent);
        AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(80, 80) }, MaterialOverride = _stage });
    }

    private void BuildRoster(Control root)
    {
        var (panel, list) = Ui.Panel(250);
        panel.Position = new Vector2(32, 104);
        root.AddChild(panel);
        list.AddChild(Ui.Text("Robôs"));
        var group = new ButtonGroup();
        foreach (var def in _defs)
            list.AddChild(Ui.Toggle(def.Name, group, def == _def, () => Choose(def)));
    }

    private void BuildSheet(Control root)
    {
        var (panel, sheet) = Ui.Panel(330);
        panel.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        panel.GrowHorizontal = Control.GrowDirection.Begin;
        panel.OffsetLeft = panel.OffsetRight = -32;
        panel.OffsetTop = 104;
        root.AddChild(panel);
        sheet.AddChild(_name);
        foreach (var (label, stat) in ((string, Func<UnitDef, float>)[])
            [("Vida", d => d.MaxHp), ("Dano por tiro", d => d.Damage), ("Dano por segundo", DamagePerSecond), ("Alcance", d => d.Range), ("Velocidade", d => d.Speed)])
        {
            var row = Ui.Row();
            var title = Ui.Text(label);
            title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            var value = Ui.Text("");
            row.AddChild(title);
            row.AddChild(value);
            sheet.AddChild(row);
            // A barra cheia é o maior valor entre todos os robôs.
            var bar = new ProgressBar { MaxValue = _defs.Max(stat), Step = 0, ShowPercentage = false, CustomMinimumSize = new Vector2(0, 10) };
            bar.AddThemeStyleboxOverride("fill", Ui.Box(Accent));
            sheet.AddChild(bar);
            _stats.Add((bar, value, stat));
        }
        sheet.AddChild(Ui.Text("Cor"));
        var teams = Ui.Row();
        var group = new ButtonGroup();
        for (int t = 0; t < _teams.Length; t++)
        {
            int team = t;
            var button = Ui.TeamToggle(Main.TeamNames[t], _teams[t].Color, group, t == 0, () =>
            {
                _team = team;
                Play(_act);
            });
            button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            teams.AddChild(button);
        }
        sheet.AddChild(teams);
        sheet.AddChild(new Control { CustomMinimumSize = new Vector2(0, 8) });
        sheet.AddChild(Ui.Primary("Simular batalha", () => SimulatePressed?.Invoke(_def)));
    }

    private static float DamagePerSecond(UnitDef d) => d.Damage * Battle.TicksPerSecond / d.CooldownTicks;

    private void Choose(UnitDef def)
    {
        _def = def;
        _name.Text = def.Name;
        foreach (var (bar, value, stat) in _stats)
        {
            bar.Value = stat(def);
            value.Text = stat(def).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');
        }
        Play(Act.Idle);
        float size = Mathf.Max(_view.CenterHeight, def.Radius * 1.9f);
        _camera.Fit(Vector3.Up * _view.CenterHeight * 0.85f, size * 3.9f);
        _stage.SetShaderParameter("radius", size * 1.25f);
    }

    /// <summary>Põe um robô novo no palco e começa a ação.</summary>
    private void Play(Act act)
    {
        (_act, _time, _walked, _nextShot, _nextBurst, _wrecked) = (act, 0, 0, 0.3f, 0, false);
        _acts[act].SetPressedNoSignal(true);
        _effects.Clear();
        foreach (var (node, _) in _shots) node.QueueFree();
        _shots.Clear();
        _carrier.QueueFree();
        AddChild(_carrier = new Node3D());
        _swarm = null;
        var look = _teams[_team];
        switch (_def.Id)
        {
            case "swarm":
                _carrier.AddChild(_swarm = new SwarmRenderer(look, 1));
                _view = _swarm.Add(Vector3.Zero, Facing);
                break;
            case "giant":
                var giant = new GiantView(look, Vector3.Zero, Facing);
                _carrier.AddChild(giant);
                _view = giant;
                break;
            case "bastion":
                var bastion = new BastionView(look, Vector3.Zero, Facing);
                _carrier.AddChild(bastion);
                _view = bastion;
                break;
            case "tarantula":
                var tarantula = new TarantulaView(look, Vector3.Zero, Facing);
                _carrier.AddChild(tarantula);
                _view = tarantula;
                break;
            case "spider":
                var spider = new SpiderView(look, Vector3.Zero, Facing);
                _carrier.AddChild(spider);
                _view = spider;
                break;
            default:
                throw new KeyNotFoundException($"Unidade sem modelo: {_def.Id}");
        }
        if (act == Act.Destroy && _view is IHeavyView heavy) heavy.StartFall();
    }

    public override void _Process(double delta)
    {
        float dt = Mathf.Min((float)delta, 0.1f);
        _time += dt;
        if (_act == Act.Destroy) Destroy(dt);
        else
        {
            float speed = _act == Act.Walk ? _def.Speed : 0;
            _walked += speed * dt;
            Vector3 position = Facing * _walked;
            _carrier.Position = -position;
            _view.Animate(position, Facing * speed, Facing, dt);
            // O gigante informa os passos no mundo; os outros, no próprio espaço em que andam.
            foreach (var foot in _view.Footfalls) _effects.FootDust(_view is GiantView ? foot : foot - position, _view.StepWeight * 0.4f);
            if (_swarm != null) _swarm.CustomAabb = new Aabb(position - Vector3.One * 3, Vector3.One * 6);
        }
        _stage.SetShaderParameter("walked", _walked);
        if (_act == Act.Fire && _time >= _nextShot) Shoot();
        _swarm?.Flush();
        MoveShots(dt);
    }

    private void Shoot()
    {
        _nextShot = _time + (float)_def.CooldownTicks / Battle.TicksPerSecond;
        bool heavy = _def.SplashRadius > 0;
        var look = _teams[_team];
        Vector3 muzzle = _view.Fire();
        var node = new MeshInstance3D
        {
            Mesh = heavy ? _shellMesh : _tracerMesh, MaterialOverride = heavy ? look.Shell : look.Tracer,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Position = muzzle, Basis = Basis.LookingAt(Facing),
        };
        AddChild(node);
        _shots.Add((node, _def.ProjectileSpeed));
        _effects.MuzzleFlash(muzzle, Facing, heavy ? new Color("ffa050") : look.Color.Lightened(0.3f), heavy);
    }

    private void MoveShots(float dt)
    {
        foreach (var (node, speed) in _shots) node.Position += Facing * speed * dt;
        foreach (var (node, _) in _shots.Where(s => s.Node.Position.Z > ShotReach)) node.QueueFree();
        _shots.RemoveAll(s => s.Node.Position.Z > ShotReach);
    }

    private void Destroy(float dt)
    {
        Color team = _teams[_team].Color;
        if (!_wrecked && _view is not IHeavyView)
        {
            _wrecked = true;
            _view.Hide();
            _effects.SmallDeath(Vector3.Zero, team);
        }
        else if (!_wrecked && _view is IHeavyView heavy)
        {
            heavy.AdvanceFall(dt);
            if (_time >= heavy.FallTime)
            {
                _wrecked = true;
                heavy.BecomeWreck();
                _effects.BigDeath(Vector3.Zero, team);
            }
            else if (_time >= _nextBurst)
            {
                _nextBurst += 0.22f;
                var offset = new Vector3((float)GD.RandRange(-1.2, 1.2), (float)GD.RandRange(-1.0, 1.4), (float)GD.RandRange(-1.2, 1.2));
                _effects.Rupture(Vector3.Up * heavy.CenterHeight + offset, team);
            }
        }
        float end = _view is IHeavyView fallen ? fallen.FallTime + WreckTime : 2.5f;
        if (_time >= end) Play(Act.Idle);
    }
}
