using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>O jogo: você (azul) contra o computador (vermelho).</summary>
public partial class SiegeGame : Node3D
{
    private const int Player = 0, Enemy = 1;

    private readonly TeamLook[] _teams = [new(Main.TeamColors[0]), new(Main.TeamColors[1])];
    private readonly RtsCamera _camera = new() { MaxDistance = 170 };
    private Dictionary<string, UnitDef> _troops = [];
    private StructureDef[] _structures = [];
    private MapDef _map = null!;
    private Effects _effects = null!;
    private SiegeHud _hud = null!;
    private BuildCursor _cursor = null!;
    private Siege _siege = null!;
    private BattleView? _view;
    private Commander _enemy = null!;
    private Commander? _autopilot;
    private ulong _seed = 1;
    private double _accumulator;
    private float _speed = 1, _speedBeforePause = 1, _speedBeforeGuide = 1, _sinceEnd;

    // Além das opções de Automation: [--seed=N] [--auto] (o computador joga pelos dois) [--warp=segundos]
    // [--view=giro,inclinação,distância,x,z]

    public override void _Ready()
    {
        _troops = UnitDef.ParseAll(FileAccess.GetFileAsString("res://data/units.json"));
        _structures = StructureDef.ParseAll(FileAccess.GetFileAsString("res://data/structures.json"));
        _map = MapDef.Parse(FileAccess.GetFileAsString("res://data/village.json"));
        _seed = Automation.Argument("--seed=") is { } seed ? ulong.Parse(seed) : Automation.Running ? 1 : (ulong)Time.GetTicksUsec();

        _camera.PanLimit = new Vector2(_map.HalfX - 4, _map.HalfY - 3);
        World.AddLighting(this, 0.0014f, 220);
        AddChild(new Terrain(_map));
        AddChild(new Village(_map));
        AddWrecks();
        AddChild(_camera);
        AddChild(_effects = new Effects(_camera));
        AddChild(_cursor = new BuildCursor(_map, _teams[Player], _structures));
        AddChild(_hud = new SiegeHud(_structures.Where(s => s.Kind != StructureKind.Core).ToArray(), _camera, _map,
            _structures.First(s => s.Kind == StructureKind.Core)));
        _hud.GuideToggled += PauseForGuide;
        _hud.Picked += _cursor.Pick;
        _hud.SpeedChosen += SetSpeed;
        _hud.Restart += () => { _seed++; Start(); };
        _cursor.Ordered += order => _siege.Issue(order);
        _cursor.PickedChanged += _hud.ShowPicked;

        Start();
        ShowHome();
        if (Automation.Argument("--view=") is { } view)
        {
            float[] v = Automation.Numbers(view);
            _camera.SetView(v[0], v[1], v[2], new Vector3(v[3], 0, v[4]));
        }
        if (Automation.Running)
            AddChild(new Automation(() => _siege.Finished,
                () => $"vencedor={_siege.Winner} ticks={_siege.Tick} onda={_siege.Wave} hash={_siege.StateHash():x16}"));
    }

    /// <summary>Carcaças de batalhas antigas marcam os obstáculos desse tipo.</summary>
    private void AddWrecks()
    {
        var old = new TeamLook(new Color("241c18"));
        foreach (var o in _map.Obstacles.Where(o => o.Kind == ObstacleKind.Wreck))
        {
            var wreck = new SpiderView(old, Vector3.Zero, new Vector3(o.X < 0 ? 0.6f : -0.6f, 0, 1).Normalized());
            var holder = new Node3D { Position = new Vector3(o.X, 0, o.Y), Scale = Vector3.One * o.Radius * 0.45f };
            holder.AddChild(wreck);
            AddChild(holder);
            wreck.StartFall();
            wreck.AdvanceFall(wreck.FallTime);
            wreck.BecomeWreck();
        }
    }

    private void ShowHome() => _camera.SetView(0, 55, 78, new Vector3(20 - _map.CoreX, 0, 4));

    private void Start()
    {
        _view?.QueueFree();
        _effects.Clear();
        _accumulator = 0;
        _sinceEnd = 0;
        _siege = new Siege(_map, _troops, _structures, _seed);
        _enemy = new Commander(Enemy, _seed * 2 + 1);
        _autopilot = OS.GetCmdlineUserArgs().Contains("--auto") ? new Commander(Player, _seed * 2) : null;
        AddChild(_view = new BattleView(_siege, _teams, _effects, Siege.MaxTroops) { WreckSeconds = 14 });
        _cursor.Reset(_siege);
        _hud.Reset(_siege);
        SetSpeed(1);
        int warp = (int)(float.Parse(Automation.Argument("--warp=") ?? "0") * Battle.TicksPerSecond);
        for (int i = 0; i < warp && !_siege.Finished; i++) Step();
    }

    private void Step()
    {
        _enemy.Think(_siege);
        _autopilot?.Think(_siege);
        _siege.Step();
        _view!.Sync();
    }

    public override void _Process(double delta)
    {
        // Limite evita que um travamento gere uma avalanche de passos.
        float realDt = (float)Mathf.Min(delta, 0.25), dt = realDt * _speed;
        _accumulator += dt;
        while (_accumulator >= Battle.Dt && !_siege.Finished)
        {
            _accumulator -= Battle.Dt;
            Step();
        }
        _view!.Draw(_siege.Finished ? 1f : (float)(_accumulator / Battle.Dt), dt);
        _cursor.ShowCenter(_siege.CenterOwner);
        _hud.Refresh();
        if (_siege.Finished && (_sinceEnd += realDt) > 1.5f) _hud.ShowResult();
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

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (Automation.Running || e is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (key.Keycode == Key.F1 || key.Keycode == Key.Escape && _hud.GuideOpen)
        {
            _hud.ToggleGuide();
            return;
        }
        if (_hud.GuideOpen) return;
        int index = (int)key.Keycode - (int)Key.Key1;
        if (index >= 0 && index < 7) _cursor.Pick(_structures.Where(s => s.Kind != StructureKind.Core).ElementAt(index).Id);
        else if (key.Keycode == Key.X) _cursor.Pick(BuildCursor.Sell);
        else if (key.Keycode == Key.Escape) _cursor.Pick(null);
        else if (key.Keycode == Key.Space) SetSpeed(0);
        else if (key.Keycode == Key.H) ShowHome();
    }
}
