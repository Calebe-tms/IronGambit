using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>Recursos, ondas, vida do núcleo, botões de construção e avisos sobre o campo.</summary>
public partial class SurvivalHud : CanvasLayer
{
    private readonly StructureDef[] _defs;
    private readonly Camera3D _camera;
    private readonly Survival _game;
    private readonly Dictionary<string, Button> _buttons = [];
    private readonly Dictionary<float, Button> _speeds = [];
    private readonly Label _metal = Text(28), _energy = Text(28), _army = Text(18), _wave = Text(24), _hint = Text(20), _fps = Text(16),
        _title = Text(48), _summary = Text(22);
    private readonly ProgressBar _core = new() { CustomMinimumSize = new Vector2(420, 22), ShowPercentage = false };
    private readonly Control _bars = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
    private readonly PanelContainer _result, _guide;
    private string? _picked, _hover;
    private string _problem = "";

    public event Action<string?>? Picked;
    public event Action<float>? SpeedChosen;
    public event Action? Restart;
    public event Action<bool>? GuideToggled;

    public SurvivalHud(StructureDef[] defs, RtsCamera camera, Survival game)
    {
        (_defs, _camera, _game) = (defs, camera, game);
        var root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);
        _bars.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _bars.Draw += DrawOverField;
        root.AddChild(_bars);

        var resources = Ui.Column(2);
        resources.Position = new Vector2(20, 14);
        resources.AddChild(_metal);
        resources.AddChild(_energy);
        resources.AddChild(_army);
        root.AddChild(resources);
        _metal.AddThemeColorOverride("font_color", Ui.Highlight);

        var top = Ui.Column(4);
        top.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        top.GrowHorizontal = Control.GrowDirection.Both;
        top.OffsetTop = 14;
        root.AddChild(top);
        _wave.HorizontalAlignment = HorizontalAlignment.Center;
        top.AddChild(_wave);
        _core.MaxValue = game.Core.Def.MaxHp;
        _core.AddThemeStyleboxOverride("fill", Ui.Box(Main.TeamColors[0]));
        _core.AddThemeStyleboxOverride("background", Ui.Box(new Color(0, 0, 0, 0.6f)));
        top.AddChild(_core);

