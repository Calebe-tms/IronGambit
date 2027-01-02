using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>
/// IronGambit Lab, em três módulos: Bonecos, Mapas e Testes. A barra de cima troca de módulo e, à direita, de tela.
/// Automação: [--tab=id da tela] e as opções de cada tela.
/// </summary>
public partial class LabApp : Node
{
    public const int BarHeight = 64;

    private sealed record Page(string Id, string Name, Func<Node> Create);
    private sealed record Module(string Name, Page[] Pages)
    {
        public Page Last { get; set; } = Pages[0];
    }

    private Module[] _modules = [];
    private readonly Dictionary<string, Node> _screens = []; // cada tela é criada na primeira visita
    private readonly Dictionary<string, Button> _tabs = [];
    private readonly Dictionary<string, Button> _pageTabs = [];
    private readonly HBoxContainer _pages = Ui.Row(6);
    private Node? _current;
    private string _page = "";
    private Catalog _catalog = null!;
    private TechDef[] _techs = [];
    private readonly Loadout _loadout = Loadout.Load();
    /// <summary>No Lab ao vivo, o que cada tela mostrava na janela anterior.</summary>
    private LabState _before = new();
    private readonly HashSet<string> _restored = [];

    public override void _Ready()
    {
        GetWindow().Title = LiveReload.Active ? "IronGambit Lab (ao vivo)" : "IronGambit Lab";
        Ui.ApplyTheme();
        LiveReload? live = null;
        if (LiveReload.Active)
        {
            _before = LiveReload.LoadState();
            AddChild(live = new LiveReload(Capture));
        }
        _catalog = new Catalog();
        _techs = TechDef.ParseAll(FileAccess.GetFileAsString("res://data/techs.json"));
        _modules =
        [
            // O palco não tem aba: abre ao escolher um boneco.
            new("Bonecos", [new("galeria", "", NewGallery), new("hangar", "", NewShowroom)]),
            new("Mapas",
            [
                new("mapa", "Território", () => new TerritoryScreen()), new("planta", "Planta", () => new PlanScreen()),
            ]),
            new("Testes",
            [
                new("campo", "Campo de teste", () => new TestField(_catalog, def => _loadout.Apply(def, _techs))),
                new("ataque", "Ataque", () => new AttackScreen(_catalog, def => _loadout.Apply(def, _techs))),
                new("assets", "Assets", () => new AssetScreen()),
            ]),
        ];
        BuildBar();

        string wanted = Automation.Argument("--tab=") ?? (Automation.Argument("--boneco=") != null ? "hangar" : _before.Tab);
        Open(_modules.SelectMany(m => m.Pages).Any(p => p.Id == wanted) ? wanted : "galeria");
        if (Automation.Running) AddChild(new Automation(() => false, () => _current!.GetType().Name));
        // Por último: se a montagem falhar no meio, a janela nova não chega aqui e desiste.
        live?.Finish();
    }

