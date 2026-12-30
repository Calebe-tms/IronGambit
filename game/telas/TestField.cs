using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>
/// Campo de teste: escolhe o mapa e as duas unidades, que aparecem na hora, e solta a luta.
/// Automação: [--mapa=id] [--a=unidade:quantas] [--b=unidade:quantas] [--testar] [--view=giro,inclinação,distância,x,z]
/// </summary>
public partial class TestField : Node3D
{
    public static readonly Color[] TeamColors = [new("2f74e6"), new("cc3a20")];
    private const int Most = 40;

    private readonly IReadOnlyList<UnitDef> _units;
    private readonly Func<UnitDef, UnitDef> _tune;
    private readonly TeamLook[] _teams = [new(TeamColors[0]), new(TeamColors[1])];
    private readonly RtsCamera _camera = new() { MaxDistance = 700 };
    private readonly Dictionary<string, FieldMap> _maps = [];
    private Effects _effects = null!;
    private FieldMap _map = null!;
    private Duel _duel = null!;
    private BattleView? _view;
    private readonly string[] _unit = new string[2];
    private readonly int[] _count = [5, 5];
    private bool _fighting;
    private float _speed = 1;
    private double _accumulator;
    private ulong _seed = 1;

    private readonly Dictionary<string, Button> _mapButtons = [];
    private readonly Dictionary<string, Button>[] _unitButtons = [[], []];
    private readonly Label[] _countLabels = [Ui.Text("", 22), Ui.Text("", 22)];
    private readonly Label _status = Ui.Text("", 24);
    private Button _test = null!, _union = null!, _finish = null!;
    private Control _bars = null!;

    public TestField(IEnumerable<UnitDef> units, Func<UnitDef, UnitDef> tune)
    {
        _units = [.. units];
        _tune = tune;
        (_unit[0], _unit[1]) = (_units[0].Id, _units[^1].Id);
    }

    public override void _Ready()
    {
        AddChild(_camera);
        AddChild(_effects = new Effects(_camera));
        BuildPanel();
        string map = Automation.Argument("--mapa=") ?? FieldMap.All[0].Id;
        for (int side = 0; side < 2; side++)
        {
            if (Automation.Argument(side == 0 ? "--a=" : "--b=")?.Split(':') is not { } pick) continue;
            _unit[side] = pick[0];
            if (pick.Length > 1) _count[side] = Math.Clamp(int.Parse(pick[1]), 1, Most);
        }
        if (_map == null) Choose(map);
        if (Automation.Argument("--view=") is { } view)
        {
            float[] v = Automation.Numbers(view);
            _camera.SetView(v[0], v[1], v[2], new Vector3(v[3], 0, v[4]));
        }
        if (Automation.Argument("--testar") != null || OS.GetCmdlineUserArgs().Contains("--testar")) Fight();
    }

    /// <summary>Coloca uma unidade do lado azul, como vinda do hangar.</summary>
    public void Pick(string unit)
    {
        _unit[0] = unit;
        if (IsInsideTree()) Prepare();
    }

    public LabState.FieldState State => new(_map.Name, _unit[0], _count[0], _unit[1], _count[1], _fighting, _map.United, _camera.View);

    public void Restore(LabState.FieldState state)
    {
        var known = _units.Select(u => u.Id).ToHashSet();
        if (known.Contains(state.UnitA)) _unit[0] = state.UnitA;
        if (known.Contains(state.UnitB)) _unit[1] = state.UnitB;
        (_count[0], _count[1]) = (Math.Clamp(state.CountA, 1, Most), Math.Clamp(state.CountB, 1, Most));
        Choose(FieldMap.All.Any(m => m.Id == state.Map) ? state.Map : FieldMap.All[0].Id);
        _map.Unite(state.United && _map.HasUnion);
        _union.SetPressedNoSignal(_map.United);
        if (state.Fighting) Fight();
        _camera.View = state.View;
    }

    /// <summary>Troca o mapa; cada um é montado na primeira visita e guardado.</summary>
    private void Choose(string id)
    {
        if (_map != null) RemoveChild(_map);
        if (!_maps.TryGetValue(id, out var map))
        {
            _maps[id] = map = FieldMap.Create(id, _teams[0]);
            map.Name = id;
        }
        AddChild(_map = map);
        Ui.Mark(_mapButtons[id]);
        _union.Visible = map.HasUnion;
        _union.SetPressedNoSignal(map.United);
        _finish.Visible = map.Finish != null;
        _finish.SetPressedNoSignal(map.Finish?.On ?? false);
        _effects.Sand = id == "base" ? new Color(0.30f, 0.25f, 0.20f) : new Color(0.62f, 0.45f, 0.29f);
        _camera.GroundHeight = map.Height;
        _camera.PanLimit = new Vector2(Math.Min(map.Field.HalfX, 200), Math.Min(map.Field.HalfY, 200));
        ShowGame();
        Prepare();
    }

    private void ShowGame() => _camera.SetView(0, 48, 62, new Vector3(_map.Center.X - 6, 0, _map.Center.Y));

