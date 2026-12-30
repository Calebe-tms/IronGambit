using System;
using Godot;

namespace IronGambit;

/// <summary>Peças de interface usadas nas telas do laboratório.</summary>
public static class Ui
{
    public static readonly Color Highlight = new("ffd23c");

    public static VBoxContainer Column(int gap = 8) => Spaced(new VBoxContainer(), gap);

    public static HBoxContainer Row(int gap = 8) => Spaced(new HBoxContainer(), gap);

    private static T Spaced<T>(T box, int gap) where T : BoxContainer
    {
        box.AddThemeConstantOverride("separation", gap);
        return box;
    }

    /// <summary>Painel com margem interna; devolve a coluna onde o conteúdo entra.</summary>
    public static (PanelContainer Panel, VBoxContainer Content) Panel(int width)
    {
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(width, 0) };
        var margin = new MarginContainer();
        foreach (string side in (string[])["left", "right", "top", "bottom"]) margin.AddThemeConstantOverride($"margin_{side}", 14);
        panel.AddChild(margin);
        var content = Column();
        margin.AddChild(content);
        return (panel, content);
    }

    public static Label Text(string text, int size = 18)
    {
        var label = new Label { Text = text };
        label.AddThemeFontSizeOverride("font_size", size);
        return label;
    }

    /// <summary>Botão que fica marcado; em um grupo, só um por vez.</summary>
    public static Button Toggle(string text, ButtonGroup? group, bool pressed, Action action)
    {
        var button = Push(text, action);
        (button.ToggleMode, button.ButtonGroup) = (true, group);
        button.SetPressedNoSignal(pressed);
        // Moldura clara: o escolhido precisa ser visto de relance.
        var chosen = Box(new Color(0.1f, 0.1f, 0.1f, 0.9f));
        chosen.BorderColor = Highlight;
        chosen.SetBorderWidthAll(3);
        button.AddThemeStyleboxOverride("pressed", chosen);
        button.AddThemeStyleboxOverride("hover_pressed", chosen);
        return button;
    }

    /// <summary>Marca o botão sem acionar nada e desmarca os outros do grupo.</summary>
    public static void Mark(Button button)
    {
        foreach (var other in button.ButtonGroup.GetButtons()) other.SetPressedNoSignal(other == button);
    }

    public static Button TeamToggle(string text, Color color, ButtonGroup group, bool pressed, Action action)
    {
        var button = Toggle(text, group, pressed, action);
        foreach (string state in (string[])["font_color", "font_pressed_color", "font_hover_color", "font_hover_pressed_color"])
            button.AddThemeColorOverride(state, color.Lightened(0.35f));
        return button;
    }

    public static Button Push(string text, Action action)
    {
        // Sem foco: senão a barra de espaço acionaria o último botão clicado.
        var button = new Button { Text = text, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 46) };
        button.AddThemeFontSizeOverride("font_size", 20);
        button.Pressed += action;
        return button;
    }

    /// <summary>O botão principal da tela.</summary>
    public static Button Primary(string text, Action action)
    {
        var button = Push(text, action);
        button.CustomMinimumSize = new Vector2(0, 64);
        foreach (var (state, color) in ((string, Color)[])[("normal", Highlight), ("hover", Highlight.Lightened(0.3f)), ("pressed", Highlight.Darkened(0.2f))])
            button.AddThemeStyleboxOverride(state, Box(color));
        foreach (string state in (string[])["font_color", "font_hover_color", "font_pressed_color"])
            button.AddThemeColorOverride(state, new Color("1a1a1a"));
        return button;
    }

    public static StyleBoxFlat Box(Color color)
    {
        var box = new StyleBoxFlat { BgColor = color };
        box.SetCornerRadiusAll(4);
        box.SetContentMarginAll(5);
        return box;
    }
}
