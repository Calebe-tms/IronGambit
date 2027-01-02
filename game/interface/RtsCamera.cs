using System;
using Godot;

namespace IronGambit;

/// <summary>
/// A câmera de todos os mapas, e o único lugar das regras de controle: a tela não trata tecla nem botão de câmera,
/// só informa o que ela tem (limites, herói, base, mapa grande). Borda, setas, WASD, botão do meio ou espaço + mouse
/// movem; botão direito arrastando ou Q/E giram; um clique direito manda andar; a roda dá zoom; um toque no espaço
/// segue o herói; B volta à base; N põe o norte para cima; M ou Tab abrem o mapa grande; F11 alterna a tela cheia.
/// </summary>
public partial class RtsCamera : Camera3D
{
    /// <summary>Até onde o foco pode ir a partir do centro.</summary>
    public Vector2 PanLimit { get; set; } = new(34, 24);
    /// <summary>Onde está o herói, nas telas que têm um.</summary>
    public Func<Vector3>? Hero { get; set; }
    /// <summary>O que B faz: ir à base ou, sem base, voltar ao enquadramento do começo.</summary>
    public Action? Home { get; set; }
    /// <summary>Abre e fecha o mapa grande, nas telas que têm um.</summary>
    public Action? ToggleMap { get; set; }
    /// <summary>Clique direito num ponto do chão, sem arrastar.</summary>
    public event Action<Vector3>? Ordered;
    /// <summary>A câmera acompanha o herói até alguém mexer nela.</summary>
    public bool Following { get; private set; }

    private const float MinDistance = 8, MaxDistance = 230;
    /// <summary>Faixa junto à borda que move o mapa, em pixels da tela de 1920×1080.</summary>
    private const float EdgeWidth = 14;
    /// <summary>Menos que isso, em pixels, é um clique ou um toque, não um arrasto.</summary>
    private const float Click = 8;

    /// <summary>Última posição do mouse; nula enquanto ele está fora da janela.</summary>
    private Vector2? _mouse;
    private Vector2? _rightDown, _spaceDown;

    private Vector3 _focus, _focusGoal;
    private float _yaw, _yawGoal, _pitch, _pitchGoal, _distance, _distanceGoal;

    public RtsCamera()
    {
        Fov = 40;
        Far = 1600;
        SetView(0, 48, 62, Vector3.Zero);
    }

    /// <summary>Os controles desta tela, para mostrar nela.</summary>
    public string Help =>
        "Borda, setas, WASD, botão do meio\nou espaço + mouse: mover\nBotão direito arrastando, Q e E: girar\n"
        + (Ordered != null ? "Botão direito (clique): andar\n" : "")
        + "Roda: zoom. N: norte para cima\n"
        + (Hero != null ? "Espaço (toque): seguir o herói\nB: ver a base\n" : "B: voltar a câmera\n")
        + (ToggleMap != null ? "M ou Tab: mapa grande\n" : "")
        + "F11: tela cheia";

    /// <summary>Ângulos em graus. Aplica na hora, sem suavizar, e solta do herói.</summary>
    public void SetView(float yaw, float pitch, float distance, Vector3 focus)
    {
        Following = false;
        _yaw = _yawGoal = Mathf.DegToRad(yaw);
        _pitch = _pitchGoal = Mathf.DegToRad(pitch);
        _distance = _distanceGoal = distance;
        _focus = _focusGoal = focus;
    }

    /// <summary>Giro, inclinação (graus), distância e foco (x, y, z) para onde a câmera vai.</summary>
    public float[] View
    {
        get => [Mathf.RadToDeg(_yawGoal), Mathf.RadToDeg(_pitchGoal), _distanceGoal, _focusGoal.X, _focusGoal.Y, _focusGoal.Z];
        set => SetView(value[0], value[1], value[2], new Vector3(value[3], value[4], value[5]));
    }

    /// <summary>Leva o foco a um ponto do chão, suavemente, e solta do herói.</summary>
    public void FocusOn(Vector3 point)
    {
        Following = false;
        _focusGoal = point;
    }

    /// <summary>Volta a acompanhar o herói.</summary>
    public void Follow() => Following = Hero != null;

    public Vector3 Focus => _focus;

    /// <summary>Gira até o norte ficar para cima, pelo caminho mais curto.</summary>
    public void FaceNorth() => _yawGoal = _yaw - Mathf.Wrap(_yaw, -Mathf.Pi, Mathf.Pi);

    /// <summary>O ponto do chão sob o mouse.</summary>
    public Vector3? GroundAt(Vector2 mouse) =>
        new Plane(Vector3.Up, 0).IntersectsRay(ProjectRayOrigin(mouse), ProjectRayNormal(mouse));

    public static void ToggleFullscreen()
    {
        bool full = DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen;
        DisplayServer.WindowSetMode(full ? DisplayServer.WindowMode.Maximized : DisplayServer.WindowMode.Fullscreen);
    }

