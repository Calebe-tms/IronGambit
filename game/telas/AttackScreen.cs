using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>
/// Teste de ataque: o Corredor ataca a unidade escolhida, de perto, quantas vezes quiser.
/// Automação: [--alvo=unidade] [--atacantes=n] [--distancia=metros] e as de <see cref="BattleScreen"/>
/// </summary>
public partial class AttackScreen : BattleScreen
{
    private const float AfterFall = 2.5f, Round = 6; // segundos até recomeçar sozinho

    private readonly UnitDef _attacker;
    private readonly List<UnitDef> _targets;
    private Label _status = null!;
    private AttackDrill _drill = null!;
    private int _target, _count = 1;
    private float _distance = 8, _age, _fallen;
    private bool _fightsBack, _repeat = true;
    private ulong _seed = 1;
    private Vec2 _start;

    public AttackScreen(Catalog catalog, Func<UnitDef, UnitDef> tune)
    {
        _attacker = catalog.Editions.First(e => e.Def.Id == GameData.Lead).Def;
        // Os bonecos do Lab e as construções. Voador fica de fora: o bote não alcança.
        var lab = catalog.Figures.Select(f => f.Current.Def);
        var buildings = GameFiles.Data.Buildings.Values;
        _targets = [.. lab.Concat(buildings).Where(u => !u.Flying).Select(tune)];
    }

    protected override void Build()
    {
        FlatMap.AddBench(this);
        if (Automation.Argument("--alvo=") is { } id) _target = Math.Max(0, _targets.FindIndex(u => u.Id == id));
        if (Automation.Argument("--atacantes=") is { } count) _count = int.Parse(count);
        if (Automation.Argument("--distancia=") is { } distance) _distance = Automation.Numbers(distance)[0];
        BuildPanel();
        StartOver();
    }

    protected override void GoHome()
    {
        // De lado, para ver o salto inteiro; os prédios grandes pedem mais recuo.
        float size = _targets[_target].Radius;
        Camera.SetView(0, 22, 9 + Math.Min(_distance, 8) * 0.25f + size * 3, new Vector3(_distance / 2 - Math.Min(_distance, 8) * 0.4f, 0, 0));
    }

    private void Attack()
    {
        (_age, _fallen) = (0, 0);
        var target = _targets[_target];
        _drill = new AttackDrill(_attacker, _count, target, default(Vec2), _distance + target.Radius, _fightsBack, _seed++);
        _start = _drill.Target.Pos;
        Begin(_drill, wreckSeconds: 2);
    }

    /// <summary>Outro alvo ou outra distância: ataca de novo e enquadra.</summary>
    private void StartOver()
    {
        Attack();
        GoHome();
    }

    protected override void Refresh(float dt)
    {
        var target = _drill.Target;
        _age += dt;
        if (!target.Alive || _drill.AliveCount(0) == 0) _fallen += dt;

        float pushed = (target.Pos - _start).Length;
        _status.Text = $"{target.Def.Name}:  vida {Math.Max(0, target.Hp):F0} de {target.Def.MaxHp:F0}   |   peso {target.Def.Weight:F0}   |   " +
            (target.Def.Speed <= 0 ? "não sai do lugar" : $"empurrado {pushed:F1} m");
        if (_repeat && (_fallen > AfterFall || _age > Round)) Attack();
    }

    private void BuildPanel()
    {
        var column = Ui.SidePanel(Interface, 280, tall: false);
        column.AddChild(Ui.Text("Quem é atacado"));
        column.AddChild(Ui.Options(_targets.Select(u => u.Name), _target, index =>
        {
            _target = index;
            StartOver();
        }));
        column.AddChild(Ui.Text("Corredores atacando"));
        column.AddChild(Ui.Choices([("1", 1), ("3", 3), ("8", 8)], _count, value =>
        {
            _count = value;
            StartOver();
        }));
        column.AddChild(Ui.Text("Distância de partida"));
        column.AddChild(Ui.Choices([("2 m", 2f), ("8 m", 8f), ("14 m", 14f)], _distance, value =>
        {
            _distance = value;
            StartOver();
        }));
        column.AddChild(Ui.Switch("O alvo revida", _fightsBack, on =>
        {
            _fightsBack = on;
            Attack();
        }));
        column.AddChild(Ui.Switch("Repetir sozinho", _repeat, on => _repeat = on));
        column.AddChild(Ui.Primary("Atacar de novo", Attack));
        AddControls(column, 0, 0.25f, 0.5f, 1);
        _status = Ui.StatusLine(Interface);
    }
}
