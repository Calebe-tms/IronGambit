using System;
using System.Collections.Generic;
using Godot;

namespace IronGambit;

/// <summary>Campos, escolhas e medidores.</summary>
public static partial class Ui
{
    /// <summary>Campo de texto; Enter devolve o teclado à tela.</summary>
    public static LineEdit Input(string placeholder, Action<string> changed, string text = "")
    {
        var input = new LineEdit { PlaceholderText = placeholder, Text = text, CustomMinimumSize = new Vector2(0, 42) };
        input.TextChanged += value => changed(value);
        input.TextSubmitted += _ => input.ReleaseFocus();
        return input;
    }

    /// <summary>Campo de busca, com o botão de limpar.</summary>
    public static LineEdit Search(string placeholder, Action<string> changed)
    {
        var input = Input(placeholder, changed);
        input.ClearButtonEnabled = true;
        return input;
    }

    /// <summary>Botão de ligar e desligar.</summary>
    public static Button Switch(string text, bool on, Action<bool> changed)
    {
        Button button = null!;
        return button = Toggle(text, null, on, () => changed(button.ButtonPressed));
    }

    /// <summary>Uma linha de botões em que só um fica escolhido.</summary>
    /// <param name="height">0 usa o tamanho normal.</param>
    public static HBoxContainer Choices<T>(IEnumerable<(string Text, T Value)> options, T current, Action<T> picked, int height = 0, int size = 16, bool stretch = true)
    {
        var row = Row();
        var group = new ButtonGroup();
        foreach (var (text, value) in options)
        {
            var button = Toggle(text, group, EqualityComparer<T>.Default.Equals(value, current), () => picked(value));
            if (height > 0) Small(button, height, size);
            if (stretch) button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            row.AddChild(button);
        }
        return row;
    }

    /// <summary>A velocidade do tempo, sempre começando em 1x; 0 é a pausa.</summary>
    public static HBoxContainer Speeds(float[] speeds, Action<float> picked, int height = 0, int size = 16, bool stretch = true) =>
        Choices(Array.ConvertAll(speeds, s => (s == 0 ? "II" : $"{Sim.Format.Number(s)}x", s)), 1f, picked, height, size, stretch);

    /// <summary>Uma quantidade no meio, com os botões de tirar à esquerda e os de pôr à direita.</summary>
    public static HBoxContainer Stepper(Label count, int[] steps, Action<int> changed)
    {
        var row = Row();
        count.CustomMinimumSize = new Vector2(48, 0);
        count.HorizontalAlignment = HorizontalAlignment.Center;
        foreach (int step in steps)
        {
            if (step > 0 && count.GetParent() == null) row.AddChild(count);
            var button = Push(step.ToString("+0;-0"), () => changed(step));
            button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            row.AddChild(button);
        }
        return row;
    }

    /// <summary>Barra que mostra quanto de um total.</summary>
    public static ProgressBar Meter(float value, float total, Color color, int height = 12)
    {
        var bar = new ProgressBar
        {
            MaxValue = total, Step = 0, Value = value, ShowPercentage = false, CustomMinimumSize = new Vector2(0, height),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        };
        bar.AddThemeStyleboxOverride("fill", Box(color));
        return bar;
    }
}
