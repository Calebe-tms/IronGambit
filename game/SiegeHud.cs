using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>Metal, ondas, vida dos núcleos, botões de construção e barras de vida sobre o campo.</summary>
public partial class SiegeHud : CanvasLayer
{
    private readonly StructureDef[] _defs;
    private readonly Camera3D _camera;
    private readonly Dictionary<string, Button> _buttons = [];
    private readonly Dictionary<float, Button> _speeds = [];
    private readonly Label _money = Text(30), _wave = Text(22), _center = Text(18), _hint = Text(20), _fps = Text(16), _title = Text(48), _summary = Text(22);
    private readonly ProgressBar[] _cores = new ProgressBar[2];
    private readonly Control _bars = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
    private readonly PanelContainer _result;
    private Siege _siege = null!;
    private string? _picked, _hover;
    private Minimap _minimap = null!;
    private PanelContainer _guide = null!;
    private string _problem = "";

    public event Action<string?>? Picked;
    public event Action<float>? SpeedChosen;
    public event Action? Restart;
    /// <summary>O guia abriu ou fechou; o jogo pausa enquanto ele é lido.</summary>
    public event Action<bool>? GuideToggled;

    public SiegeHud(StructureDef[] defs, RtsCamera camera, MapDef map, StructureDef core)
    {
        (_defs, _camera) = (defs, camera);
        var root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);
        _bars.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _bars.Draw += DrawBars;
        root.AddChild(_bars);

        // Topo: núcleo azul, ondas e centro, núcleo vermelho.
        var top = Ui.Row(32);
        top.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        top.GrowHorizontal = Control.GrowDirection.Both;
        top.OffsetTop = 16;
        root.AddChild(top);
        var middle = Ui.Column(0);
        middle.CustomMinimumSize = new Vector2(420, 0);
        foreach (var label in (Label[])[_wave, _center])
        {
            label.HorizontalAlignment = HorizontalAlignment.Center;
            middle.AddChild(label);
        }
        for (int t = 0; t < 2; t++)
        {
            var column = Ui.Column(4);
            var name = Text(20);
            name.Text = t == 0 ? "Seu núcleo" : "Núcleo inimigo";
            name.HorizontalAlignment = t == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            column.AddChild(name);
            _cores[t] = new ProgressBar
            {
                CustomMinimumSize = new Vector2(380, 22), ShowPercentage = false,
                FillMode = (int)(t == 0 ? ProgressBar.FillModeEnum.BeginToEnd : ProgressBar.FillModeEnum.EndToBegin),
            };
            _cores[t].AddThemeStyleboxOverride("fill", Ui.Box(Main.TeamColors[t]));
            _cores[t].AddThemeStyleboxOverride("background", Ui.Box(new Color(0, 0, 0, 0.6f)));
            column.AddChild(_cores[t]);
            top.AddChild(column);
            if (t == 0) top.AddChild(middle);
        }

