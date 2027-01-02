using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronGambit.Player;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>
/// Um boneco no palco: versões, ações, animações e comparação lado a lado. Os painéis estão em Showroom.Panels.cs.
/// Automação: [--boneco=id ou id@versão] [--comparar=...] [--painel=resumo|ficha|imagens|comparar] [--clipe=nome] [--ato=n] [--regua] [--distancia-jogo] [--ficha-cheia]
/// </summary>
public partial class Showroom : Node3D
{
    private const float GamePitch = 55, GameDistance = 57.7f; // a câmera da partida (50 m, 40°) vista por esta lente de 35°

    private readonly Catalog _catalog;
    private readonly IReadOnlyList<TechDef> _techs;
    private readonly PlayerProfile _player;
    private readonly Stage _stage = new();
    private readonly OrbitCamera _camera = new() { Shift = 0.115f };
    private readonly Effects _effects;

    private Edition _edition;
    private Edition? _other;
    private StageActor _actor = null!;
    private StageActor? _rival;
    private Node3D? _ruler;
    private Act _act;
    private string _clip = "";
    private float _speed = 1, _gap, _rulerAt;
    private bool _paused, _loop = true, _gameView;

    /// <summary>Lado azul e quantos; lado vermelho e quantos, ou nulo para deixar como está.</summary>
    public event Action<Edition, int, Edition?, int>? TestPressed;
    public event Action? BackPressed;

    public Showroom(Catalog catalog, IReadOnlyList<TechDef> techs, PlayerProfile player)
    {
        (_catalog, _techs, _player) = (catalog, techs, player);
        _edition = catalog.Figures[0].Current;
        AddChild(_stage);
        AddChild(_camera);
        AddChild(_effects = new Effects(_camera));
        _camera.Dragged += StopTurning;
        BuildPanels();
    }

    public LabState.HangarState State => new(_edition.Key, (int)_act, _camera.View, _camera.AutoTurn, _clip, _other?.Key ?? "", _panel);

    public void Restore(LabState.HangarState state)
    {
        if (_catalog.Find(state.Unit) is not { } edition) return;
        Show(edition);
        if (_catalog.Find(state.Other) is { } other) CompareWith(other);
        var act = (Act)state.Act;
        if (act == Act.Clip && RawView.Clips(_edition.Key).Contains(state.Clip)) Play(act, state.Clip);
        else if (_acts.TryGetValue(act, out var button) && button.Visible) Play(act);
        OpenPanel(state.Panel);
        _camera.View = state.View;
        _camera.AutoTurn = state.AutoTurn;
        _autoTurn.SetPressedNoSignal(state.AutoTurn);
    }

    public override void _Ready()
    {
        Show(_catalog.Find(Automation.Argument("--boneco=")) ?? _edition);
        if (!Automation.Running) return;
        if (_catalog.Find(Automation.Argument("--comparar=")) is { } other) CompareWith(other);
        if (Automation.Argument("--clipe=") is { } clip) Play(Act.Clip, clip);
        if (Automation.Argument("--ato=") is { } act) Play((Act)int.Parse(act));
        if (Automation.Argument("--painel=") is { } panel) OpenPanel(panel);
        var args = OS.GetCmdlineUserArgs();
        if (args.Contains("--ficha-cheia")) OpenSheet();
        if (args.Contains("--regua")) ShowRuler(true);
        if (args.Contains("--distancia-jogo")) GameView();
    }

    /// <summary>Abre um boneco, no atual ou em uma versão.</summary>
    public void Show(Edition edition)
    {
        bool same = edition.Figure == _edition.Figure && _actor != null;
        if (!same) (_other, _act, _clip) = (null, Act.Idle, "");
        if (_other == edition) _other = null;
        _edition = edition;
        // A versão pode não ter a animação que estava tocando.
        if (_act == Act.Clip && !RawView.Clips(edition.Key).Contains(_clip)) (_act, _clip) = (Act.Idle, "");
        Cast(!same);
        FillPanels();
        if (!same) OpenPanel("resumo");
    }

    private void CompareWith(Edition? other)
    {
        _other = other == _edition ? null : other;
        Cast(true);
        FillPanels();
        OpenPanel(_other != null ? "comparar" : _panel == "comparar" ? "resumo" : _panel);
    }

