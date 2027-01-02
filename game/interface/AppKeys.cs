using Godot;

namespace IronGambit;

/// <summary>As teclas que valem no programa inteiro, em qualquer tela. Hoje, só F11: tela cheia.</summary>
public partial class AppKeys : Node
{
    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.F11 }) ToggleFullscreen();
    }

    private static void ToggleFullscreen()
    {
        bool full = DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen;
        DisplayServer.WindowSetMode(full ? DisplayServer.WindowMode.Maximized : DisplayServer.WindowMode.Fullscreen);
    }
}
