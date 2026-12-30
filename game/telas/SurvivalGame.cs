using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>Modo Sobrevivência. Mostra a simulação e passa as ordens de construção.</summary>
public partial class SurvivalGame : Node3D
{
    private const int MaxRings = 40;

    private readonly TeamLook[] _teams = [new(Main.TeamColors[0]), new(Main.TeamColors[1])];
    private readonly SurvivalMap _valley;
    private readonly RtsCamera _camera;
    private readonly DesertMap _desert;

    public SurvivalGame()
    {
        _valley = DesertMap.LoadMap();
        _camera = new() { MaxDistance = 300, PanLimit = new Vector2(_valley.Radius, _valley.Radius) };
        _desert = new(_valley) { ShadowDistance = 300 };
    }
    private readonly Node3D _world = new();
    private readonly HashSet<int> _cleared = [];
    private readonly List<(Deposit Deposit, Node3D Node)> _deposits = [];
    private readonly MeshInstance3D[] _rings = new MeshInstance3D[MaxRings];
    private readonly MeshInstance3D[] _beacons = new MeshInstance3D[3];
    private Dictionary<string, UnitDef> _troops = [];
    private StructureDef[] _structures = [];
    private Effects _effects = null!;
    private SurvivalHud _hud = null!;
    private BuildCursor _cursor = null!;
    private Survival _game = null!;
    private BattleView? _view;
    private ulong _seed = 1;
    private double _accumulator;
    private float _speed = 1, _speedBeforePause = 1, _speedBeforeGuide = 1, _sinceEnd;

    // Além das opções de Automation: [--seed=N] [--demo] (base pronta) [--warp=segundos] [--view=giro,inclinação,distância,x,z] [--follow=unidade] (a câmera acompanha)

    public override void _Ready()
    {
        _troops = UnitDef.ParseAll(FileAccess.GetFileAsString("res://data/units.json"), FileAccess.GetFileAsString("res://data/civ_units.json"));
        _structures = StructureDef.ParseAll(FileAccess.GetFileAsString("res://data/survival.json"));
        _seed = Automation.Argument("--seed=") is { } seed ? ulong.Parse(seed) : Automation.Running ? 1 : (ulong)Time.GetTicksUsec();

        AddChild(_desert);
        _camera.GroundHeight = _desert.HeightAt;
        AddChild(_world);
        AddChild(_camera);
        AddChild(_effects = new Effects(_camera));
        Start();
        if (Automation.Argument("--view=") is { } view)
        {
            float[] v = Automation.Numbers(view);
            _camera.SetView(v[0], v[1], v[2], new Vector3(v[3], 0, v[4]));
        }
        if (Automation.Running)
            AddChild(new Automation(() => _game.Finished,
                () => $"vencedor={_game.Winner} ticks={_game.Tick} onda={_game.Wave} metal={_game.Metal} tropas={_game.Troops} hash={_game.StateHash():x16}"));
    }

    /// <summary>Uma partida nova no mesmo vale, com as jazidas em outros lugares.</summary>
    private void Start()
    {
        foreach (var child in _world.GetChildren()) child.QueueFree();
        _deposits.Clear();
        _desert.Restore();
        _cleared.Clear();
        _effects.Clear();
        _accumulator = 0;
        _sinceEnd = 0;
        _game = new Survival(_troops, _structures, _valley, _seed);
        var buildable = _structures.Where(s => s.Kind != StructureKind.Core).ToArray();

        AddDeposits();
        AddMarkers();
        _world.AddChild(_cursor = new BuildCursor(_teams[0], _structures)
        {
            OutOfZoneMessage = $"Construa a até {Survival.BuildReach:F0} m de outra construção sua",
        });
        _world.AddChild(_hud = new SurvivalHud(buildable, _camera, _game));
        _hud.Picked += _cursor.Pick;
        _hud.SpeedChosen += SetSpeed;
        _hud.GuideToggled += PauseForGuide;
        _hud.Restart += () => { _seed++; Callable.From(Start).CallDeferred(); };
        _cursor.PickedChanged += _hud.ShowPicked;
        _cursor.Ordered += order => _game.Issue(order);
        _cursor.Reset(_game);
        _world.AddChild(_view = new BattleView(_game, _teams, _effects, 500) { WreckSeconds = 14 });

        ClearSites();
        ShowHome();
        SetSpeed(1);
        if (OS.GetCmdlineUserArgs().Contains("--demo")) Demo();
        int warp = (int)(float.Parse(Automation.Argument("--warp=") ?? "0") * Battle.TicksPerSecond);
        for (int i = 0; i < warp && !_game.Finished; i++) Step();
    }

    private void Demo()
    {
        foreach (var (id, x, y) in ((string, float, float)[])[("generator", -22, 0), ("barracks", 22, 14), ("bunker", 22, -10), ("tower", -16, 24), ("depot", 8, 30), ("pylon", -8, -26), ("hive", -22, -14)])
        {
            _game.Issue(new Order(0, OrderKind.Build, id, _game.Core.Pos + new Vec2(x, y)));
            Step();
        }
    }

    private void ShowHome() => _camera.SetView(0, 46, 125, BattleView.Ground(_game.Core.Pos));

    /// <summary>As jazidas encolhem enquanto são gastas.</summary>
    private void AddDeposits()
    {
        foreach (var deposit in _game.Deposits)
        {
            var node = DesertMap.BuildDeposit(deposit);
            _desert.Clear(new Vector2(deposit.Pos.X, deposit.Pos.Y), Vector2.One * 3.5f);
            _world.AddChild(node);
            _deposits.Add((deposit, node));
        }
    }