    // A borda vale também por cima dos painéis, por isso o mouse é lido antes da interface.
    public override void _Input(InputEvent e)
    {
        if (e is InputEventMouse mouse) _mouse = mouse.Position;
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMMouseExit) _mouse = null;
    }

    public override void _ExitTree()
    {
        Input.MouseMode = Input.MouseModeEnum.Visible;
        _rightDown = _spaceDown = null;
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is not InputEventKey { Echo: false } key) return;
        // Espaço: um toque volta ao herói; segurado, arrasta o mapa.
        if (key.Keycode == Key.Space)
        {
            if (key.Pressed) _spaceDown = GetViewport().GetMousePosition();
            else if (_spaceDown is { } at && GetViewport().GetMousePosition().DistanceTo(at) < Click) Follow();
            return;
        }
        if (!key.Pressed) return;
        switch (key.Keycode)
        {
            case Key.B: Home?.Invoke(); break;
            case Key.N: FaceNorth(); break;
            case Key.M or Key.Tab: ToggleMap?.Invoke(); break;
            case Key.F11: ToggleFullscreen(); break;
        }
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseButton button)
        {
            if (button.ButtonIndex == MouseButton.Right)
            {
                if (button.Pressed) _rightDown = button.Position;
                else if (_rightDown is { } down && button.Position.DistanceTo(down) < Click && GroundAt(button.Position) is { } hit) Ordered?.Invoke(hit);
            }
            if (!button.Pressed) return;
            float factor = button.ButtonIndex switch { MouseButton.WheelUp => 0.88f, MouseButton.WheelDown => 1 / 0.88f, _ => 1 };
            _distanceGoal = Mathf.Clamp(_distanceGoal * factor, MinDistance, MaxDistance);
        }
        else if (e is InputEventMouseMotion motion && (motion.ButtonMask & MouseButtonMask.Right) != 0)
        {
            _yawGoal -= motion.Relative.X * 0.005f;
            _pitchGoal = Mathf.Clamp(_pitchGoal + motion.Relative.Y * 0.004f, Mathf.DegToRad(12), Mathf.DegToRad(85));
        }
        else if (e is InputEventMouseMotion drag && ((drag.ButtonMask & MouseButtonMask.Middle) != 0 || Input.IsPhysicalKeyPressed(Key.Space))
            && GroundAt(drag.Position - drag.Relative) is { } from && GroundAt(drag.Position) is { } to)
        {
            // O chão acompanha o mouse, sem suavizar.
            Following = false;
            _focus = _focusGoal = Limit(_focus + from - to);
        }
    }

    private Vector3 Limit(Vector3 p) =>
        new(Mathf.Clamp(p.X, -PanLimit.X, PanLimit.X), 0, Mathf.Clamp(p.Z, -PanLimit.Y, PanLimit.Y));

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _yawGoal += (Held(Key.E) - Held(Key.Q)) * 1.8f * dt;
        // Em tela cheia o mouse fica preso na janela, para a borda não escapar para outro monitor.
        var mode = !Automation.Running && DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen
            ? Input.MouseModeEnum.Confined : Input.MouseModeEnum.Visible;
        if (Input.MouseMode != mode) Input.MouseMode = mode;

        var keys = new Vector3(
            Math.Max(Held(Key.D), Held(Key.Right)) - Math.Max(Held(Key.A), Held(Key.Left)), 0,
            Math.Max(Held(Key.S), Held(Key.Down)) - Math.Max(Held(Key.W), Held(Key.Up)));
        Vector3 pan = (keys + Edge()).LimitLength(1);
        if (pan != Vector3.Zero)
        {
            Following = false;
            _focusGoal += pan.Rotated(Vector3.Up, _yaw) * _distance * 0.9f * dt;
        }
        if (Following && Hero != null) _focusGoal = Hero() with { Y = 0 };
        _focusGoal = Limit(_focusGoal);

        float k = 1 - Mathf.Exp(-12 * dt);
        _yaw = Mathf.Lerp(_yaw, _yawGoal, k);
        _pitch = Mathf.Lerp(_pitch, _pitchGoal, k);
        _distance = Mathf.Lerp(_distance, _distanceGoal, k);
        _focus = _focus.Lerp(_focusGoal, k);

        var basis = new Basis(Vector3.Up, _yaw) * new Basis(Vector3.Right, -_pitch);
        Transform = new Transform3D(basis, _focus + basis.Z * _distance);
    }

    /// <summary>Para onde o mouse encostado na borda empurra o mapa, no referencial da tela.</summary>
    private Vector3 Edge()
    {
        // Arrastando ou girando, a borda não interfere; sem foco, o mouse é de outro programa.
        if (_mouse is not { } at || !(Automation.Running || GetWindow().HasFocus())
            || Input.IsMouseButtonPressed(MouseButton.Right) || Input.IsMouseButtonPressed(MouseButton.Middle)
            || Input.IsPhysicalKeyPressed(Key.Space))
            return Vector3.Zero;
        Vector2 screen = GetViewport().GetVisibleRect().Size;
        float x = at.X <= EdgeWidth ? -1 : at.X >= screen.X - EdgeWidth ? 1 : 0;
        float z = at.Y <= EdgeWidth ? -1 : at.Y >= screen.Y - EdgeWidth ? 1 : 0;
        return new Vector3(x, 0, z);
    }

    private static float Held(Key key) => Input.IsPhysicalKeyPressed(key) ? 1 : 0;
}
