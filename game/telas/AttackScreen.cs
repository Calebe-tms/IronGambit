using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>
/// Teste de ataque: o Corredor ataca a unidade escolhida, de perto, quantas vezes quiser.
/// Automação: [--alvo=unidade] [--atacantes=n] [--distancia=metros]
/// </summary>
public partial class AttackScreen : Node3D
{
    private const float AfterFall = 2.5f, Round = 6; // segundos até recomeçar sozinho

    private readonly UnitDef _attacker;
    private readonly List<UnitDef> _targets;
    private readonly TeamLook[] _teams = [new(TestField.TeamColors[0]), new(TestField.TeamColors[1])];
    private readonly RtsCamera _camera = new();
    private readonly Label _status = Ui.Text("", 22);
    private Effects _effects = null!;
    private AttackDrill _drill = null!;
    private BattleView _view = null!;
    private Control _bars = null!;
    private int _target, _count = 1;
    private float _distance = 8, _speed = 1, _age, _fallen;
    private bool _fightsBack, _repeat = true;
    private double _accumulator;
    private ulong _seed = 1;
    private Vec2 _start;

    public AttackScreen(Catalog catalog, Func<UnitDef, UnitDef> tune)
    {
        _attacker = catalog.Editions.First(e => e.Def.Id == "corredor").Def;
        // Os bonecos do Lab e as construções. Voador fica de fora: o bote não alcança.
        var lab = catalog.Figures.Select(f => f.Current.Def);
        var buildings = UnitDef.ParseAll(FileAccess.GetFileAsString("res://data/construcoes.json")).Values;
        _targets = [.. lab.Concat(buildings).Where(u => !u.Flying).Select(tune)];
    }

    public override void _Ready()
    {
        FlatMap.AddBench(this);
        AddChild(_camera);
        AddChild(_effects = new Effects(_camera));
        _camera.Home = Frame;
        if (Automation.Argument("--alvo=") is { } id) _target = Math.Max(0, _targets.FindIndex(u => u.Id == id));
        if (Automation.Argument("--atacantes=") is { } count) _count = int.Parse(count);
        if (Automation.Argument("--distancia=") is { } distance) _distance = Automation.Numbers(distance)[0];
        BuildPanel();
        Start();
        Frame();
    }

    private void Frame()
    {
        // De lado, para ver o salto inteiro; os prédios grandes pedem mais recuo.
        float size = _targets[_target].Radius;
        _camera.SetView(0, 22, 9 + Math.Min(_distance, 8) * 0.25f + size * 3, new Vector3(_distance / 2 - Math.Min(_distance, 8) * 0.4f, 0, 0));
    }

    private void Start()
    {
        _view?.QueueFree();
        _effects.Clear();
        (_accumulator, _age, _fallen) = (0, 0, 0);
        var target = _targets[_target];
        _drill = new AttackDrill(_attacker, _count, target, default(Vec2), _distance + target.Radius, _fightsBack, _seed++);
        _start = _drill.Target.Pos;
        AddChild(_view = new BattleView(_drill, _teams, _effects) { WreckSeconds = 2 });
    }

    public override void _Process(double delta)
    {
        float dt = (float)Math.Min(delta, 0.25) * _speed;
        _accumulator = Math.Min(_accumulator + dt, 0.3);
        while (_accumulator >= Battle.Dt)
        {
            _accumulator -= Battle.Dt;
            _drill.Step();
            _view.Sync();
        }
        _view.Draw((float)(_accumulator / Battle.Dt), dt);
        _bars.QueueRedraw();

        var target = _drill.Target;
        _age += dt;
        if (!target.Alive || _drill.AliveCount(0) == 0) _fallen += dt;
        if (_repeat && (_fallen > AfterFall || _age > Round)) Start();

        float pushed = (target.Pos - _start).Length;
        _status.Text = $"{target.Def.Name}:  vida {Math.Max(0, target.Hp):F0} de {target.Def.MaxHp:F0}   |   peso {target.Def.Weight:F0}   |   " +
            (target.Def.Speed <= 0 ? "não sai do lugar" : $"empurrado {pushed:F1} m");
    }

    private void BuildPanel()
    {
        var layer = new CanvasLayer();
        AddChild(layer);
        _bars = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        _bars.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _bars.Draw += () => Bars.Draw(_bars, _camera, _drill);
        layer.AddChild(_bars);

        var (panel, column) = Ui.Panel(280);
        panel.Position = new Vector2(24, LabApp.BarHeight + 20);
        layer.AddChild(panel);
        column.AddChild(Ui.Text("Quem é atacado"));
        column.AddChild(Ui.Options(_targets.Select(u => u.Name), _target, index =>
        {
            _target = index;
            Start();
            Frame();
        }));

        Choices("Corredores atacando", [("1", 1), ("3", 3), ("8", 8)], _count, value => _count = (int)value);
        Choices("Distância de partida", [("2 m", 2), ("8 m", 8), ("14 m", 14)], _distance, value => _distance = value);

        var back = Ui.Toggle("O alvo revida", null, _fightsBack, () => { });
        back.Toggled += on => { _fightsBack = on; Start(); };
        column.AddChild(back);
        var again = Ui.Toggle("Repetir sozinho", null, _repeat, () => { });
        again.Toggled += on => _repeat = on;
        column.AddChild(again);
        column.AddChild(Ui.Primary("Atacar de novo", Start));

        var speeds = new ButtonGroup();
        var line = Ui.Row();
        column.AddChild(line);
        foreach (var (text, speed) in ((string, float)[])[("II", 0), ("0,25x", 0.25f), ("0,5x", 0.5f), ("1x", 1)])
        {
            var button = Ui.Toggle(text, speeds, speed == 1, () => _speed = _effects.Speed = speed);
            button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            line.AddChild(button);
        }
        column.AddChild(Ui.Push("Voltar a câmera", Frame));
        column.AddChild(Ui.Text(_camera.Help, 15));

        _status.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
        _status.GrowHorizontal = Control.GrowDirection.Both;
        _status.OffsetTop = _status.OffsetBottom = -48;
        layer.AddChild(_status);

        void Choices(string title, (string Text, float Value)[] options, float current, Action<float> pick)
        {
            column.AddChild(Ui.Text(title));
            var group = new ButtonGroup();
            var row = Ui.Row();
            column.AddChild(row);
            foreach (var (text, value) in options)
            {
                var button = Ui.Toggle(text, group, value == current, () =>
                {
                    pick(value);
                    Start();
                    Frame();
                });
                button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                row.AddChild(button);
            }
        }
    }
}
