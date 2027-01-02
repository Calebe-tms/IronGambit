using System;
using System.Collections.Generic;
using Godot;

namespace IronGambit;

/// <summary>Peças de interface usadas nas telas do laboratório.</summary>
public static class Ui
{
    public static VBoxContainer Column(int gap = 8) => Spaced(new VBoxContainer(), gap);

    public static HBoxContainer Row(int gap = 8) => Spaced(new HBoxContainer(), gap);

    /// <summary>A aparência de todas as telas. Mexe no tema padrão porque um CanvasLayer não herda o da janela.</summary>
    public static void ApplyTheme()
    {
        var theme = ThemeDB.GetDefaultTheme();
        StyleBoxFlat Plate(Color color, Color border, int width = 1)
        {
            var box = Box(color);
            box.BorderColor = border;
            box.SetBorderWidthAll(width);
            box.SetCornerRadiusAll(6);
            (box.ContentMarginLeft, box.ContentMarginRight) = (12, 12);
            return box;
        }
        var panel = Plate(Palette.Panel, Palette.Border);
        panel.SetContentMarginAll(0);
        theme.SetStylebox("panel", "PanelContainer", panel);
        foreach (string kind in (string[])["Button", "OptionButton"])
        {
            theme.SetStylebox("normal", kind, Plate(Palette.Button, Palette.ButtonBorder));
            theme.SetStylebox("hover", kind, Plate(Palette.ButtonHover, Palette.ButtonBorderHover));
            theme.SetStylebox("pressed", kind, Plate(Palette.ButtonDown, Palette.ButtonBorderHover));
            theme.SetStylebox("disabled", kind, Plate(Palette.ButtonOff, Palette.ButtonBorderOff));
            theme.SetStylebox("focus", kind, new StyleBoxEmpty());
        }
        theme.SetStylebox("normal", "LineEdit", Plate(Palette.Field, Palette.ButtonBorder));
        theme.SetStylebox("focus", "LineEdit", Plate(Palette.Field, Palette.Highlight));
        theme.SetStylebox("background", "ProgressBar", Box(Palette.Well));
    }

    /// <summary>Texto secundário, que quebra a linha no espaço que tiver.</summary>
    public static Label Note(string text, int size = 15)
    {
        var label = Text(text, size);
        label.Modulate = Palette.Faint;
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return label;
    }

    public static Label Title(string text)
    {
        var label = Text(text.ToUpper(), 14);
        label.Modulate = Palette.Faint;
        return label;
    }

    /// <summary>Etiqueta colorida.</summary>
    public static Label Tag(string text, Color color, int size = 14)
    {
        var label = Text(text, size);
        label.AddThemeColorOverride("font_color", color);
        var box = Box(color with { A = 0.14f });
        (box.ContentMarginLeft, box.ContentMarginRight, box.ContentMarginTop, box.ContentMarginBottom) = (9, 9, 2, 2);
        label.AddThemeStyleboxOverride("normal", box);
        label.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
        return label;
    }

    public static Button Small(Button button, int height = 38, int size = 16)
    {
        button.CustomMinimumSize = new Vector2(button.CustomMinimumSize.X, height);
        button.AddThemeFontSizeOverride("font_size", size);
        return button;
    }

    /// <summary>Lista de escolha; <paramref name="picked"/> recebe a posição.</summary>
    public static OptionButton Options(IEnumerable<string> names, int selected, Action<int> picked)
    {
        var options = new OptionButton { FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 42), ClipText = true };
        options.AddThemeFontSizeOverride("font_size", 17);
        foreach (string name in names) options.AddItem(name);
        options.Select(selected);
        options.ItemSelected += index => picked((int)index);
        return options;
    }

    /// <summary>Área que rola só para baixo; devolve a coluna do conteúdo.</summary>
    public static (ScrollContainer Scroll, VBoxContainer Content) Scrolling(int gap = 8)
    {
        var scroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsVertical = Control.SizeFlags.ExpandFill, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        var margin = new MarginContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        margin.AddThemeConstantOverride("margin_right", 12);
        scroll.AddChild(margin);
        var content = Column(gap);
        margin.AddChild(content);
        return (scroll, content);
    }

    public static void Clear(Node parent)
    {
        foreach (var child in parent.GetChildren())
        {
            parent.RemoveChild(child);
            child.QueueFree();
        }
    }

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
        var chosen = Box(Palette.ButtonChosen);
        chosen.BorderColor = Palette.Highlight;
        chosen.SetBorderWidthAll(3);
        // A mesma margem do botão solto, para o texto não pular ao escolher.
        (chosen.ContentMarginLeft, chosen.ContentMarginRight) = (12, 12);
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
        foreach (var (state, color) in ((string, Color)[])[("normal", Palette.Highlight), ("hover", Palette.Highlight.Lightened(0.3f)), ("pressed", Palette.Highlight.Darkened(0.2f))])
            button.AddThemeStyleboxOverride(state, Box(color));
        foreach (string state in (string[])["font_color", "font_hover_color", "font_pressed_color"])
            button.AddThemeColorOverride(state, Palette.OnHighlight);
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