    /// <summary>Põe em cena quem está escolhido.</summary>
    private void Cast(bool frame)
    {
        _actor?.QueueFree();
        _rival?.QueueFree();
        _rival = null;
        var look = new TeamLook(Palette.SquadColor(_player.SquadColor));
        AddChild(_actor = new StageActor(_edition, look, _effects));
        if (_other != null) AddChild(_rival = new StageActor(_other, new TeamLook(Palette.Teams[1]), _effects));
        Play(_act, _clip);
        Arrange(frame);
    }

    private void Play(Act act, string clip = "")
    {
        (_act, _clip) = (act, clip);
        _effects.Clear();
        _actor.Play(act, clip);
        // Quem não tem a mesma animação fica parado; quem não faz a mesma ação, idem.
        if (_rival != null)
        {
            if (act != Act.Clip) _rival.Play(act);
            else if (RawView.Clips(_other!.Key).Contains(clip)) _rival.Play(act, clip);
            else _rival.Play(Act.Idle);
        }
        Place();
        MarkAction();
    }

    /// <summary>Distribui quem está no palco e enquadra.</summary>
    private void Arrange(bool frame)
    {
        float Half(StageActor actor) => actor.Measure().Size is var s ? Mathf.Max(s.X, s.Z) / 2 : 1;
        float mine = Half(_actor), theirs = _rival == null ? 0 : Half(_rival), size = Mathf.Max(_actor.Size, _rival?.Size ?? 0);
        _gap = _rival == null ? 0 : (mine + theirs) / 2 + 0.25f;
        _rulerAt = (_rival == null ? mine : _gap + theirs) + 0.9f;
        float wide = Mathf.Max(_rival == null ? 0 : _gap + Mathf.Max(mine, theirs), _ruler == null ? 0 : _rulerAt + 0.6f);
        if (_ruler != null) size = Mathf.Max(size, 1.5f);
        _stage.Radius = Mathf.Max(size * 1.25f, wide);
        if (!frame) return;
        float center = Mathf.Max(_actor.CenterHeight, _rival?.CenterHeight ?? 0);
        if (_ruler != null) center = Mathf.Max(center, 1.1f);
        // Mira abaixo do centro: o boneco sobe na tela e não fica atrás dos botões.
        _camera.Fit(Vector3.Up * (center * 0.85f - size * 0.35f), Mathf.Max(size * 4.9f, wide * 3.7f));
        _gameView = false;
        _gameButton.SetPressedNoSignal(false);
    }

    /// <summary>Lado a lado na tela, de onde quer que se olhe.</summary>
    private void Place()
    {
        Vector3 right = _camera.Right;
        _actor.Spot = -right * _gap;
        if (_rival != null) _rival.Spot = right * _gap;
        if (_ruler != null) _ruler.Position = right * _rulerAt;
    }

    private void StopTurning()
    {
        _camera.AutoTurn = false;
        _autoTurn.SetPressedNoSignal(false);
    }

    private void GameView()
    {
        _gameView = !_gameView;
        _gameButton.SetPressedNoSignal(_gameView);
        if (_gameView) _camera.LookFromAfar(GamePitch, GameDistance);
        else _camera.LookFrom(35, 14);
    }

    /// <summary>Uma vara marcada de meio em meio metro.</summary>
    private void ShowRuler(bool on)
    {
        _ruler?.QueueFree();
        _ruler = null;
        _rulerButton.SetPressedNoSignal(on);
        if (on)
        {
            AddChild(_ruler = new Node3D());
            _ruler.AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.012f, BottomRadius = 0.012f, Height = 2 }, Position = Vector3.Up,
                MaterialOverride = new StandardMaterial3D { AlbedoColor = Palette.Highlight, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
            for (int i = 0; i <= 4; i++)
            {
                _ruler.AddChild(new Label3D
                {
                    Text = $"{Format.Number(i * 0.5f)} m", FontSize = 40, PixelSize = 0.0032f, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                    Position = new Vector3(0, i * 0.5f, 0), Offset = new Vector2(200, 0), Modulate = Palette.Highlight, NoDepthTest = true,
                });
            }
        }
        Arrange(true);
        Place();
    }

    public override void _Process(double delta)
    {
        float dt = _paused ? 0 : Mathf.Min((float)delta, 0.1f) * _speed;
        _effects.Speed = _paused ? 0 : _speed;
        Place();
        foreach (var actor in (StageActor?[])[_actor, _rival])
        {
            if (actor == null) continue;
            if (actor.Raw is { } raw) raw.Loop = _loop;
            actor.Advance(dt);
        }
        _stage.Walked = _actor.Walked;
        ShowTime();
    }
}
