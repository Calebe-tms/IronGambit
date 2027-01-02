using System;
using Godot;

namespace IronGambit;

/// <summary>
/// As regras de mover e de zoom, iguais nos mapas (<see cref="RtsCamera"/>) e na planta: borda da tela, setas e WASD movem,
/// botão do meio ou espaço + mouse arrastam, a roda dá zoom e B volta ao começo.
/// </summary>
public partial class MapControls : Node
{
    /// <summary>Alturas de tela por segundo.</summary>
    public const float PanSpeed = 0.9f;
    /// <summary>Faixa junto à borda que move o mapa, em pixels da tela de 1920×1080.</summary>
    private const float EdgeWidth = 14;
    private const float ZoomStep = 0.88f;

    /// <summary>O que B faz.</summary>
    public Action? Home { get; set; }
    /// <summary>Arrastar com o botão esquerdo ou o direito também move, onde eles não têm outro uso.</summary>
    public bool AnyButtonDrags { get; init; }

    /// <summary>Última posição do mouse; nula enquanto ele está fora da janela.</summary>
    private Vector2? _mouse;

    // A borda vale também por cima dos painéis, por isso o mouse é lido antes da interface.
    public override void _Input(InputEvent e)
    {
        if (e is InputEventMouse mouse) _mouse = mouse.Position;
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMMouseExit) _mouse = null;
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.B }) Home?.Invoke();
    }

    // Em tela cheia o mouse fica preso na janela, para a borda não escapar para outro monitor.
    public override void _Process(double delta)
    {
        var mode = !Automation.Running && DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen
            ? Input.MouseModeEnum.Confined : Input.MouseModeEnum.Visible;
        if (Input.MouseMode != mode) Input.MouseMode = mode;
    }

    public override void _ExitTree()
    {
        _mouse = null;
        Input.MouseMode = Input.MouseModeEnum.Visible;
    }

    /// <summary>Quanto a distância muda com este giro da roda: menor que 1 aproxima.</summary>
    public static float Zoom(InputEventMouseButton button) =>
        !button.Pressed ? 1 : button.ButtonIndex switch { MouseButton.WheelUp => ZoomStep, MouseButton.WheelDown => 1 / ZoomStep, _ => 1 };

    /// <summary>Se este movimento do mouse arrasta o mapa.</summary>
    public bool Drags(InputEventMouseMotion motion) =>
        (motion.ButtonMask & MouseButtonMask.Middle) != 0 || Input.IsPhysicalKeyPressed(Key.Space)
        || (AnyButtonDrags && (motion.ButtonMask & (MouseButtonMask.Left | MouseButtonMask.Right)) != 0);

    /// <summary>Para onde as teclas e a borda movem agora, no referencial da tela (Y para baixo), até 1.</summary>
    public Vector2 Pan()
    {
        var keys = new Vector2(Held(Key.D, Key.Right) - Held(Key.A, Key.Left), Held(Key.S, Key.Down) - Held(Key.W, Key.Up));
        return (keys + Edge()).LimitLength(1);
    }

    private Vector2 Edge()
    {
        // Arrastando ou girando, a borda não interfere; sem foco, o mouse é de outro programa.
        if (_mouse is not { } at || !(Automation.Running || GetWindow().HasFocus())
            || Input.IsMouseButtonPressed(MouseButton.Right) || Input.IsMouseButtonPressed(MouseButton.Middle)
            || (AnyButtonDrags && Input.IsMouseButtonPressed(MouseButton.Left)) || Input.IsPhysicalKeyPressed(Key.Space))
            return Vector2.Zero;
        Vector2 screen = GetViewport().GetVisibleRect().Size;
        return new Vector2(at.X <= EdgeWidth ? -1 : at.X >= screen.X - EdgeWidth ? 1 : 0, at.Y <= EdgeWidth ? -1 : at.Y >= screen.Y - EdgeWidth ? 1 : 0);
    }

    private static float Held(Key a, Key b) => Input.IsPhysicalKeyPressed(a) || Input.IsPhysicalKeyPressed(b) ? 1 : 0;
}
