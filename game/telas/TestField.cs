using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>
/// Campo de teste: escolhe as duas unidades, que aparecem na hora, e solta a luta.
/// Automação: [--a=unidade:quantas] [--b=unidade:quantas] [--testar] [--view=giro,inclinação,distância,x,z]
/// </summary>
public partial class TestField : Node3D
{
    public static readonly Color[] TeamColors = [new("2f74e6"), new("cc3a20")];
    private const int Most = 40;

    private readonly IReadOnlyList<UnitDef> _units;
    private readonly Func<UnitDef, UnitDef> _tune;
    private readonly TeamLook[] _teams = [new(TeamColors[0]), new(TeamColors[1])];
    private readonly RtsCamera _camera = new();
    private Effects _effects = null!;
    private Duel _duel = null!;
    private BattleView? _view;
    private readonly string[] _unit = new string[2];
    private readonly int[] _count = [5, 5];
    private bool _fighting;
    private float _speed = 1;
    private double _accumulator;
    private ulong _seed = 1;

    private readonly OptionButton[] _unitLists = new OptionButton[2];
    private readonly Label[] _countLabels = [Ui.Text("", 22), Ui.Text("", 22)];
    private readonly Label _status = Ui.Text("", 24);
    private Button _test = null!;
    private Control _bars = null!;

    public TestField(Catalog catalog, Func<UnitDef, UnitDef> tune)
    {
        _units = [.. catalog.Editions.Select(e => e.Def)];
        _tune = tune;
        (_unit[0], _unit[1]) = (_units[0].Id, catalog.Figures[^1].Id);
    }

    public override void _Ready()
    {
        FlatMap.AddBench(this);
        AddChild(_camera);
        AddChild(_effects = new Effects(_camera));
        _camera.Home = ShowGame;
        BuildPanel();
        for (int side = 0; side < 2; side++)
        {
            if (Automation.Argument(side == 0 ? "--a=" : "--b=")?.Split(':') is not { } pick) continue;
            _unit[side] = pick[0];
            if (pick.Length > 1) _count[side] = Math.Clamp(int.Parse(pick[1]), 1, Most);
        }
        ShowGame();
        Prepare();
        if (Automation.Argument("--view=") is { } view)
        {
            float[] v = Automation.Numbers(view);
            _camera.SetView(v[0], v[1], v[2], new Vector3(v[3], 0, v[4]));
        }
        if (Automation.Argument("--testar") != null || OS.GetCmdlineUserArgs().Contains("--testar")) Fight();
    }

    /// <summary>Coloca um boneco do lado azul, como vindo do palco; o adversário só muda se vier um.</summary>
    public void Pick(string unit, int count, string? rival = null, int rivals = 0)
    {
        (_unit[0], _count[0]) = (unit, count);
        if (rival != null) (_unit[1], _count[1]) = (rival, rivals);
        if (IsNodeReady()) Prepare();
    }

    public LabState.FieldState State => new(_unit[0], _count[0], _unit[1], _count[1], _fighting, _camera.View);

    public void Restore(LabState.FieldState state)
    {
        var known = _units.Select(u => u.Id).ToHashSet();
        if (known.Contains(state.UnitA)) _unit[0] = state.UnitA;
        if (known.Contains(state.UnitB)) _unit[1] = state.UnitB;
        (_count[0], _count[1]) = (Math.Clamp(state.CountA, 1, Most), Math.Clamp(state.CountB, 1, Most));
        Prepare();
        if (state.Fighting) Fight();
        _camera.View = state.View;
    }

    private void ShowGame() => _camera.SetView(0, 48, 62, new Vector3(-6, 0, 0));

    /// <summary>Monta os dois lados parados, esperando o teste.</summary>
    private void Prepare()
    {
        _fighting = false;
        _view?.QueueFree();
        _effects.Clear();
        _accumulator = 0;
        var sides = Enumerable.Range(0, 2).Select(i => new IronGambit.Sim.Side(_units.First(u => u.Id == _unit[i]), _count[i])).ToArray();
        _duel = new Duel(FlatMap.Bench, sides[0] with { Def = _tune(sides[0].Def) }, sides[1], default(Vec2), _seed);
        AddChild(_view = new BattleView(_duel, _teams, _effects) { WreckSeconds = 14 });
        for (int side = 0; side < 2; side++)
        {
            _unitLists[side].Select(_units.ToList().FindIndex(u => u.Id == _unit[side]));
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
        panel.Position = new Vector2(24, LabApp.BarHeight + 20);
        layer.AddChild(panel);
        for (int i = 0; i < 2; i++)
        {
            int side = i;
            var title = Ui.Text(side == 0 ? "Lado azul" : "Lado vermelho");
            title.AddThemeColorOverride("font_color", TeamColors[side].Lightened(0.35f));
            column.AddChild(title);
            column.AddChild(_unitLists[side] = Ui.Options(_units.Select(u => u.Name), 0, index =>
            {
                _unit[side] = _units[index].Id;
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
        column.AddChild(Ui.Text(_camera.Help, 15));

        _status.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
        _status.GrowHorizontal = Control.GrowDirection.Both;
        _status.OffsetTop = _status.OffsetBottom = -48;
        layer.AddChild(_status);
    }
}
