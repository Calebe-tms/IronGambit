using System;
using Godot;

namespace IronGambit;

/// <summary>Tela inicial: escolha do modo.</summary>
public partial class Menu : Node
{
    private static readonly (string Name, string About, string Scene)[] Modes =
    [
        ("Sobrevivência", "Mapa enorme, metal e energia para administrar, 10 ondas.", "res://game/Survival.tscn"),
        ("Cerco", "Na vila, contra o computador: destrua o núcleo inimigo.", "res://game/Siege.tscn"),
        ("Lab", "Os robôs em 3D e uma arena para montar batalhas.", "res://game/LabApp.tscn"),
    ];

    private static bool _opened;

    public static void Open() => Go("res://game/Menu.tscn");

    private static void Go(string scene) => ((SceneTree)Engine.GetMainLoop()).ChangeSceneToFile(scene);

    public override void _Ready()
    {
        GetWindow().Title = "IronGambit";
        // Só na abertura: quem sair da tela cheia com F11 não é puxado de volta a cada volta ao menu.
        if (!_opened && !Automation.Running) DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen);
        _opened = true;
        var layer = new CanvasLayer();
        AddChild(layer);
        var back = new ColorRect { Color = new Color("14171b") };
        back.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(back);
        var column = Ui.Column(14);
        column.CustomMinimumSize = new Vector2(620, 0);
        column.SetAnchorsPreset(Control.LayoutPreset.Center);
        column.GrowHorizontal = column.GrowVertical = Control.GrowDirection.Both;
        layer.AddChild(column);

        var title = Ui.Text("IRONGAMBIT", 72);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        title.AddThemeColorOverride("font_color", Ui.Highlight);
        column.AddChild(title);
        for (int i = 0; i < Modes.Length; i++)
        {
            var (name, about, scene) = Modes[i];
            var button = Ui.Primary($"{i + 1}   {name}", () => Go(scene));
            button.AddThemeFontSizeOverride("font_size", 30);
            column.AddChild(button);
            var text = Ui.Text(about, 18);
            text.HorizontalAlignment = HorizontalAlignment.Center;
            column.AddChild(text);
        }
        column.AddChild(Ui.Push("Sair", () => GetTree().Quit()));
        if (Automation.Running) AddChild(new Automation(() => false, () => "menu"));
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (key.Keycode == Key.F11) RtsCamera.ToggleFullscreen();
        int i = (int)key.Keycode - (int)Key.Key1;
        if (i >= 0 && i < Modes.Length) Go(Modes[i].Scene);
    }
}
