using System;
using Godot;

namespace IronGambit;

/// <summary>Onde as peças ficam na tela: a faixa de cima, as margens e os painéis laterais, iguais em todas as telas.</summary>
public static partial class Ui
{
    /// <summary>A barra das abas.</summary>
    public const int BarHeight = 64;
    /// <summary>Da borda da tela até os painéis, e onde eles começam, abaixo da barra.</summary>
    public const int Edge = 24, Top = BarHeight + 20;
    /// <summary>Margem interna dos painéis e dos cartões.</summary>
    private const int Inner = 14;

    /// <summary>Ocupa o espaço todo do pai, menos as margens dadas.</summary>
    public static T Fill<T>(T control, float left = 0, float top = 0, float right = 0, float bottom = 0) where T : Control
    {
        control.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        (control.OffsetLeft, control.OffsetTop, control.OffsetRight, control.OffsetBottom) = (left, top, -right, -bottom);
        return control;
    }

    /// <summary>Um espaço do tamanho do pai que não atrapalha o mouse: para desenhar por cima ou prender peças.</summary>
    public static Control Canvas(Node parent)
    {
        var canvas = Fill(new Control { MouseFilter = Control.MouseFilterEnum.Ignore });
        parent.AddChild(canvas);
        return canvas;
    }

    /// <summary>Painel encostado num lado da tela; devolve a coluna onde o conteúdo entra.</summary>
    /// <param name="tall">Vai até embaixo; senão, tem o tamanho do conteúdo.</param>
    public static VBoxContainer SidePanel(Node parent, int width, bool right = false, bool tall = true)
    {
        var (panel, content) = Panel(width);
        panel.SetAnchorsPreset((right, tall) switch
        {
            (false, false) => Control.LayoutPreset.TopLeft, (false, true) => Control.LayoutPreset.LeftWide,
            (true, false) => Control.LayoutPreset.TopRight, _ => Control.LayoutPreset.RightWide,
        });
        (panel.OffsetLeft, panel.OffsetRight) = right ? (-Edge - width, -Edge) : (Edge, Edge + width);
        (panel.OffsetTop, panel.OffsetBottom) = (Top, tall ? -Edge : Top);
        parent.AddChild(panel);
        return content;
    }

    /// <summary>Coluna solta no canto de cima, à direita, sem fundo.</summary>
    public static VBoxContainer TopRight(Node parent, int gap = 8)
    {
        var column = Column(gap);
        column.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        column.GrowHorizontal = Control.GrowDirection.Begin;
        (column.OffsetLeft, column.OffsetRight, column.OffsetTop) = (-Edge, -Edge, Top);
        parent.AddChild(column);
        return column;
    }

    /// <summary>Centraliza uma peça no alto ou embaixo da tela; <paramref name="shift"/> compensa painéis de larguras diferentes e <paramref name="away"/> afasta da borda.</summary>
    public static T Dock<T>(Node parent, T piece, bool top, float shift = 0, float away = 0) where T : Control
    {
        piece.SetAnchorsPreset(top ? Control.LayoutPreset.CenterTop : Control.LayoutPreset.CenterBottom);
        piece.GrowHorizontal = Control.GrowDirection.Both;
        piece.GrowVertical = top ? Control.GrowDirection.End : Control.GrowDirection.Begin;
        piece.OffsetTop = piece.OffsetBottom = top ? Top + away : -Edge - away;
        piece.OffsetLeft = piece.OffsetRight = shift;
        piece.MouseFilter = Control.MouseFilterEnum.Ignore;
        parent.AddChild(piece);
        return piece;
    }

    /// <summary>A linha de situação, centralizada embaixo.</summary>
    public static Label StatusLine(Node parent) => Dock(parent, Text("", 22), top: false);

    /// <summary>Os controles da tela, no canto de baixo, à direita.</summary>
    public static void Hint(Node parent, string text)
    {
        var label = Text(text, 16);
        label.SetAnchorsPreset(Control.LayoutPreset.BottomRight);
        (label.GrowHorizontal, label.GrowVertical) = (Control.GrowDirection.Begin, Control.GrowDirection.Begin);
        label.OffsetLeft = label.OffsetTop = label.OffsetRight = label.OffsetBottom = -Edge;
        parent.AddChild(label);
    }

    /// <summary>A barra de cima, de ponta a ponta; devolve a linha dos botões.</summary>
    public static HBoxContainer TopBar(Node parent)
    {
        var bar = new PanelContainer();
        var back = Box(Palette.Bar);
        back.SetCornerRadiusAll(0);
        (back.BorderColor, back.BorderWidthBottom) = (Palette.Border, 1);
        (back.ContentMarginLeft, back.ContentMarginRight) = (Edge, Edge);
        bar.AddThemeStyleboxOverride("panel", back);
        bar.SetAnchorsPreset(Control.LayoutPreset.TopWide);
        bar.OffsetBottom = BarHeight;
        parent.AddChild(bar);
        var row = Row();
        bar.AddChild(row);
        return row;
    }

    /// <summary>Painel com margem interna; devolve a coluna onde o conteúdo entra.</summary>
    public static (PanelContainer Panel, VBoxContainer Content) Panel(int width)
    {
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(width, 0) };
        return (panel, Padded(panel));
    }

    /// <summary>Um bloco de fundo escuro dentro de um painel, da largura que houver.</summary>
    public static (PanelContainer Panel, VBoxContainer Content) Inset(int gap = 6)
    {
        var panel = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var back = Box(Palette.Well);
        back.SetContentMarginAll(12);
        panel.AddThemeStyleboxOverride("panel", back);
        var column = Column(gap);
        panel.AddChild(column);
        return (panel, column);
    }

    /// <summary>A coluna do conteúdo, com a margem dos painéis.</summary>
    private static VBoxContainer Padded(Control parent, int gap = 8)
    {
        var margin = Fill(new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore });
        foreach (string side in (string[])["left", "right", "top", "bottom"]) margin.AddThemeConstantOverride($"margin_{side}", Inner);
        parent.AddChild(margin);
        var content = Column(gap);
        content.MouseFilter = Control.MouseFilterEnum.Ignore;
        margin.AddChild(content);
        return content;
    }

    /// <summary>Um cartão que se clica; devolve a coluna do conteúdo.</summary>
    public static (Button Card, VBoxContainer Content) Card(Vector2 size, Action action)
    {
        var card = Push("", action);
        card.CustomMinimumSize = size;
        return (card, Padded(card, 6));
    }

    /// <summary>Peças lado a lado, que passam para a linha de baixo quando não cabem.</summary>
    public static HFlowContainer Flow(int gap)
    {
        var flow = new HFlowContainer();
        flow.AddThemeConstantOverride("h_separation", gap);
        flow.AddThemeConstantOverride("v_separation", gap);
        return flow;
    }

    /// <summary>Uma imagem inteira, no maior tamanho que couber.</summary>
    public static TextureRect Picture(Texture2D? texture) => new()
    {
        Texture = texture, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore,
    };

    /// <summary>Um nome escrito por cima do mapa, com contorno, centralizado em <paramref name="at"/>.</summary>
    public static void MapLabel(CanvasItem canvas, Vector2 at, string text, int size = 18)
    {
        var (font, corner) = (ThemeDB.FallbackFont, at - new Vector2(100, 0));
        canvas.DrawStringOutline(font, corner, text, HorizontalAlignment.Center, 200, size, size * 2 / 5, Palette.Outline);
        canvas.DrawString(font, corner, text, HorizontalAlignment.Center, 200, size, Colors.White);
    }
}
