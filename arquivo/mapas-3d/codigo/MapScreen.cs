using System;
using Godot;

namespace IronGambit;

/// <summary>Um mapa de combate só para passear e conferir, sem unidades.</summary>
public partial class MapScreen(string id, string name, string about) : Node3D
{
    private readonly RtsCamera _camera = new() { MaxDistance = 700 };
    private FieldMap _map = null!;

    /// <summary>Levar este mapa para os testes.</summary>
    public event Action? TestPressed;
    public string TestText { get; init; } = "Testar bonecos aqui";

    public override void _Ready()
    {
        AddChild(_camera);
        _map = FieldMap.Create(id, new TeamLook(TestField.TeamColors[0]));
        AddChild(_map);
        _camera.GroundHeight = _map.Height;
        _camera.PanLimit = new Vector2(_map.Field.HalfX, _map.Field.HalfY);
        ShowAll();

        var layer = new CanvasLayer();
        AddChild(layer);
        var (panel, column) = Ui.Panel(320);
        panel.Position = new Vector2(24, LabApp.BarHeight + 20);
        layer.AddChild(panel);
        column.AddChild(Ui.Text(name, 28));
        column.AddChild(Ui.Note(about, 16));
        column.AddChild(Ui.Text($"{_map.Field.HalfX * 2:F0} x {_map.Field.HalfY * 2:F0} m", 17));
        column.AddChild(Ui.Primary(TestText, () => TestPressed?.Invoke()));
        column.AddChild(Ui.Small(Ui.Push("Voltar a câmera", ShowAll)));
        if (_map.HasUnion)
        {
            Button union = null!;
            column.AddChild(union = Ui.Small(Ui.Toggle("Peças unidas ao chão", null, _map.United, () => _map.Unite(union.ButtonPressed))));
        }
        if (_map.Finish is { } finish)
        {
            Button light = null!;
            column.AddChild(light = Ui.Small(Ui.Toggle("Acabamento da luz", null, finish.On, () => finish.On = light.ButtonPressed)));
        }
        column.AddChild(Ui.Note("Borda, setas ou WASD movem. Botão direito gira, roda aproxima, F11 tela cheia."));
    }

    private void ShowAll() => _camera.SetView(0, 48, 90, new Vector3(_map.Center.X, 0, _map.Center.Y));
}
