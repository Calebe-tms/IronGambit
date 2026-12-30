using System.Collections.Generic;
using System.Linq;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>Aplicativo IronGambit Lab: o hangar, a arena, o passeio pelos mapas e a amostra do novo cenário.</summary>
public partial class LabApp : Node
{
    private Showroom _showroom = null!;
    private Main? _arena; // criada na primeira visita
    private MapViewer? _maps;
    private SampleArena? _sample;
    private Node? _current;
    private Button _showroomTab = null!, _arenaTab = null!, _mapsTab = null!, _sampleTab = null!;
    private Dictionary<string, UnitDef> _defs = [];
    private TechDef[] _techs = [];
    private readonly Loadout _loadout = Loadout.Load();
    private readonly Dictionary<string, Lab.Placement[]> _matches = [];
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
        _defs = UnitDef.ParseAll(FileAccess.GetFileAsString("res://data/units.json"));
        _techs = TechDef.ParseAll(FileAccess.GetFileAsString("res://data/techs.json"));
        _showroom = new Showroom([.. _defs.Values, Civ("stingwing"), Civ("boomstrider"), Civ("rifleman")], _techs, _loadout);
        _showroom.SimulatePressed += Simulate;

        var layer = new CanvasLayer { Layer = 2 };
        AddChild(layer);
        var tabs = Ui.Row(10);
        tabs.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        tabs.GrowHorizontal = Control.GrowDirection.Both;
        tabs.OffsetTop = 24;
        layer.AddChild(tabs);
        var group = new ButtonGroup();
        tabs.AddChild(_showroomTab = Ui.Toggle("Hangar", group, true, () => Open(_showroom)));
        tabs.AddChild(_arenaTab = Ui.Toggle("Arena", group, false, () => Open(Arena())));
        tabs.AddChild(_mapsTab = Ui.Toggle("Mapas", group, false, () => Open(_maps ??= new MapViewer())));
        tabs.AddChild(_sampleTab = Ui.Toggle("Amostra", group, false, () => Open(Sample())));
        foreach (var tab in (Button[])[_showroomTab, _arenaTab, _mapsTab, _sampleTab]) tab.CustomMinimumSize = new Vector2(170, 52);
        // O executável só do laboratório não tem os outros modos; o Lab ao vivo só acompanha o laboratório.
        if (!OS.HasFeature("lab") && !LiveReload.Active) tabs.AddChild(Ui.Push("Menu", Menu.Open));