    private void BuildBar()
    {
        var layer = new CanvasLayer { Layer = 2 };
        AddChild(layer);
        var bar = new PanelContainer();
        var back = Ui.Box(new Color("0c1015"));
        back.SetCornerRadiusAll(0);
        (back.BorderColor, back.BorderWidthBottom) = (new Color("2f3946"), 1);
        (back.ContentMarginLeft, back.ContentMarginRight) = (24, 24);
        bar.AddThemeStyleboxOverride("panel", back);
        bar.SetAnchorsPreset(Control.LayoutPreset.TopWide);
        bar.OffsetBottom = BarHeight;
        layer.AddChild(bar);
        var row = Ui.Row(8);
        bar.AddChild(row);
        var brand = Ui.Text("IRONGAMBIT LAB", 20);
        brand.AddThemeColorOverride("font_color", Ui.Highlight);
        brand.CustomMinimumSize = new Vector2(230, 0);
        row.AddChild(brand);
        var group = new ButtonGroup();
        foreach (var module in _modules)
        {
            var tab = Ui.Small(Ui.Toggle(module.Name, group, false, () => Visit(module.Name == "Bonecos" ? "galeria" : module.Last.Id)), 46, 20);
            tab.CustomMinimumSize = new Vector2(150, 46);
            tab.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            row.AddChild(_tabs[module.Name] = tab);
        }
        row.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore });
        row.AddChild(_pages);
    }

    private Node NewGallery()
    {
        var gallery = new Gallery(_catalog);
        gallery.Picked += figure => Open(figure.Current);
        return gallery;
    }

    private Node NewShowroom()
    {
        var showroom = new Showroom(_catalog, _techs, _loadout);
        showroom.BackPressed += () => Open("galeria");
        showroom.TestPressed += (edition, count, rival, rivals) =>
        {
            Open("campo");
            Screen<TestField>("campo").Pick(edition.Key, count, rival?.Key, rivals);
        };
        return showroom;
    }

    private T Screen<T>(string id) where T : Node
    {
        if (!_screens.TryGetValue(id, out var screen)) _screens[id] = screen = _modules.SelectMany(m => m.Pages).First(p => p.Id == id).Create();
        return (T)screen;
    }

    private void Open(Edition edition)
    {
        _restored.Add("hangar"); // escolhido agora vale mais que o da janela anterior
        Open("hangar");
        Screen<Showroom>("hangar").Show(edition);
    }

    private bool _loading;

    /// <summary>O clique numa aba. O território leva vários segundos para montar: avisa antes, para não parecer travado.</summary>
    private async void Visit(string id)
    {
        if (_loading) return;
        if (id != "mapa" || _screens.ContainsKey(id))
        {
            Open(id);
            return;
        }
        _loading = true;
        var notice = new CanvasLayer { Layer = 3 };
        var shade = new ColorRect { Color = new Color(0.03f, 0.04f, 0.05f, 0.92f) };
        shade.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        var text = Ui.Text("Montando o território…\nA primeira abertura leva alguns segundos.", 28);
        text.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        (text.HorizontalAlignment, text.VerticalAlignment) = (HorizontalAlignment.Center, VerticalAlignment.Center);
        shade.AddChild(text);
        notice.AddChild(shade);
        AddChild(notice);
        // Duas imagens desenhadas, para o aviso chegar à tela antes de a montagem começar.
        for (int i = 0; i < 2; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Open(id);
        notice.QueueFree();
        _loading = false;
    }

    /// <summary>Só a tela aberta fica na árvore: cada uma tem sua luz, câmera e teclado.</summary>
    private void Open(string id)
    {
        var module = _modules.First(m => m.Pages.Any(p => p.Id == id));
        Ui.Mark(_tabs[module.Name]);
        if (_page != id)
        {
            var screen = Screen<Node>(id);
            if (_current != null) RemoveChild(_current);
            AddChild(_current = screen);
            bool changed = _page.Length == 0 || !module.Pages.Any(p => p.Id == _page);
            _page = id;
            module.Last = module.Pages.First(p => p.Id == id);
            if (changed) ShowPages(module);
            Restore(id);
        }
        if (_pageTabs.TryGetValue(id, out var tab)) Ui.Mark(tab);
    }

    private void ShowPages(Module module)
    {
        Ui.Clear(_pages);
        _pageTabs.Clear();
        var group = new ButtonGroup();
        foreach (var page in module.Pages.Where(p => p.Name.Length > 0))
        {
            var tab = Ui.Small(Ui.Toggle(page.Name, group, false, () => Visit(page.Id)), 40, 17);
            tab.CustomMinimumSize = new Vector2(120, 40);
            tab.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            _pages.AddChild(_pageTabs[page.Id] = tab);
        }
    }

    private LabState Capture() => _before with
    {
        Tab = _page,
        Hangar = _restored.Contains("hangar") ? Screen<Showroom>("hangar").State : _before.Hangar,
        Field = _restored.Contains("campo") ? Screen<TestField>("campo").State : _before.Field,
    };

    /// <summary>Na primeira vez que uma tela abre, ela volta a como estava.</summary>
    private void Restore(string id)
    {
        if (!LiveReload.Active || !_restored.Add(id)) return;
        if (id == "hangar" && _before.Hangar is { } hangar) Screen<Showroom>(id).Restore(hangar);
        else if (id == "campo" && _before.Field is { } field) Screen<TestField>(id).Restore(field);
    }

    public override void _ExitTree()
    {
        // A tela guardada fora da árvore não é liberada sozinha.
        foreach (var screen in _screens.Values)
            if (screen != _current) screen.QueueFree();
    }
}