        _fps.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft);
        _fps.GrowVertical = Control.GrowDirection.Begin;
        _fps.OffsetLeft = 16;
        _fps.OffsetBottom = -12;
        root.AddChild(_fps);

        // Rodapé: aviso, metal e botões.
        var bottom = Ui.Column(8);
        bottom.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
        bottom.GrowHorizontal = Control.GrowDirection.Both;
        bottom.GrowVertical = Control.GrowDirection.Begin;
        bottom.OffsetBottom = -18;
        root.AddChild(bottom);
        foreach (var label in (Label[])[_hint, _money])
        {
            label.HorizontalAlignment = HorizontalAlignment.Center;
            bottom.AddChild(label);
        }
        _money.AddThemeColorOverride("font_color", Ui.Highlight);
        var bar = Ui.Row(8);
        bar.Alignment = BoxContainer.AlignmentMode.Center;
        bottom.AddChild(bar);
        for (int i = 0; i < defs.Length; i++)
            _buttons[defs[i].Id] = Card(bar, $"{i + 1}  {defs[i].Name}\n{defs[i].Cost}", defs[i].Id);
        _buttons[BuildCursor.Sell] = Card(bar, "X  Vender\n50%", BuildCursor.Sell);

        _minimap = new Minimap(map, camera);
        _minimap.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomRight);
        _minimap.GrowHorizontal = _minimap.GrowVertical = Control.GrowDirection.Begin;
        _minimap.OffsetRight = _minimap.OffsetBottom = -12;
        root.AddChild(_minimap);

        var speeds = Ui.Row(6);
        speeds.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        speeds.GrowHorizontal = Control.GrowDirection.Begin;
        speeds.OffsetRight = -16;
        speeds.OffsetTop = 84;
        root.AddChild(speeds);
        foreach (var (label, speed) in ((string, float)[])[("II", 0), ("1x", 1), ("2x", 2), ("4x", 4)])
        {
            var button = Ui.Push(label, () => SpeedChosen?.Invoke(speed));
            button.ToggleMode = true;
            button.CustomMinimumSize = new Vector2(52, 44);
            speeds.AddChild(_speeds[speed] = button);
        }
        speeds.AddChild(Ui.Push("Guia [F1]", ToggleGuide));

        var (panel, content) = Ui.Panel(520);
        _result = panel;
        panel.SetAnchorsPreset(Control.LayoutPreset.Center);
        panel.GrowHorizontal = panel.GrowVertical = Control.GrowDirection.Both;
        panel.AddThemeStyleboxOverride("panel", Ui.Box(new Color(0.08f, 0.09f, 0.11f, 0.94f)));
        foreach (var label in (Label[])[_title, _summary])
        {
            label.HorizontalAlignment = HorizontalAlignment.Center;
            content.AddChild(label);
        }
        content.AddChild(Ui.Primary("Jogar de novo", () => Restart?.Invoke()));
        root.AddChild(panel);
        root.AddChild(_guide = BuildGuide([core, .. defs]));
    }

    private PanelContainer BuildGuide(StructureDef[] all)
    {
        var (panel, content) = Ui.Panel(900);
        panel.Visible = false;
        panel.SetAnchorsPreset(Control.LayoutPreset.Center);
        panel.GrowHorizontal = panel.GrowVertical = Control.GrowDirection.Both;
        panel.AddThemeStyleboxOverride("panel", Ui.Box(new Color(0.08f, 0.09f, 0.11f, 0.96f)));
        content.AddChild(Ui.Text("Como jogar", 30));
        content.AddChild(Ui.Text("Construa na área azul. A cada onda as fábricas soltam robôs que marcham sozinhos até o inimigo.\n"
            + "Destrua o núcleo dele. Dominar o círculo do centro rende mais metal.", 18));
        foreach (var def in all)
        {
            var name = Ui.Text(def.Cost > 0 ? $"{def.Name}  ·  {def.Cost} de metal" : def.Name, 21);
            name.AddThemeColorOverride("font_color", Ui.Highlight);
            content.AddChild(name);
            content.AddChild(Ui.Text(def.Hint, 17));
        }
        content.AddChild(Ui.Primary("Voltar ao jogo [F1]", ToggleGuide));
        return panel;
    }

    public void ToggleGuide()
    {
        _guide.Visible = !_guide.Visible;
        GuideToggled?.Invoke(_guide.Visible);
    }

    public bool GuideOpen => _guide.Visible;

    /// <summary>Ficha da construção sob o mouse: para que serve e os números dela.</summary>
    private static string Describe(StructureDef d)
    {
        var numbers = $"Vida {d.MaxHp}";
        if (d.Armed) numbers += $"  ·  dano {d.Damage}  ·  alcance {d.Range} m";
        if (d.SplashRadius > 0) numbers += "  ·  atinge vários";
        return $"{d.Name}  ({d.Cost} de metal)\n{d.Hint}\n{numbers}  ·  pronta em {d.BuildSeconds}s";
    }

    private Button Card(Node parent, string text, string id)
    {
        var button = Ui.Toggle(text, null, false, () => Picked?.Invoke(id));
        button.CustomMinimumSize = new Vector2(150, 72);
        button.MouseEntered += () => _hover = id;
        button.MouseExited += () => { if (_hover == id) _hover = null; };
        parent.AddChild(button);
        return button;
    }

    public void Reset(Siege siege)
    {
        _siege = siege;
        _minimap.Siege = siege;
        _result.Visible = false;
        _guide.Visible = false;
        for (int t = 0; t < 2; t++) _cores[t].MaxValue = siege.Core(t).Def.MaxHp;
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
        for (int t = 0; t < 2; t++) _cores[t].Value = Math.Max(0, _siege.Core(t).Hp);
        int seconds = (int)Math.Ceiling(_siege.NextWaveIn * Battle.Dt);
        _wave.Text = $"Onda {_siege.Wave + 1} em {seconds}s";
        _center.Text = _siege.CenterOwner switch
        {
            0 => $"Centro é seu: +{Siege.CenterIncome} por onda",
            1 => "Centro é do inimigo",
            _ => "Centro livre: domine para ganhar mais metal",
        };
        _money.Text = $"Metal {_siege.Money(0)}   (+{_siege.Income(0)} por onda)";
        foreach (var def in _defs)
            _buttons[def.Id].Modulate = _siege.Money(0) >= def.Cost ? Colors.White : new Color(1, 1, 1, 0.5f);
        var chosen = _defs.FirstOrDefault(d => d.Id == _picked);
        var hovered = _defs.FirstOrDefault(d => d.Id == _hover);
        _hint.Text = hovered != null ? Describe(hovered)
            : _hover == BuildCursor.Sell ? "Vende uma construção sua por metade do preço (menos, se estiver danificada)."
            : _problem != "" ? _problem
            : chosen != null ? chosen.Hint
            : _picked == null && _siege.Wave == 0 ? "Construa fábricas: a cada onda elas soltam robôs que marcham até o inimigo.\nPasse o mouse nos botões para saber o que cada um faz, ou aperte F1." : "";
        _fps.Text = $"{Engine.GetFramesPerSecond():F0} FPS  ·  {TimeSpan.FromSeconds(_siege.Tick * Battle.Dt):mm\\:ss}\n"
            + "WASD mover · roda zoom\nbotão direito girar\nH sua base · Esc cancelar";
        _bars.QueueRedraw();
    }

    public void ShowResult()
    {
        if (_result.Visible) return;
        _title.Text = _siege.Winner switch { 0 => "Vitória", 1 => "Derrota", _ => "Empate" };
        _title.AddThemeColorOverride("font_color", _siege.Winner == Battle.Draw ? Colors.White : Main.TeamColors[_siege.Winner].Lightened(0.4f));
        _summary.Text = $"{TimeSpan.FromSeconds(_siege.Tick * Battle.Dt):mm\\:ss}, {_siege.Wave} ondas";
        _result.Visible = true;
    }

    /// <summary>Barra de vida em quem está ferido e barra de obra no que está sendo montado.</summary>
    private void DrawBars()
    {
        if (_siege == null) return;
        foreach (var u in _siege.Units)
        {
            bool building = u.BuildLeft > 0;
            if (!u.Alive || (u.Hp >= u.Def.MaxHp && !building) || u.Def.Id == "swarm") continue;
            float height = u.Structure != null ? StructureModels.Get(u.Structure).Height + 0.6f : u.Def.Id == "giant" ? 6.5f : 3.4f;
            var at = new Vector3(u.Pos.X, height, u.Pos.Y);
            if (_camera.IsPositionBehind(at)) continue;
            Vector2 screen = _camera.UnprojectPosition(at);
            float width = u.Structure != null ? 56 : 40;
            float part = building ? 1 - u.BuildLeft / (u.Structure!.BuildSeconds * Battle.TicksPerSecond) : Math.Clamp(u.Hp / u.Def.MaxHp, 0, 1);
            var corner = screen - new Vector2(width / 2, 0);
            _bars.DrawRect(new Rect2(corner - Vector2.One, new Vector2(width + 2, 8)), new Color(0, 0, 0, 0.7f));
            _bars.DrawRect(new Rect2(corner, new Vector2(width * part, 6)), building ? Ui.Highlight : Main.TeamColors[u.Team].Lightened(0.25f));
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
