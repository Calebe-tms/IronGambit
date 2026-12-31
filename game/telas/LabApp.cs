using System.Collections.Generic;
using System.Linq;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>IronGambit Lab: as unidades no hangar e o campo de teste, onde elas lutam em qualquer mapa.</summary>
public partial class LabApp : Node
{
    private Showroom _showroom = null!;
    private TestField? _field; // criado na primeira visita
    private MatchScreen? _play;
    private TerritoryScreen? _routes;
    private PlanScreen? _plan;
    private Node? _current;
    private Button _showroomTab = null!, _fieldTab = null!, _playTab = null!, _routesTab = null!, _planTab = null!;
    private UnitDef[] _units = [];
    private TechDef[] _techs = [];
    private readonly Loadout _loadout = Loadout.Load();
    /// <summary>No Lab ao vivo, o que cada tela mostrava na janela anterior.</summary>
    private LabState _before = new();
    private readonly HashSet<Node> _restored = [];

    public override void _Ready()
    {
        GetWindow().Title = LiveReload.Active ? "IronGambit Lab (ao vivo)" : "IronGambit Lab";
        LiveReload? live = null;
        if (LiveReload.Active)
        {
            _before = LiveReload.LoadState();
            AddChild(live = new LiveReload(Capture));
        }
        _units = [.. UnitDef.ParseAll(FileAccess.GetFileAsString("res://data/units.json")).Values];
        _techs = TechDef.ParseAll(FileAccess.GetFileAsString("res://data/techs.json"));
        _showroom = new Showroom(_units, _techs, _loadout);
        _showroom.TestPressed += def =>
        {
            Field().Pick(def.Id);
            Open(Field());
        };

        var layer = new CanvasLayer { Layer = 2 };
        AddChild(layer);
        var tabs = Ui.Row(10);
        tabs.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        tabs.GrowHorizontal = Control.GrowDirection.Both;
        tabs.OffsetTop = 24;
        layer.AddChild(tabs);
        var group = new ButtonGroup();
        tabs.AddChild(_playTab = Ui.Toggle("Partida", group, false, () => Open(Play())));
        tabs.AddChild(_routesTab = Ui.Toggle("Mapa", group, false, () => Open(Routes())));
        tabs.AddChild(_planTab = Ui.Toggle("Planta", group, false, () => Open(Plan())));
        tabs.AddChild(_showroomTab = Ui.Toggle("Unidades", group, true, () => Open(_showroom)));
        tabs.AddChild(_fieldTab = Ui.Toggle("Campo de teste", group, false, () => Open(Field())));
        foreach (var tab in (Button[])[_playTab, _routesTab, _planTab, _showroomTab, _fieldTab]) tab.CustomMinimumSize = new Vector2(190, 52);

        Open((Automation.Argument("--tab=") ?? _before.Tab) switch { "campo" => Field(), "mapa" => Routes(), "planta" => Plan(), "hangar" => _showroom, _ => Play() });
        if (Automation.Running) AddChild(new Automation(() => false, () => _current!.GetType().Name));
        // Por último: se a montagem falhar no meio, a janela nova não chega aqui e desiste.
        live?.Finish();
    }

    /// <summary>No lado azul, valem os ajustes do hangar.</summary>
    private TestField Field() => _field ??= new TestField(_units, def => _loadout.Apply(def, _techs));

    private MatchScreen Play() => _play ??= new MatchScreen();

    private TerritoryScreen Routes() => _routes ??= new TerritoryScreen();

    private PlanScreen Plan() => _plan ??= new PlanScreen();

    private LabState Capture() => _before with
    {
        Tab = _current == _field ? "campo" : _current == _play ? "partida" : _current == _routes ? "mapa" : _current == _plan ? "planta" : "hangar",
        Hangar = Seen(_showroom) ? _showroom.State : _before.Hangar,
        Field = Seen(_field) ? _field!.State : _before.Field,
    };

    private bool Seen(Node? screen) => screen != null && _restored.Contains(screen);

    /// <summary>Na primeira vez que uma tela abre, ela volta a como estava.</summary>
    private void Restore(Node screen)
    {
        if (!LiveReload.Active || !_restored.Add(screen)) return;
        if (screen == _showroom && _before.Hangar is { } hangar) _showroom.Restore(hangar);
        else if (screen == _field && _before.Field is { } field) _field.Restore(field);
    }

    /// <summary>Só a tela aberta fica na árvore: cada uma tem sua luz, câmera e teclado.</summary>
    private void Open(Node screen)
    {
        if (_current == screen) return;
        if (_current != null) RemoveChild(_current);
        AddChild(_current = screen);
        Restore(screen);
        _showroomTab.SetPressedNoSignal(screen == _showroom);
        _fieldTab.SetPressedNoSignal(screen == _field);
        _playTab.SetPressedNoSignal(screen == _play);
        _routesTab.SetPressedNoSignal(screen == _routes);
        _planTab.SetPressedNoSignal(screen == _plan);
    }

    public override void _ExitTree()
    {
        // A tela guardada fora da árvore não é liberada sozinha.
        foreach (Node? screen in (Node?[])[_showroom, _field, _play, _routes, _plan])
            if (screen != null && screen != _current) screen.QueueFree();
    }
}
