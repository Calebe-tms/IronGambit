using System;
using System.Collections.Generic;
using Godot;

namespace IronGambit;

/// <summary>Placar, FPS e botões de controle da batalha.</summary>
public partial class Hud : CanvasLayer
{
    private readonly Label _status = Text(28), _fps = Text(22);
    private readonly HBoxContainer _bar = new();
    private readonly Dictionary<float, Button> _speeds = [];

    public event Action<float>? SpeedChosen;
    public event Action? Repeat, Next, SceneToggled, LabChosen;
    private readonly Button _scene;

    public Hud()
    {
        var root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);

        _status.Position = new Vector2(32, 24);
        root.AddChild(_status);
        _fps.HorizontalAlignment = HorizontalAlignment.Right;
        _fps.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        _fps.OffsetLeft = -232;
        _fps.OffsetRight = -32;
        _fps.OffsetTop = 24;
        root.AddChild(_fps);

        _bar.AddThemeConstantOverride("separation", 10);
        _bar.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
        _bar.GrowHorizontal = Control.GrowDirection.Both;
        _bar.GrowVertical = Control.GrowDirection.Begin;
        _bar.OffsetBottom = -28;
        root.AddChild(_bar);
        foreach (var (label, speed) in ((string, float)[])[("Pausar [Espaço]", 0), ("1x", 1), ("2x", 2), ("4x", 4)])
        {
            var button = AddButton(label, () => SpeedChosen?.Invoke(speed));
            button.ToggleMode = true;
            _speeds[speed] = button;
        }
        AddButton("Repetir [R]", () => Repeat?.Invoke());
        AddButton("Nova batalha [N]", () => Next?.Invoke());
        AddButton("Laboratório [L]", () => LabChosen?.Invoke());
        _scene = AddButton("", () => SceneToggled?.Invoke());
    }

    public void ShowSpeed(float speed)
    {
        foreach (var (value, button) in _speeds) button.SetPressedNoSignal(value == speed);
    }

    /// <summary>Nome da batalha que o botão vai abrir.</summary>
    public void ShowNextScene(string name) => _scene.Text = $"{name} [T]";

    public void ShowStatus(string text)
    {
        if (_status.Text != text) _status.Text = text;
        _fps.Text = $"{Engine.GetFramesPerSecond():F0} FPS";
    }

    private Button AddButton(string label, Action action)
    {
        // Sem foco: senão a barra de espaço acionaria o último botão clicado.
        var button = new Button { Text = label, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(64, 48) };
        button.AddThemeFontSizeOverride("font_size", 20);
        button.Pressed += action;
        _bar.AddChild(button);
        return button;
    }

    private static Label Text(int size)
    {
        var label = new Label();
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeConstantOverride("outline_size", 8);
        label.AddThemeColorOverride("font_outline_color", Colors.Black);
        return label;
    }
}
