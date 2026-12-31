using System;
using Godot;

namespace IronGambit;

/// <summary>
/// Câmera de estratégia como em Age of Empires e LoL: o mouse na borda da tela, as setas ou WASD movem o mapa;
/// o botão direito ou Q/E gira, a roda dá zoom, o botão do meio arrasta e F11 alterna a tela cheia.
/// </summary>
public partial class RtsCamera : Camera3D
{
    /// <summary>Até onde o foco pode ir a partir do centro.</summary>
    public Vector2 PanLimit { get; set; } = new(34, 24);
    public float MaxDistance { get; set; } = 75;
    /// <summary>Desligado onde o botão direito dá ordens.</summary>
    public bool RightDragTurns { get; set; } = true;
    /// <summary>Segurar espaço e mover o mouse arrasta o mapa.</summary>
    public bool SpaceDrags { get; set; }
    private const float MinDistance = 8;
    /// <summary>Altura do chão em (x, z), nos mapas com relevo: o foco acompanha e a câmera não entra na rocha.</summary>
    public Func<float, float, float>? GroundHeight { get; set; }
    private float _height;
    /// <summary>Faixa junto à borda que move o mapa, em pixels da tela de 1920×1080.</summary>
    private const float EdgeWidth = 14;

    /// <summary>Última posição do mouse; nula enquanto ele está fora da janela.</summary>
    private Vector2? _mouse;

    private Vector3 _focus, _focusGoal;
    private float _yaw, _yawGoal, _pitch, _pitchGoal, _distance, _distanceGoal;

    public RtsCamera()
    {
        Fov = 40;
        Far = 1600;
        ShowBattle();
    }

    public void ShowBattle() => SetView(0, 45, 54, new Vector3(2, 0, -5));

    /// <summary>Campo deslocado para a direita, livre do painel do laboratório.</summary>
    public void ShowLab() => SetView(0, 48, 56, new Vector3(-6, 0, -4));

    /// <summary>Ângulos em graus. Aplica na hora, sem suavizar.</summary>
    public void SetView(float yaw, float pitch, float distance, Vector3 focus)
    {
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

    /// <summary>Leva o foco a um ponto do chão, suavemente.</summary>
    public void FocusOn(Vector3 point) => _focusGoal = point;
    public Vector3 Focus => _focus;

    /// <summary>Gira e inclina suavemente, em graus.</summary>
    public void TurnTo(float yaw, float pitch)
    {
        _yawGoal = Mathf.DegToRad(yaw);
        _pitchGoal = Mathf.DegToRad(pitch);
    }

    /// <summary>O ponto do chão sob o mouse, contando o relevo.</summary>
    public Vector3? GroundAt(Vector2 mouse)
    {
        if (Ground(mouse) is not { } flat) return null;
        if (GroundHeight == null) return flat;
        Vector3 from = ProjectRayOrigin(mouse), way = ProjectRayNormal(mouse);
        for (float t = 0; t < 1200; t += 1)
        {
            var p = from + way * t;
            if (p.Y <= GroundHeight(p.X, p.Z)) return p;
        }
        return flat;
    }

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

    public override void _ExitTree() => Input.MouseMode = Input.MouseModeEnum.Visible;

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.F11 }) ToggleFullscreen();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true } button)
        {
            float factor = button.ButtonIndex switch { MouseButton.WheelUp => 0.88f, MouseButton.WheelDown => 1 / 0.88f, _ => 1 };
            _distanceGoal = Mathf.Clamp(_distanceGoal * factor, MinDistance, MaxDistance);
        }
        else if (e is InputEventMouseMotion motion && RightDragTurns && (motion.ButtonMask & MouseButtonMask.Right) != 0)
        {
            _yawGoal -= motion.Relative.X * 0.005f;
            _pitchGoal = Mathf.Clamp(_pitchGoal + motion.Relative.Y * 0.004f, Mathf.DegToRad(12), Mathf.DegToRad(85));
        }
        else if (e is InputEventMouseMotion drag && ((drag.ButtonMask & MouseButtonMask.Middle) != 0 || (SpaceDrags && Input.IsPhysicalKeyPressed(Key.Space)))
            && Ground(drag.Position - drag.Relative) is { } from && Ground(drag.Position) is { } to)
        {
            // O chão acompanha o mouse, sem suavizar.
            _focus = _focusGoal = Limit(_focus + from - to);
        }
    }

    private Vector3? Ground(Vector2 mouse) =>
        new Plane(Vector3.Up, 0).IntersectsRay(ProjectRayOrigin(mouse), ProjectRayNormal(mouse));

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
            _focusGoal += pan.Rotated(Vector3.Up, _yaw) * _distance * 0.9f * dt;
        _focusGoal = Limit(_focusGoal);

        float k = 1 - Mathf.Exp(-12 * dt);
        _yaw = Mathf.Lerp(_yaw, _yawGoal, k);
        _pitch = Mathf.Lerp(_pitch, _pitchGoal, k);
        _distance = Mathf.Lerp(_distance, _distanceGoal, k);
        _focus = _focus.Lerp(_focusGoal, k);

        var basis = new Basis(Vector3.Up, _yaw) * new Basis(Vector3.Right, -_pitch);
        Vector3 position = _focus + basis.Z * _distance;
        if (GroundHeight != null)
        {
            _height = Mathf.Lerp(_height, GroundHeight(_focus.X, _focus.Z), 1 - Mathf.Exp(-6 * dt));
            position.Y = Mathf.Max(position.Y + _height * Mathf.Clamp((110 - _distance) / 60, 0, 1), // de longe, o relevo não balança a câmera
                GroundHeight(position.X, position.Z) + 3);
        }

        Transform = new Transform3D(basis, position);
    }

    /// <summary>Para onde o mouse encostado na borda empurra o mapa, no referencial da tela.</summary>
    private Vector3 Edge()
    {
        // Arrastando ou girando, a borda não interfere; sem foco, o mouse é de outro programa.
        if (_mouse is not { } at || !(Automation.Running || GetWindow().HasFocus())
            || Input.IsMouseButtonPressed(MouseButton.Right) || Input.IsMouseButtonPressed(MouseButton.Middle)
            || (SpaceDrags && Input.IsPhysicalKeyPressed(Key.Space)))
            return Vector3.Zero;
        Vector2 screen = GetViewport().GetVisibleRect().Size;
        float x = at.X <= EdgeWidth ? -1 : at.X >= screen.X - EdgeWidth ? 1 : 0;
        float z = at.Y <= EdgeWidth ? -1 : at.Y >= screen.Y - EdgeWidth ? 1 : 0;
        return new Vector3(x, 0, z);
    }

    private static float Held(Key key) => Input.IsPhysicalKeyPressed(key) ? 1 : 0;
}
