using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>A ficha de um boneco, desenhada a partir do Markdown. Na seção de atributos entram os números do jogo.</summary>
public partial class SheetView : VBoxContainer
{
    private static readonly Font Mono = new SystemFont { FontNames = ["Consolas", "Courier New"] };
    /// <summary>Título de cada seção e onde ela começa.</summary>
    public List<(string Name, Control Start)> Sections { get; } = [];

    public SheetView(Edition edition, int size = 16)
    {
        AddThemeConstantOverride("separation", 12);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        if (edition.Figure.Class is { } kind) AddChild(Matchup(kind, size));
        foreach (var block in Markdown.Parse(edition.Sheet))
            switch (block.Kind)
            {
                case Markdown.Kind.Heading:
                    var title = Ui.Text(Markdown.Plain(block.Text), size + Math.Max(2, 14 - block.Level * 4));
                    title.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                    if (block.Level <= 2)
                    {
                        if (Sections.Count > 0) AddChild(new HSeparator());
                        title.AddThemeColorOverride("font_color", Palette.Highlight);
                        Sections.Add((title.Text, title));
                    }
                    AddChild(title);
                    if (block.Level == 2 && block.Text.Contains("Atributos"))
                    {
                        AddChild(Ui.Note("Valores lidos do jogo agora; não são digitados na ficha.", size - 2));
                        AddChild(Attributes(edition, size));
                    }
                    break;
                case Markdown.Kind.Code: AddChild(Code(block.Text, size)); break;
                case Markdown.Kind.Table: AddChild(Table(block.Rows!, size)); break;
                case Markdown.Kind.List: AddChild(Rich(Markdown.ListToBbCode(block.Text), size)); break;
                case Markdown.Kind.Quote: AddChild(Rich($"[color={Palette.Code(Palette.Faint)}][i]{Markdown.ToBbCode(block.Text)}[/i][/color]", size)); break;
                default: AddChild(Rich(Markdown.ToBbCode(block.Text), size)); break;
            }
    }

    /// <summary>A classe do boneco e quem a countera.</summary>
    public static RichTextLabel Matchup(UnitClass kind, int size) => Rich(
        $"Classe: [b]{kind.Name}[/b]\nCounterada por: [color={Palette.Code(Palette.Highlight)}][b]{string.Join(" e ", kind.LosesTo)}[/b][/color]\nVence: {string.Join(" e ", kind.Beats)}", size);

    private static RichTextLabel Rich(string bbcode, int size)
    {
        var label = new RichTextLabel
        {
            BbcodeEnabled = true, FitContent = true, ScrollActive = false, SelectionEnabled = true, MouseFilter = MouseFilterEnum.Pass,
            SizeFlagsHorizontal = SizeFlags.ExpandFill, FocusMode = FocusModeEnum.None,
        };
        foreach (string font in (string[])["normal", "bold", "italics", "bold_italics", "mono"]) label.AddThemeFontSizeOverride($"{font}_font_size", size);
        label.AddThemeConstantOverride("line_separation", 5);
        label.Text = bbcode;
        return label;
    }

    /// <param name="rows">O cabeçalho primeiro.</param>
    private static RichTextLabel Table(string[][] rows, int size, Func<string, string>? format = null)
    {
        format ??= Markdown.ToBbCode;
        int columns = rows.Max(r => r.Length);
        string Cell(string text, Color color) => $"[cell expand=1 shrink=false border={Palette.Code(Palette.Border)} bg={Palette.Code(color)} padding=8,5,8,5]{text}[/cell]";
        return Rich($"[table={columns}]" + string.Concat(rows.Select((row, i) => string.Concat(Enumerable.Range(0, columns).Select(c =>
            c >= row.Length || row[c].Length == 0 ? Cell(i == 0 ? " " : $"[color={Palette.Code(Palette.Missing)}]–[/color]", i == 0 ? Palette.Button : Palette.Surface)
            : i == 0 ? Cell($"[b]{format(row[c])}[/b]", Palette.Button) : Cell(format(row[c]), i % 2 == 0 ? Palette.SurfaceAlt : Palette.Surface))))) + "[/table]", size);
    }

    /// <summary>Os números do boneco.</summary>
    public static RichTextLabel Attributes(Edition e, int size) => Compare(e.Def, null, "Valor", "", size);

    public static RichTextLabel Compare(UnitDef a, UnitDef? b, string nameA, string nameB, int size)
    {
        var rows = new List<string[]> { new[] { "Atributo", nameA }.Concat(b == null ? [] : [nameB]).ToArray() };
        foreach (var attribute in UnitAttribute.All)
        {
            string name = attribute.Name, left = Show(a), right = b == null ? "" : Show(b);
            if (left.Length + right.Length == 0) continue;
            string Mark(string text) => b != null && left != right ? $"[color={Palette.Code(Palette.Highlight)}]{(text.Length > 0 ? text : "não tem")}[/color]" : text;
            rows.Add(b == null ? [name, left] : [name, Mark(left), Mark(right)]);

            string Show(UnitDef d) => attribute.Has(d) ? attribute.Value(d) : "";
        }
        return Table([.. rows], size, text => text);
    }

    /// <summary>Os prompts da ficha, com um botão para copiar.</summary>
    private static PanelContainer Code(string text, int size)
    {
        var panel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var back = Ui.Box(Palette.Well);
        back.SetContentMarginAll(12);
        panel.AddThemeStyleboxOverride("panel", back);
        var column = Ui.Column(6);
        panel.AddChild(column);
        Button copy = null!;
        copy = Ui.Small(Ui.Push("Copiar", () =>
        {
            DisplayServer.ClipboardSet(text);
            copy.Text = "Copiado";
            copy.GetTree().CreateTimer(1.5).Timeout += () => { if (IsInstanceValid(copy)) copy.Text = "Copiar"; };
        }), 30, 14);
        copy.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        column.AddChild(copy);
        var label = Ui.Text(text, size - 2);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.AddThemeFontOverride("font", Mono);
        label.Modulate = Palette.CodeText;
        column.AddChild(label);
        return panel;
    }
}
