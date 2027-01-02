using System;
using System.Collections.Generic;
using Godot;

namespace IronGambit;

/// <summary>
/// Uma janela por cima da tela, com título e uma lista de botões à esquerda. Esc ou o botão Fechar a fecham, e enquanto ela está
/// aberta o Esc não chega à tela de baixo.
/// </summary>
public partial class ModalWindow : ColorRect
{
    private readonly VBoxContainer _side = Ui.Column(6);

    /// <summary>Onde o conteúdo entra, à direita da lista.</summary>
    public HBoxContainer Body { get; } = Ui.Row(28);

    private readonly Label _title = Ui.Text("", 24);
    public string Title { set => _title.Text = value; }

    public ModalWindow(string title)
    {
        Color = Palette.Shade;
        Ui.Fill(this);
        var (panel, page) = Ui.Panel(0);
        AddChild(Ui.Fill(panel, 60, Ui.Top, 60, Ui.Edge));
        var head = Ui.Row();
        page.AddChild(head);
        Title = title;
        _title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        head.AddChild(_title);
        head.AddChild(Ui.Small(Ui.Push("Fechar  [Esc]", QueueFree)));
        Body.SizeFlagsVertical = SizeFlags.ExpandFill;
        page.AddChild(Body);
        _side.CustomMinimumSize = new Vector2(330, 0);
        Body.AddChild(_side);
    }

    public Button AddLink(string text, Action action)
    {
        var button = Ui.Small(Ui.Push(text, action));
        button.Alignment = HorizontalAlignment.Left;
        _side.AddChild(button);
        return button;
    }

    /// <summary>Várias imagens, uma por vez: a lista troca a que aparece.</summary>
    public static ModalWindow Images(string title, IReadOnlyList<(string Name, string Path)> images, int first)
    {
        var window = new ModalWindow(title);
        var picture = Ui.Picture(null);
        window.Body.AddChild(picture);
        for (int i = 0; i < images.Count; i++)
        {
            int index = i;
            window.AddLink(images[i].Name, () => Open(index));
        }
        Open(first);
        return window;

        void Open(int index)
        {
            window.Title = $"{title}: {images[index].Name}";
            picture.Texture = GD.Load<Texture2D>(images[index].Path);
        }
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Keycode: Key.Escape }) return;
        GetViewport().SetInputAsHandled();
        QueueFree();
    }
}