        _fps.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft);
        _fps.GrowVertical = Control.GrowDirection.Begin;
        _fps.OffsetLeft = 16;
        _fps.OffsetBottom = -12;
        root.AddChild(_fps);

        var bottom = Ui.Column(8);
        bottom.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
        bottom.GrowHorizontal = Control.GrowDirection.Both;
        bottom.GrowVertical = Control.GrowDirection.Begin;
        bottom.OffsetBottom = -18;
        root.AddChild(bottom);
        _hint.HorizontalAlignment = HorizontalAlignment.Center;
        bottom.AddChild(_hint);
        var bar = Ui.Row(6);
        bar.Alignment = BoxContainer.AlignmentMode.Center;
        bottom.AddChild(bar);
        for (int i = 0; i < defs.Length; i++) _buttons[defs[i].Id] = Card(bar, $"{(i + 1) % 10}  {defs[i].Name}\n{defs[i].Cost}", defs[i].Id);
        _buttons[BuildCursor.Sell] = Card(bar, "X  Vender\n50%", BuildCursor.Sell);

        var minimap = new Minimap(game.Map, camera, 260) { Battle = game };
        minimap.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomRight);
        minimap.GrowHorizontal = minimap.GrowVertical = Control.GrowDirection.Begin;
        minimap.OffsetRight = minimap.OffsetBottom = -12;
        root.AddChild(minimap);

        var speeds = Ui.Row(6);
        speeds.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        speeds.GrowHorizontal = Control.GrowDirection.Begin;
        speeds.OffsetRight = -16;
        speeds.OffsetTop = 14;
        root.AddChild(speeds);
        foreach (var (label, speed) in ((string, float)[])[("II", 0), ("1x", 1), ("2x", 2), ("4x", 4)])
        {
            var button = Ui.Push(label, () => SpeedChosen?.Invoke(speed));
            button.ToggleMode = true;
            button.CustomMinimumSize = new Vector2(52, 44);
            speeds.AddChild(_speeds[speed] = button);
        }
        speeds.AddChild(Ui.Push("Guia [F1]", ToggleGuide));
        speeds.AddChild(Ui.Push("Menu", Menu.Open));

        (_result, var content) = Centered(520);
        foreach (var label in (Label[])[_title, _summary])
        {
            label.HorizontalAlignment = HorizontalAlignment.Center;
            content.AddChild(label);
        }
        content.AddChild(Ui.Primary("Jogar de novo", () => Restart?.Invoke()));
        content.AddChild(Ui.Push("Menu", Menu.Open));
        root.AddChild(_result);
        root.AddChild(_guide = BuildGuide());
    }

    private static (PanelContainer, VBoxContainer) Centered(int width)
    {
        var (panel, content) = Ui.Panel(width);
        panel.Visible = false;
        panel.SetAnchorsPreset(Control.LayoutPreset.Center);
        panel.GrowHorizontal = panel.GrowVertical = Control.GrowDirection.Both;
        panel.AddThemeStyleboxOverride("panel", Ui.Box(new Color(0.08f, 0.09f, 0.11f, 0.96f)));
        return (panel, content);
    }

    private PanelContainer BuildGuide()
    {
        var (panel, content) = Centered(960);
        content.AddChild(Ui.Text("Sobrevivência", 30));
        content.AddChild(Ui.Text($"Sobreviva a {Survival.WaveCount} ondas. Os coletores buscam metal sozinhos; suas tropas atacam sozinhas.\n"
            + "Sem nada escolhido, clique numa fábrica ou torre para desligar, ou num bunker para esvaziar e fechar.", 18));
        foreach (var def in _defs)
        {
            var name = Ui.Text($"{def.Name}  ·  {def.Cost} de metal", 20);
            name.AddThemeColorOverride("font_color", Ui.Highlight);
            content.AddChild(name);
            content.AddChild(Ui.Text(def.Hint, 16));
        }
        content.AddChild(Ui.Primary("Voltar ao jogo [F1]", ToggleGuide));
        return panel;
    }

    public bool GuideOpen => _guide.Visible;

    public void ToggleGuide()
    {
        _guide.Visible = !_guide.Visible;
        GuideToggled?.Invoke(_guide.Visible);
    }

    private Button Card(Node parent, string text, string id)
    {
        var button = Ui.Toggle(text, null, false, () => Picked?.Invoke(id));
        button.CustomMinimumSize = new Vector2(108, 68);
        button.AddThemeFontSizeOverride("font_size", 18);
        button.MouseEntered += () => _hover = id;
        button.MouseExited += () => { if (_hover == id) _hover = null; };
        parent.AddChild(button);
        return button;
    }

    public void ShowSpeed(float speed)
    {
        foreach (var (value, button) in _speeds) button.SetPressedNoSignal(value == speed);
    }

    public void ShowPicked(string? id, string problem)
    {
        (_picked, _problem) = (id, problem);
        foreach (var (key, button) in _buttons) button.SetPressedNoSignal(key == id);
    }

    public void Refresh()
    {
        _metal.Text = $"Metal  {_game.Metal}";
        bool short_ = _game.EnergyDemand > _game.EnergySupply;
        _energy.Text = $"Energia  {_game.EnergyDemand} / {_game.EnergySupply}" + (short_ ? $"  (a {_game.Efficiency:P0})" : "");
        _energy.AddThemeColorOverride("font_color", short_ ? new Color("ff6a50") : new Color("7fd0ff"));
        _army.Text = $"Tropas {_game.Troops}/{Survival.MaxTroops}  ·  coletores {_game.Collectors}";
        _core.Value = Math.Max(0, _game.Core.Hp);
        _wave.Text = _game.Wave >= Survival.WaveCount ? $"Última onda: restam {_game.EnemiesLeft} inimigos"
            : $"Onda {_game.Wave + 1}/{Survival.WaveCount} em {(int)Math.Ceiling(_game.NextWaveIn * Battle.Dt)}s  ·  vem {From()}"
                + (_game.EnemiesLeft > 0 ? $"  ·  {_game.EnemiesLeft} inimigos em campo" : "");
        foreach (var def in _defs) _buttons[def.Id].Modulate = _game.Metal >= def.Cost ? Colors.White : new Color(1, 1, 1, 0.5f);
        var chosen = _defs.FirstOrDefault(d => d.Id == _picked);
        var hovered = _defs.FirstOrDefault(d => d.Id == _hover);
        _hint.Text = hovered != null ? $"{hovered.Name}  ({hovered.Cost} de metal)\n{hovered.Hint}"
            : _hover == BuildCursor.Sell ? "Vende uma construção sua por metade do preço."
            : _problem != "" ? _problem
            : chosen != null ? chosen.Hint
            : _picked == null && _game.Wave == 0 ? "Os coletores já estão buscando metal. Ligue geradores à rede, construa fábricas e encha os bunkers.\nF1 abre o guia." : "";
        _fps.Text = $"{Engine.GetFramesPerSecond():F0} FPS  ·  {TimeSpan.FromSeconds(_game.Tick * Battle.Dt):mm\\:ss}\n"
            + "Mouse na borda move · roda zoom\nbotão direito gira · H sua base";
        _bars.QueueRedraw();
    }

    private string From()
    {
        string[] names = ["do leste", "do sudeste", "do sul", "do sudoeste", "do oeste", "do noroeste", "do norte", "do nordeste"];
        return string.Join(" e ", _game.NextEntries.Select(entry => entry - _game.Core.Pos).Select(e => names[Mathf.PosMod(Mathf.RoundToInt(MathF.Atan2(e.Y, e.X) / (Mathf.Pi / 4)), 8)]));
    }

    public void ShowResult()
    {
        if (_result.Visible) return;
        bool won = _game.Winner == Survival.Player;
        _title.Text = won ? "Você sobreviveu" : "A base caiu";
        _title.AddThemeColorOverride("font_color", Main.TeamColors[_game.Winner].Lightened(0.4f));
        _summary.Text = $"{TimeSpan.FromSeconds(_game.Tick * Battle.Dt):mm\\:ss}, onda {_game.Wave} de {Survival.WaveCount}";
        _result.Visible = true;
    }

    /// <summary>Barras de vida, vagas dos bunkers e o que está parado.</summary>
    private void DrawOverField()
    {
        Bars.Draw(_bars, _camera, _game);
        var font = ThemeDB.FallbackFont;
        foreach (var u in _game.Units)
        {
            if (u is not { Alive: true, BuildLeft: 0, Structure: { } s }) continue;
            bool idle = s.Energy < 0 && !_game.Powered(u);
            string? text = _game.SwitchedOff(u) ? (s.Slots > 0 ? "FECHADO" : "DESLIGADO")
                : idle ? "SEM ENERGIA" : s.Slots > 0 ? $"{_game.SlotsUsed(u)}/{s.Slots}" : null;
            if (text == null) continue;
            var at = new Vector3(u.Pos.X, Bars.Height(u) + 0.6f, u.Pos.Y);
            if (_camera.IsPositionBehind(at)) continue;
            Vector2 screen = _camera.UnprojectPosition(at) - new Vector2(60, 0);
            _bars.DrawStringOutline(font, screen, text, HorizontalAlignment.Center, 120, 17, 6, Colors.Black);
            _bars.DrawString(font, screen, text, HorizontalAlignment.Center, 120, 17, idle ? new Color("ff6a50") : Colors.White);
        }
    }

    private static Label Text(int size)
    {
        var label = Ui.Text("", size);
        label.AddThemeConstantOverride("outline_size", 8);
        label.AddThemeColorOverride("font_outline_color", Colors.Black);
        return label;
    }
}
