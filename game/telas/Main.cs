using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>Mostra a simulação. Não decide nada do combate.</summary>
public partial class Main : Node3D
{
    public static readonly Color[] TeamColors = [new("2f74e6"), new("cc3a20")];
    public static readonly string[] TeamNames = ["Seu time", "Inimigo"];

    private sealed record Scene(string Name, Func<IReadOnlyDictionary<string, UnitDef>, ulong, Battle> Create);

    private static readonly Scene[] Scenes =
    [
        new("Batalha pequena", Scenarios.SwarmVsGiants),
        new("Batalha das aranhas", Scenarios.SpidersVsMixed),
        new("Batalha grande", Scenarios.LargeBattle),
        new("Teste do Bastião", Scenarios.BastionVsGiants),
    ];

    private readonly TeamLook[] _teams = [new(TeamColors[0]), new(TeamColors[1])];
    private readonly RtsCamera _camera = new();
    private Color _squad = TeamColors[0];

    /// <summary>Ajustes do hangar nos robôs do time azul, no laboratório.</summary>
    public Func<UnitDef, UnitDef> Tune { get; init; } = def => def;

    public void SetSquadColor(Color color)
    {
        if (color == _squad) return;
        (_squad, _teams[0]) = (color, new TeamLook(color));
        if (IsInsideTree()) StartBattle();
    }

    private Effects _effects = null!;
    private Dictionary<string, UnitDef> _defs = [];
    private Battle _battle = null!;
    private BattleView _view = null!;
    private readonly Hud _hud = new();
    private Lab _lab = null!;
    private readonly ResultPanel _result = new();
    private float _sinceEnd;
    private float _speed = 1, _speedBeforePause = 1;
    private int _scene = Scenes.Length - 1; // a primeira depois do laboratório é a 0
    private ulong _seed = 1;
    private double _accumulator;

    // Além das opções de Automation: [--small|--spiders|--large|--bastion] [--seed=N] [--view=giro,inclinação,distância,x,z]. Sem escolher batalha, abre o laboratório.

    public override void _Ready()
    {
        _defs = UnitDef.ParseAll(FileAccess.GetFileAsString("res://data/units.json"));
        BuildEnvironment();
        int scene = Array.FindIndex(["--small", "--spiders", "--large", "--bastion"], OS.GetCmdlineUserArgs().Contains);
        if (scene >= 0) _scene = scene;
        else
        {
            _lab.Show(true, true);
            _camera.ShowLab();
        }
        if (Automation.Argument("--view=") is { } view)
        {
            float[] v = Automation.Numbers(view);
            _camera.SetView(v[0], v[1], v[2], new Vector3(v[3], 0, v[4]));
        }
        if (Automation.Argument("--seed=") is { } seed) _seed = ulong.Parse(seed);
        StartBattle();
        if (Automation.Running && GetParent() is Window)
            AddChild(new Automation(() => _battle.Finished, () => $"vencedor={_battle.Winner} ticks={_battle.Tick} hash={_battle.StateHash():x16}"));
    }

    /// <summary>Monta uma luta no laboratório e já começa.</summary>
    public void Simulate(IEnumerable<Lab.Placement> placements)
    {
        _lab.Fill(placements);
        _lab.Show(true, false);
        _camera.ShowLab();
        SetSpeed(1);
        StartBattle();
    }

    public LabState.ArenaState State => new(_lab.Active ? -1 : _scene, _lab.Editing, _speed, _camera.View,
        [.. _lab.Placed.Select(p => new LabState.Piece(p.Def.Id, p.Team, p.Pos.X, p.Pos.Y))]);

    /// <summary>Volta ao campo ou à batalha de antes, do começo.</summary>
    public void Restore(LabState.ArenaState state, IReadOnlyDictionary<string, UnitDef> defs)
    {
        _lab.Fill(state.Pieces.Where(p => defs.ContainsKey(p.Unit)).Select(p => new Lab.Placement(defs[p.Unit], p.Team, new Vec2(p.X, p.Y))));
        if (state.Scene >= 0 && state.Scene < Scenes.Length)
        {
            _scene = state.Scene;
            _lab.Show(false, false);
        }
        else _lab.Show(true, state.Editing || !_lab.CanFight);
        SetSpeed(state.Speed);
        StartBattle();
        _camera.View = state.View;
    }