        Open((Automation.Argument("--tab=") ?? _before.Tab) switch
        {
            "amostra" => Sample(),
            "arena" => Arena(),
            "mapas" => _maps ??= new MapViewer(),
            _ => _showroom,
        });
        if (Automation.Running) AddChild(new Automation(() => false, () => _current!.GetType().Name));
        // Por último: se a montagem falhar no meio, a janela nova não chega aqui e desiste.
        live?.Finish();
    }

    private static UnitDef Civ(string id) => UnitDef.ParseAll(FileAccess.GetFileAsString("res://data/civ_units.json"))[id];

    /// <summary>A arena usa, no time azul, o que foi montado no hangar.</summary>
    private Main Arena()
    {
        _arena ??= new Main { Tune = def => _loadout.Apply(def, _techs) };
        _arena.SetSquadColor(_loadout.Paint);
        return _arena;
    }

    /// <summary>A amostra tem luzes e peças na cor do esquadrão: trocada no hangar, ela é refeita.</summary>
    private SampleArena Sample()
    {
        if (_sample?.Squad == _loadout.Paint) return _sample;
        _sample?.QueueFree();
        return _sample = new SampleArena(_loadout.Paint);
    }

    private LabState Capture() => _before with
    {
        Tab = _current == _arena ? "arena" : _current == _maps ? "mapas" : _current == _sample ? "amostra" : "hangar",
        Hangar = Seen(_showroom) ? _showroom.State : _before.Hangar,
        Arena = Seen(_arena) ? _arena!.State : _before.Arena,
        Map = Seen(_maps) ? _maps!.State : _before.Map,
        Sample = Seen(_sample) ? _sample!.State : _before.Sample,
    };

    private bool Seen(Node? screen) => screen != null && _restored.Contains(screen);

    /// <summary>Na primeira vez que uma tela abre, ela volta a como estava.</summary>
    private void Restore(Node screen)
    {
        if (!LiveReload.Active || !_restored.Add(screen)) return;
        if (screen == _showroom && _before.Hangar is { } hangar) _showroom.Restore(hangar);
        else if (screen == _arena && _before.Arena is { } arena) _arena.Restore(arena, _showroom.Defs.ToDictionary(d => d.Id));
        else if (screen == _maps && _before.Map is { } map) _maps.Restore(map);
        else if (screen == _sample && _before.Sample is { } sample) _sample.Restore(sample);
    }

    /// <summary>Só a tela aberta fica na árvore: cada uma tem sua luz, câmera e teclado.</summary>
    private void Open(Node screen)
    {
        if (_current == screen) return;
        if (_current != null) RemoveChild(_current);
        AddChild(_current = screen);
        Restore(screen);
        _showroomTab.SetPressedNoSignal(screen == _showroom);
        _arenaTab.SetPressedNoSignal(screen == _arena);
        _mapsTab.SetPressedNoSignal(screen == _maps);
        _sampleTab.SetPressedNoSignal(screen == _sample);
    }

    public override void _ExitTree()
    {
        // A tela guardada fora da árvore não é liberada sozinha.
        foreach (Node? screen in (Node?[])[_showroom, _arena, _maps, _sample])
            if (screen != null && screen != _current) screen.QueueFree();
    }

    /// <summary>O robô escolhido contra um adversário de força parecida.</summary>
    private void Simulate(UnitDef def)
    {
        if (!_matches.TryGetValue(def.Id, out var match)) _matches[def.Id] = match = FairMatch(def);
        var arena = Arena();
        Open(arena);
        arena.Simulate(match);
    }

    /// <summary>Procura, lutando sem mostrar, quantos drones equilibram a batalha contra poucos robôs grandes.</summary>
    private Lab.Placement[] FairMatch(UnitDef def)
    {
        const int most = 88;
        UnitDef small = _defs["swarm"], big = def == small ? _defs["giant"] : def;
        int smallTeam = def == small ? 0 : 1, bigCount = big.Id == "giant" ? 2 : 4;
        Lab.Placement[] With(int count) => [.. Formation(small, smallTeam, count), .. Formation(big, 1 - smallTeam, bigCount)];
        float SmallWins(int count) => smallTeam == 0 ? WinRate(With(count)) : 1 - WinRate(With(count));

        int few = 1, enough = most;
        while (enough - few > 1)
        {
            int middle = (few + enough) / 2;
            if (SmallWins(middle) >= 0.5f) enough = middle;
            else few = middle;
        }
        // Dos dois vizinhos, o mais perto de meio a meio.
        return With(Mathf.Abs(SmallWins(few) - 0.5f) < Mathf.Abs(SmallWins(enough) - 0.5f) ? few : enough);
    }

    /// <summary>Fração de vitórias do time azul; empate vale metade.</summary>
    private static float WinRate(Lab.Placement[] placements)
    {
        const int fights = 6;
        return Enumerable.Range(1, fights).AsParallel().Sum(seed =>
        {
            var battle = new Battle((ulong)seed);
            foreach (var p in placements) battle.AddUnit(p.Def, p.Team, p.Pos);
            while (!battle.Finished) battle.Step();
            return battle.Winner == 0 ? 1f : battle.Winner == Battle.Draw ? 0.5f : 0f;
        }) / fights;
    }

    private static IEnumerable<Lab.Placement> Formation(UnitDef def, int team, int count)
    {
        int rows = Mathf.Min(count, def.Radius < 1 ? 11 : 5), columns = (count + rows - 1) / rows;
        float gap = def.Radius * (def.Radius < 1 ? 4 : 3.8f), side = team == 0 ? -1 : 1;
        return Enumerable.Range(0, count).Select(i => new Lab.Placement(def, team,
            new Vec2(side * (17 + (i / rows - (columns - 1) / 2f) * gap), (i % rows - (rows - 1) / 2f) * gap)));
    }
}