    /// <summary>Alcance da rede (ao construir) e sinais de onde vem a próxima onda.</summary>
    private void AddMarkers()
    {
        var reach = Glow(new Color(0.35f, 0.8f, 1, 0.55f));
        for (int i = 0; i < MaxRings; i++)
            _world.AddChild(_rings[i] = new MeshInstance3D
            {
                Mesh = new TorusMesh { Rings = 96, RingSegments = 4 }, MaterialOverride = reach, Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        var warning = Glow(new Color(1, 0.2f, 0.15f, 0.35f));
        for (int i = 0; i < _beacons.Length; i++)
            _world.AddChild(_beacons[i] = new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 1.2f, BottomRadius = 3, Height = 40 }, MaterialOverride = warning, Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });

        static StandardMaterial3D Glow(Color color) => new()
        {
            AlbedoColor = color, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        };
    }

    private void UpdateMarkers()
    {
        int ring = 0;
        if (_cursor.Picking)
            foreach (var u in _game.Units)
            {
                if (ring >= MaxRings) break;
                if (u is not { Alive: true, Structure.PowerRadius: > 0 } || !_game.Powered(u)) continue;
                var mesh = (TorusMesh)_rings[ring].Mesh;
                float radius = u.Structure!.PowerRadius;
                if (!Mathf.IsEqualApprox(mesh.OuterRadius, radius)) (mesh.OuterRadius, mesh.InnerRadius) = (radius, radius - 0.25f);
                _rings[ring].Position = BattleView.Ground(u.Pos) + Vector3.Up * 0.15f;
                _rings[ring++].Visible = true;
            }
        for (; ring < MaxRings; ring++) _rings[ring].Visible = false;

        for (int i = 0; i < _beacons.Length; i++)
        {
            _beacons[i].Visible = _game.Wave < Survival.WaveCount && i < _game.NextEntries.Count;
            if (_beacons[i].Visible) _beacons[i].Position = BattleView.Ground(_game.NextEntries[i]) + Vector3.Up * 20;
        }
        foreach (var (deposit, node) in _deposits)
        {
            node.Visible = deposit.Left > 0;
            node.Scale = Vector3.One * (0.35f + 0.65f * deposit.Left / deposit.Total);
        }
    }

    private void Step()
    {
        _game.Step();
        ClearSites();
        _view!.Sync();
    }

    /// <summary>Onde se constrói, as plantas e as pedras soltas somem.</summary>
    private void ClearSites()
    {
        foreach (var u in _game.Units)
            if (u.Structure is { } s && _cleared.Add(u.Id)) _desert.Clear(new Vector2(u.Pos.X, u.Pos.Y), new Vector2(s.SizeX, s.SizeY) / 2 + Vector2.One * 0.6f);
    }

    public override void _Process(double delta)
    {
        // Limite evita que um travamento gere uma avalanche de passos.
        float realDt = (float)Mathf.Min(delta, 0.25), dt = realDt * _speed;
        _accumulator = Math.Min(_accumulator + dt, 0.3);
        while (_accumulator >= Battle.Dt && !_game.Finished)
        {
            _accumulator -= Battle.Dt;
            Step();
        }
        _view!.Draw(_game.Finished ? 1f : (float)(_accumulator / Battle.Dt), dt);
        UpdateMarkers();
        if (Automation.Argument("--follow=") is { } id && _game.Units.FirstOrDefault(u => u.Alive && u.Def.Id == id) is { } seen)
            _camera.SetView(20, 38, 30, new Vector3(seen.Pos.X, 0, seen.Pos.Y));
        _hud.Refresh();
        if (_game.Finished && (_sinceEnd += realDt) > 1.5f) _hud.ShowResult();
    }

    private void PauseForGuide(bool open)
    {
        if (open)
        {
            _speedBeforeGuide = _speed;
            _cursor.Pick(null);
        }
        float wanted = open ? 0 : _speedBeforeGuide;
        if (wanted != _speed) SetSpeed(wanted);
    }

    private void SetSpeed(float speed)
    {
        if (speed > 0) _speedBeforePause = speed;
        else if (_speed == 0) speed = _speedBeforePause;
        _speed = _effects.Speed = speed;
        _hud.ShowSpeed(speed);
    }

    /// <summary>Sem nada escolhido, o clique liga e desliga a construção.</summary>
    public override void _UnhandledInput(InputEvent e)
    {
        if (_cursor.Picking || e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click) return;
        if (new Plane(Vector3.Up, 0).IntersectsRay(_camera.ProjectRayOrigin(click.Position), _camera.ProjectRayNormal(click.Position)) is { } hit)
            _game.Issue(new Order(0, OrderKind.Toggle, "", new Vec2(hit.X, hit.Z)));
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (Automation.Running || e is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (key.Keycode == Key.F1 || key.Keycode == Key.Escape && _hud.GuideOpen)
        {
            _hud.ToggleGuide();
            return;
        }
        if (_hud.GuideOpen) return;
        var buildable = _structures.Where(s => s.Kind != StructureKind.Core).ToArray();
        int index = key.Keycode == Key.Key0 ? 9 : (int)key.Keycode - (int)Key.Key1;
        if (index >= 0 && index < buildable.Length) _cursor.Pick(buildable[index].Id);
        else if (key.Keycode == Key.X) _cursor.Pick(BuildCursor.Sell);
        else if (key.Keycode == Key.Escape) _cursor.Pick(null);
        else if (key.Keycode == Key.Space) SetSpeed(0);
        else if (key.Keycode == Key.H) ShowHome();
    }
}