    private void BuildEnvironment()
    {
        World.AddLighting(this);
        AddChild(new Ground(34));
        AddChild(_camera);
        AddChild(_effects = new Effects(_camera));

        AddChild(_hud);
        _hud.SpeedChosen += SetSpeed;
        _hud.Repeat += StartBattle;
        _hud.Next += NextBattle;
        _hud.SceneToggled += NextScene;
        _hud.LabChosen += OpenLab;
        AddChild(_result);
        _result.AgainPressed += NextBattle; // outra semente: a mesma daria a mesma luta
        _result.BuildPressed += OpenLab;
        AddChild(_lab = new Lab(_defs.Values, TeamColors, TeamNames));
        _lab.Added += p => AddUnit(p);
        _lab.Removed += StartBattle;
        _lab.FightPressed += ToggleLabFight;
        SetSpeed(1);
    }

    private void StartBattle()
    {
        _view?.QueueFree();
        _effects.Clear();
        _accumulator = 0;
        _sinceEnd = 0;
        _result.Visible = false;
        _battle = _lab.Active ? new Battle(_seed) : Scenes[_scene].Create(_defs, _seed);
        _hud.ShowNextScene(Scenes[(_scene + 1) % Scenes.Length].Name);
        if (_lab.Active)
            foreach (var p in _lab.Placed) Spawn(p);
        int capacity = _lab.Active ? Lab.MaxPerTeam : Math.Max(1, _battle.Units.Count);
        AddChild(_view = new BattleView(_battle, _teams, _effects, capacity));
    }

    private void AddUnit(Lab.Placement p)
    {
        Spawn(p);
        _view.Sync();
    }

    private void Spawn(Lab.Placement p) => _battle.AddUnit(p.Team == 0 ? Tune(p.Def) : p.Def, p.Team, p.Pos);

    private void OpenLab()
    {
        if (!_lab.Active) _camera.ShowLab();
        _lab.Show(true, true);
        StartBattle();
    }

    private void ToggleLabFight()
    {
        if (!_lab.Active || _lab.Editing && !_lab.CanFight) return;
        _lab.Show(true, !_lab.Editing);
        StartBattle();
    }

    public override void _Process(double delta)
    {
        // Limite evita que um travamento gere uma avalanche de passos.
        float realDt = (float)Mathf.Min(delta, 0.25), dt = realDt * _speed;
        if (!_lab.Editing) _accumulator += dt;
        while (_accumulator >= Battle.Dt)
        {
            _accumulator -= Battle.Dt;
            _battle.Step();
            _view.Sync();
        }
        Draw(_battle.Finished ? 1f : (float)(_accumulator / Battle.Dt), dt);
        // Deixa a última explosão aparecer antes do resumo.
        if (_battle.Finished && !_result.Visible && (_sinceEnd += realDt) > 1.5f) _result.Display(_battle, _lab.Active);
    }

    private void Draw(float alpha, float dt)
    {
        _view.Draw(alpha, dt);
        if (_lab.Editing)
        {
            _hud.ShowStatus($"Arena   Seu time {_lab.Count(0)}  x  {_lab.Count(1)} Inimigo"
                + "\n[Clique] adicionar  [Arrastar] fileira\n[Mouse na borda] mover  [Roda] zoom  [Botão direito] girar");
            return;
        }
        _hud.ShowStatus($"Seu time {_battle.AliveCount(0)}  x  {_battle.AliveCount(1)} Inimigo   {_battle.Tick * Battle.Dt:F1}s"
            + "\n[Mouse na borda] mover  [Roda] zoom  [Botão direito] girar");
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (Automation.Running || e is not InputEventKey { Pressed: true, Echo: false } key) return;
        switch (key.Keycode)
        {
            case Key.R: StartBattle(); break;
            case Key.N: NextBattle(); break;
            case Key.T: NextScene(); break;
            case Key.L: OpenLab(); break;
            case Key.Enter or Key.KpEnter: ToggleLabFight(); break;
            case Key.Space: SetSpeed(0); break;
            case Key.Key1: SetSpeed(1); break;
            case Key.Key2: SetSpeed(2); break;
            case Key.Key4: SetSpeed(4); break;
        }
    }

    /// <summary>Pausar de novo retoma a velocidade anterior.</summary>
    private void SetSpeed(float speed)
    {
        if (speed > 0) _speedBeforePause = speed;
        else if (_speed == 0) speed = _speedBeforePause;
        _speed = _effects.Speed = speed;
        _hud.ShowSpeed(speed);
    }

    private void NextBattle()
    {
        _seed++;
        StartBattle();
    }

    private void NextScene()
    {
        if (_lab.Active) _camera.ShowBattle();
        _lab.Show(false, false);
        _scene = (_scene + 1) % Scenes.Length;
        StartBattle();
    }
}
