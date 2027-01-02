using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace IronGambit;

/// <summary>As peças de cenário, uma a uma, no mesmo palco dos bonecos.</summary>
public partial class AssetScreen : Node3D
{
    private const string Desert = "res://assets/cenario/deserto/";
    private static readonly (string Id, string Name, float Size)[] Buildings =
    [
        ("core", "Núcleo", 10), ("barracks", "Quartel", 8), ("forge", "Forja", 8), ("depot", "Depósito", 6), ("generator", "Gerador", 5), ("pylon", "Poste de energia", 2),
        ("tower", "Torre", 4), ("bunker", "Bunker", 6), ("wall", "Muralha", 2.6f), ("nest", "Ninho", 9), ("hive", "Colmeia", 12),
    ];

    private readonly Stage _stage = new();
    private readonly OrbitCamera _camera = new() { Shift = -0.14f };
    private readonly Label _name = Ui.Text("", 28), _facts = Ui.Text("", 17);
    private readonly TeamLook _look = new(TestField.TeamColors[0]);
    private readonly List<(Button Button, string Name)> _buttons = [];
    private Node3D? _piece;

    public AssetScreen()
    {
        AddChild(_stage);
        AddChild(_camera);
        var layer = new CanvasLayer();
        AddChild(layer);
        var (panel, column) = Ui.Panel(360);
        panel.SetAnchorsPreset(Control.LayoutPreset.LeftWide);
        (panel.OffsetLeft, panel.OffsetTop, panel.OffsetRight, panel.OffsetBottom) = (24, LabApp.BarHeight + 20, 384, -24);
        layer.AddChild(panel);
        var search = new LineEdit { PlaceholderText = "Buscar", CustomMinimumSize = new Vector2(0, 42), ClearButtonEnabled = true };
        search.TextChanged += text =>
        {
            foreach (var (button, name) in _buttons) button.Visible = name.Contains(text.Trim(), StringComparison.CurrentCultureIgnoreCase);
        };
        search.TextSubmitted += _ => search.ReleaseFocus();
        column.AddChild(search);
        var (scroll, list) = Ui.Scrolling(5);
        column.AddChild(scroll);
        var group = new ButtonGroup();
        void Add(string name, Action open)
        {
            var button = Ui.Small(Ui.Toggle(name, group, false, open), 36);
            button.Alignment = HorizontalAlignment.Left;
            list.AddChild(button);
            _buttons.Add((button, name));
        }
        list.AddChild(Ui.Title("Construções"));
        foreach (var (id, name, size) in Buildings) Add(name, () => Show(name, Building(id, size)));
        list.AddChild(Ui.Title("Deserto"));
        foreach (string file in ResourceLoader.ListDirectory(Desert).Where(f => f.EndsWith(".res")).Order())
        {
            string name = file.GetBaseName().Replace('_', ' ');
            Add(name, () => Show(name, Piece(file)));
        }

        var info = Ui.Column(4);
        info.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        info.GrowHorizontal = Control.GrowDirection.Begin;
        (info.OffsetLeft, info.OffsetRight, info.OffsetTop) = (-32, -32, LabApp.BarHeight + 20);
        info.AddChild(_name);
        info.AddChild(_facts);
        info.AddChild(Ui.Text("Arraste para girar, roda aproxima", 15));
        layer.AddChild(info);
    }

    public override void _Ready()
    {
        _buttons[0].Button.SetPressedNoSignal(true);
        Show(Buildings[0].Name, Building(Buildings[0].Id, Buildings[0].Size));
    }

    private Node3D Building(string id, float size)
    {
        var model = StructureModels.Get(id, size);
        var node = new Node3D();
        var body = new Node3D { Scale = Vector3.One * model.Scale };
        node.AddChild(body);
        body.AddChild(new MeshInstance3D { Mesh = model.Body, MaterialOverride = _look.Structure });
        if (model.Turret != null) body.AddChild(new MeshInstance3D { Mesh = model.Turret, Position = model.Mount, MaterialOverride = _look.Structure });
        return node;
    }

    private static Node3D Piece(string file)
    {
        var node = new Node3D();
        node.AddChild(new MeshInstance3D { Mesh = GD.Load<Mesh>(Desert + file), MaterialOverride = Skin(file.GetBaseName()) });
        return node;
    }

    /// <summary>A textura tem o nome da peça, ou o do conjunto de que ela saiu.</summary>
    private static Material? Skin(string name)
    {
        for (string from = name; from.Contains('_'); from = from[..from.LastIndexOf('_')])
        {
            if (!ResourceLoader.Exists($"{Desert}{from}_diff_1k.jpg")) continue;
            var material = new StandardMaterial3D { AlbedoTexture = GD.Load<Texture2D>($"{Desert}{from}_diff_1k.jpg"), Roughness = 0.9f };
            if (ResourceLoader.Exists($"{Desert}{from}_nor_gl_1k.jpg")) (material.NormalEnabled, material.NormalTexture) = (true, GD.Load<Texture2D>($"{Desert}{from}_nor_gl_1k.jpg"));
            if (!ResourceLoader.Exists($"{Desert}{from}_alpha_1k.png")) return material;
            // Folhas: o recorte vem em outra imagem.
            var leaf = new ShaderMaterial
            {
                Shader = new Shader { Code = "shader_type spatial; render_mode cull_disabled; uniform sampler2D c : source_color; uniform sampler2D a; void fragment() { ALBEDO = texture(c, UV).rgb; ROUGHNESS = 0.9; ALPHA = texture(a, UV).r; ALPHA_SCISSOR_THRESHOLD = 0.5; }" },
            };
            leaf.SetShaderParameter("c", material.AlbedoTexture);
            leaf.SetShaderParameter("a", GD.Load<Texture2D>($"{Desert}{from}_alpha_1k.png"));
            return leaf;
        }
        return null;
    }

    private void Show(string name, Node3D piece)
    {
        _piece?.QueueFree();
        AddChild(_piece = piece);
        var box = Stage.Measure(piece);
        // Centralizada e apoiada no chão.
        piece.Position = new Vector3(-box.GetCenter().X, -box.Position.Y, -box.GetCenter().Z);
        float size = Mathf.Max(box.Size.Y, Mathf.Max(box.Size.X, box.Size.Z));
        _stage.Radius = size * 0.8f;
        _camera.Fit(Vector3.Up * box.Size.Y * 0.45f, size * 2.6f);
        long triangles = piece.FindChildren("*", "MeshInstance3D", true, false).Sum(m => ((MeshInstance3D)m).Mesh.GetFaces().Length / 3L);
        _name.Text = name;
        _facts.Text = $"{Meters(box.Size.X)} x {Meters(box.Size.Z)}, altura {Meters(box.Size.Y)}\n{triangles.ToString("N0", new System.Globalization.CultureInfo("pt-BR"))} triângulos";

        static string Meters(float value) => $"{Catalog.Number(Mathf.Snapped(value, 0.1f))} m";
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.F11 }) RtsCamera.ToggleFullscreen();
    }
}
