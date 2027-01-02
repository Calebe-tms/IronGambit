using System;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>
/// A base de toda tela que mostra uma batalha: luz dos times, câmera, efeitos, barras de vida e o relógio, que avança a simulação em
/// passos fixos e desenha entre um e outro. A tela de verdade só diz qual batalha é e o que aparece em volta.
/// Automação: [--view=giro,inclinação,distância,x,z]
/// </summary>
public abstract partial class BattleScreen : Node3D
{
    /// <summary>Atraso máximo que o relógio recupera de uma vez, em segundos.</summary>
    private const float MostBehind = 0.5f;

    private readonly TeamLook[] _teams = [new(Palette.Teams[0]), new(Palette.Teams[1])];
    private Effects _effects = null!;
    private Battle _battle = null!;
    private BattleView? _view;
    private double _accumulator;
    private float _speed = 1;

    protected RtsCamera Camera { get; } = new();
    /// <summary>Por cima do campo: painéis, mapas e avisos.</summary>
    protected CanvasLayer Interface { get; } = new();
    /// <summary>Onde se desenha por cima das unidades, atrás dos painéis.</summary>
    protected Control Overlay { get; private set; } = null!;

    /// <summary>1 é o tempo normal; 0 é a pausa.</summary>
    protected float Speed
    {
        get => _speed;
        set => _speed = _effects.Speed = value;
    }

    /// <summary>Monta o chão, os painéis e a primeira batalha, com <see cref="Begin"/>.</summary>
    protected abstract void Build();
    /// <summary>O que B faz: a base ou o enquadramento do começo.</summary>
    protected abstract void GoHome();
    /// <summary>O que a tela atualiza a cada quadro, depois de desenhar a batalha.</summary>
    protected abstract void Refresh(float dt);
    /// <summary>Se o tempo da batalha corre; parado, as unidades ficam em posição.</summary>
    protected virtual bool Running => true;
    protected virtual void DrawOverlay() => Bars.Draw(Overlay, Camera, _battle);

    public sealed override void _Ready()
    {
        AddChild(Camera);
        AddChild(_effects = new Effects(Camera));
        AddChild(Interface);
        Overlay = Ui.Canvas(Interface);
        Overlay.Draw += DrawOverlay;
        Camera.Home = GoHome;
        Build();
        if (Automation.Argument("--view=") is not { } view) return;
        float[] v = Automation.Numbers(view);
        Camera.SetView(v[0], v[1], v[2], new Vector3(v[3], 0, v[4]));
    }

    /// <summary>Põe uma batalha em cena no lugar da anterior.</summary>
    /// <param name="wreckSeconds">Quanto tempo uma carcaça fica no campo.</param>
    protected void Begin(Battle battle, float wreckSeconds = float.PositiveInfinity)
    {
        _view?.QueueFree();
        _effects.Clear();
        _accumulator = 0;
        _battle = battle;
        AddChild(_view = new BattleView(battle, _teams, _effects) { WreckSeconds = wreckSeconds });
    }

    public sealed override void _Process(double delta)
    {
        float dt = (float)Math.Min(delta, 0.25) * _speed;
        if (Running) _accumulator = Math.Min(_accumulator + dt, MostBehind);
        while (_accumulator >= Battle.Dt && !_battle.Finished)
        {
            _accumulator -= Battle.Dt;
            _battle.Step();
            _view!.Sync();
        }
        _view!.Draw(Running && !_battle.Finished ? (float)(_accumulator / Battle.Dt) : 1, dt);
        Overlay.QueueRedraw();
        Refresh(dt);
    }

    /// <summary>O fim do painel de toda tela de teste: velocidade, câmera e controles.</summary>
    protected void AddControls(VBoxContainer column, params float[] speeds)
    {
        column.AddChild(Ui.Speeds(speeds, speed => Speed = speed));
        column.AddChild(Ui.Push("Voltar a câmera", GoHome));
        column.AddChild(Ui.Text(Camera.Help, 15));
    }
}