    /// <summary>Monta os dois lados parados, esperando o teste.</summary>
    private void Prepare()
    {
        _fighting = false;
        _view?.QueueFree();
        _effects.Clear();
        _accumulator = 0;
        var sides = Enumerable.Range(0, 2).Select(i => new IronGambit.Sim.Side(_units.First(u => u.Id == _unit[i]), _count[i])).ToArray();
        _duel = new Duel(_map.Field, sides[0] with { Def = _tune(sides[0].Def) }, sides[1], _map.Center, _seed);
        AddChild(_view = new BattleView(_duel, _teams, _effects) { WreckSeconds = 14 });
        for (int side = 0; side < 2; side++)
        {
            Ui.Mark(_unitButtons[side][_unit[side]]);
            _countLabels[side].Text = _count[side].ToString();
        }
        _test.Text = "Testar";
    }

    private void Fight()
    {
        if (_fighting) _seed++; // outra semente: a mesma daria a mesma luta
        Prepare();
        _fighting = true;
        _test.Text = "Testar de novo";
    }

    public override void _Process(double delta)
    {
        float dt = (float)Math.Min(delta, 0.25) * _speed;
        if (_fighting) _accumulator = Math.Min(_accumulator + dt, 0.3);
        while (_accumulator >= Battle.Dt)
        {
            _accumulator -= Battle.Dt;
            _duel.Step();
            _view!.Sync();
        }
        _view!.Draw(_fighting && !_duel.Finished ? (float)(_accumulator / Battle.Dt) : 1, dt);
        _status.Text = !_fighting ? $"{Name(0)} {_count[0]}  x  {_count[1]} {Name(1)}"
            : !_duel.Finished ? $"{_duel.AliveCount(0)}  x  {_duel.AliveCount(1)}    {_duel.Tick * Battle.Dt:F0} s"
            : _duel.Winner == Battle.Draw ? "Empate" : $"Venceu o lado {(_duel.Winner == 0 ? "azul" : "vermelho")}: {Name(_duel.Winner)}, sobraram {_duel.AliveCount(_duel.Winner)}";
        _bars.QueueRedraw();

        string Name(int side) => _units.First(u => u.Id == _unit[side]).Name;
    }

    private void BuildPanel()
    {
        var layer = new CanvasLayer();
        AddChild(layer);
        _bars = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        _bars.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _bars.Draw += () => Bars.Draw(_bars, _camera, _duel);
        layer.AddChild(_bars);

        var (panel, column) = Ui.Panel(280);
        panel.Position = new Vector2(32, 32);
        layer.AddChild(panel);
        column.AddChild(Ui.Text("Mapa"));
        var maps = new ButtonGroup();
        foreach (var (id, name) in FieldMap.All)
            column.AddChild(_mapButtons[id] = Ui.Toggle(name, maps, false, () => Choose(id)));
        for (int i = 0; i < 2; i++)
        {
            int side = i;
            column.AddChild(Ui.Text(side == 0 ? "Lado azul" : "Lado vermelho"));
            var group = new ButtonGroup();
            foreach (var unit in _units)
                column.AddChild(_unitButtons[side][unit.Id] = Ui.TeamToggle(unit.Name, TeamColors[side], group, false, () =>
                {
                    _unit[side] = unit.Id;
                    Prepare();
                }));
            var row = Ui.Row();
            column.AddChild(row);
            foreach (var (text, step) in ((string, int)[])[("-5", -5), ("-1", -1), ("", 0), ("+1", 1), ("+5", 5)])
            {
                if (step == 0)
                {
                    _countLabels[side].CustomMinimumSize = new Vector2(48, 0);
                    _countLabels[side].HorizontalAlignment = HorizontalAlignment.Center;
                    row.AddChild(_countLabels[side]);
                    continue;
                }
                var button = Ui.Push(text, () =>
                {
                    _count[side] = Math.Clamp(_count[side] + step, 1, Most);
                    Prepare();
                });
                button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                row.AddChild(button);
            }
        }
        column.AddChild(Ui.Primary("Testar", Fight));
        _test = (Button)column.GetChild(column.GetChildCount() - 1);
        column.AddChild(Ui.Push("Arrumar de novo", Prepare));
        var speeds = new ButtonGroup();
        var line = Ui.Row();
        column.AddChild(line);
        foreach (var (text, speed) in ((string, float)[])[("II", 0), ("0,5x", 0.5f), ("1x", 1), ("2x", 2), ("4x", 4)])
        {
            var button = Ui.Toggle(text, speeds, speed == 1, () => _speed = _effects.Speed = speed);
            button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            line.AddChild(button);
        }
        column.AddChild(Ui.Push("Voltar a câmera", ShowGame));
        column.AddChild(_union = Ui.Toggle("Peças unidas ao chão", null, false, () => _map.Unite(_union.ButtonPressed)));
        column.AddChild(_finish = Ui.Toggle("Acabamento da luz", null, false, () => _map.Finish!.On = _finish.ButtonPressed));
        column.AddChild(Ui.Text("Borda, setas ou WASD movem\nBotão direito gira, roda aproxima", 15));

        _status.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
        _status.GrowHorizontal = Control.GrowDirection.Both;
        _status.OffsetTop = _status.OffsetBottom = -48;
        layer.AddChild(_status);
    }
}
