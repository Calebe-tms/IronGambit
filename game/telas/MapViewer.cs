using System.Collections.Generic;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>Passeio pelo mapa, com robôs no meio para comparar o tamanho.</summary>
public partial class MapViewer : Node3D
{
    private readonly SurvivalMap _valley = DesertMap.LoadMap();
    private readonly RtsCamera _camera = new() { MaxDistance = 700 };
    private readonly Node3D _robots = new();
    private readonly List<(IUnitView View, Vector3 Position, Vector3 Facing)> _views = [];
    private readonly List<SwarmRenderer> _swarms = [];
    private Button _showRobots = null!;
    private Vector3 _deposit, _base;

    public override void _Ready()
    {
        _camera.PanLimit = new Vector2(_valley.Radius, _valley.Radius);
        AddChild(_camera);
        AddChild(_robots);
        Load();
        AddRobots();
        ShowGame();
        BuildPanel();
    }

    public LabState.MapState State => new(_camera.View, _robots.Visible);

    public void Restore(LabState.MapState state)
    {
        _camera.View = state.View;
        _robots.Visible = state.Robots;
        _showRobots.SetPressedNoSignal(state.Robots);
    }

    private void Load()
    {
        var map = new DesertMap(_valley);
        AddChild(map);
        // As jazidas de uma partida qualquer, para o vale aparecer como na Sobrevivência.
        var deposits = _valley.Create(1).Deposits;
        foreach (var deposit in deposits)
        {
            AddChild(DesertMap.BuildDeposit(deposit));
            map.Clear(new Vector2(deposit.Pos.X, deposit.Pos.Y), Vector2.One * 3.5f);
        }
        _base = new Vector3(_valley.Base.X, 0, _valley.Base.Y);
        _deposit = deposits.Count > 0 ? new Vector3(deposits[deposits.Count / 3].Pos.X, 0, deposits[deposits.Count / 3].Pos.Y) : _base;
        _camera.GroundHeight = map.HeightAt;
    }

    private void ShowGame() => _camera.SetView(0, 46, 58, _base + new Vector3(0, 0, -8));

    private void AddRobots()
    {
        var look = new TeamLook(Main.TeamColors[0]);
        var facing = new Vector3(0.6f, 0, -0.8f);
        foreach (var (id, x, z) in ((string, float, float)[])
            [("giant", -6, 2), ("tarantula", 5, -3), ("spider", -1, 8), ("bastion", 10, 6), ("soldier", -9, 9), ("swarm", 2, 3), ("swarm", 3.5f, 5), ("swarm", 1, 5.5f)])
        {
            var (view, swarm) = UnitModels.Create(_robots, id, look, facing);
            if (swarm != null) _swarms.Add(swarm);
            _views.Add((view, _base + new Vector3(x, 0, z), facing));
        }
    }

    public override void _Process(double delta)
    {
        foreach (var (view, position, facing) in _views) view.Animate(position, Vector3.Zero, facing, (float)delta);
        foreach (var swarm in _swarms) swarm.Flush();
    }

    private void BuildPanel()
    {
        var layer = new CanvasLayer();
        AddChild(layer);
        var (panel, column) = Ui.Panel(260);
        panel.Position = new Vector2(32, 104);
        layer.AddChild(panel);
        column.AddChild(Ui.Text("Mapa"));
        column.AddChild(Ui.Toggle("Planeta deserto", new ButtonGroup(), true, () => { }));
        column.AddChild(Ui.Text("Vista"));
        column.AddChild(Ui.Push("De jogo", ShowGame));
        column.AddChild(Ui.Push("De cima", () => _camera.SetView(0, 84, 600, Vector3.Zero)));
        column.AddChild(Ui.Push("Horizonte", () => _camera.SetView(-22, 7, 60, new Vector3(20, 0, -40))));
        column.AddChild(Ui.Push("Templo", () => _camera.SetView(-16, 17, 46, new Vector3(80, 0, -210))));
        column.AddChild(Ui.Push("Jazida", () => _camera.SetView(-20, 30, 30, _deposit)));
        column.AddChild(Ui.Push("Posto", () => _camera.SetView(38, 26, 44, new Vector3(-55, 0, 138))));
        column.AddChild(Ui.Push("Nave", () => _camera.SetView(58, 26, 38, new Vector3(-149, 0, -61))));
        column.AddChild(Ui.Push("Estrada", () => _camera.SetView(8, 36, 80, new Vector3(-8, 0, 215))));
        column.AddChild(_showRobots = Ui.Toggle("Mostrar robôs", null, true, () => _robots.Visible = _showRobots.ButtonPressed));
        column.AddChild(Ui.Text("Borda, setas ou WASD movem\nBotão direito ou Q/E gira\nRoda aproxima\nBotão do meio arrasta\nF11 alterna a tela cheia", 15));
    }

}
