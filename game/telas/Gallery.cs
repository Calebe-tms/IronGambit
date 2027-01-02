using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace IronGambit;

/// <summary>Todos os bonecos, com filtros. A raça é o principal.</summary>
public partial class Gallery : CanvasLayer
{
    private const string Any = "";

    private sealed record Filter(string Name, Func<Figure, string> Value, string All = "Todos");

    private static readonly Filter[] Filters =
    [
        new("Raça", f => f.Race, "Todas"),
        new("Situação", f => f.InGame ? "No jogo" : "Só teste", "Todas"),
        new("Papel", f => f.Role),
        new("Movimento", f => f.Current.Def.Flying ? "Voador" : "Terrestre"),
        new("Ataque", f => f.Current.Def.Melee ? "Corpo a corpo" : "À distância"),
        new("Versões", f => f.Versions.Length == 0 ? "Sem versão" : f.Changes().Length > 0 ? "Mudou desde a última" : "Em dia", "Todas"),
    ];

    private readonly Catalog _catalog;
    private readonly Dictionary<Filter, string> _chosen = Filters.ToDictionary(f => f, _ => Any);
    private readonly Dictionary<Filter, Dictionary<string, Button>> _buttons = [];
    private readonly Dictionary<Figure, Control> _cards = [];
    private readonly Label _count = Ui.Text("", 22), _empty = Ui.Text("Nenhum boneco com esses filtros.", 20);
    private readonly LineEdit _search;

    public event Action<Figure>? Picked;

    public Gallery(Catalog catalog)
    {
        _catalog = catalog;
        AddChild(Ui.Fill(new ColorRect { Color = Palette.Page }));

        var page = Ui.Fill(Ui.Row(28), Ui.Edge, Ui.Top, Ui.Edge, Ui.Edge);
        AddChild(page);

        var (panel, side) = Ui.Panel(310);
        page.AddChild(panel);
        side.AddChild(_search = Ui.Search("Buscar pelo nome", _ => Refresh()));
        var (scroll, filters) = Ui.Scrolling(6);
        side.AddChild(scroll);
        foreach (var filter in Filters)
        {
            bool main = filter == Filters[0];
            filters.AddChild(Ui.Title(filter.Name));
            var group = new ButtonGroup();
            _buttons[filter] = [];
            Container holder = main ? Ui.Column(6) : Ui.Flow(6);
            filters.AddChild(holder);
            foreach (string value in _catalog.Figures.Select(filter.Value).Distinct().Order().Prepend(Any))
            {
                var button = Ui.Toggle(value, group, value == Any, () =>
                {
                    _chosen[filter] = value;
                    Refresh();
                });
                holder.AddChild(main ? Ui.Small(button, 44, 18) : Ui.Small(button, 34, 14));
                _buttons[filter][value] = button;
            }
            filters.AddChild(new Control { CustomMinimumSize = new Vector2(0, 6) });
        }
        side.AddChild(Ui.Small(Ui.Push("Limpar filtros", Reset)));

        var right = Ui.Column(16);
        right.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        page.AddChild(right);
        right.AddChild(_count);
        right.AddChild(_empty);
        var (cardsScroll, cards) = Ui.Scrolling();
        right.AddChild(cardsScroll);
        var grid = Ui.Flow(18);
        cards.AddChild(grid);
        foreach (var figure in _catalog.Figures) grid.AddChild(_cards[figure] = Card(figure));
        Refresh();
    }

    private Button Card(Figure figure)
    {
        var (card, column) = Ui.Card(new Vector2(290, 372), () => Picked?.Invoke(figure));
        var render = new Portrait(figure.Id, figure.Current.Def.Radius);
        AddChild(render);
        column.AddChild(Ui.Picture(render.GetTexture()));
        column.AddChild(Ui.Text(figure.Name, 24));
        var race = Ui.Text($"{figure.Race}  ·  {figure.Role}", 16);
        race.AddThemeColorOverride("font_color", Palette.Race(figure.Race));
        column.AddChild(race);
        column.AddChild(Ui.Note(figure.Summary));
        var tags = Ui.Row(6);
        tags.MouseFilter = Control.MouseFilterEnum.Ignore;
        tags.AddChild(StatusTag(figure));
        int count = figure.Versions.Length;
        tags.AddChild(Ui.Tag(count switch { 0 => "Sem versão", 1 => "1 versão", _ => $"{count} versões" }, Palette.Faint));
        column.AddChild(tags);
        return card;
    }

    public static Label StatusTag(Figure figure) => figure.InGame ? Ui.Tag("No jogo", Palette.Good) : Ui.Tag("Só teste", Palette.Warn);

    private void Reset()
    {
        _search.Text = "";
        foreach (var filter in Filters)
        {
            _chosen[filter] = Any;
            Ui.Mark(_buttons[filter][Any]);
        }
        Refresh();
    }

    private bool Fits(Figure figure, Filter? except = null) =>
        (_search.Text.Trim().Length == 0 || figure.Name.Contains(_search.Text.Trim(), StringComparison.CurrentCultureIgnoreCase))
        && Filters.All(f => f == except || _chosen[f] == Any || f.Value(figure) == _chosen[f]);

    private void Refresh()
    {
        foreach (var (figure, card) in _cards) card.Visible = Fits(figure);
        int shown = _cards.Keys.Count(f => Fits(f));
        _count.Text = shown == 1 ? "1 boneco" : $"{shown} bonecos";
        _empty.Visible = shown == 0;
        // Cada opção mostra quantos sobram com os outros filtros como estão.
        foreach (var (filter, buttons) in _buttons)
            foreach (var (value, button) in buttons)
            {
                int count = _cards.Keys.Count(f => Fits(f, filter) && (value == Any || filter.Value(f) == value));
                button.Text = $"{(value == Any ? filter.All : value)}  {count}";
            }
    }
}
