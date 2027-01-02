using System;
using Godot;

namespace IronGambit;

/// <summary>
/// A câmera de todos os mapas. As regras de controle ficam só aqui e em <see cref="MapControls"/> (mover e zoom, que a
/// planta também usa): a tela não trata tecla nem botão de câmera,
/// só informa o que ela tem (limites, herói, base, mapa grande). Borda, setas, WASD, botão do meio ou espaço + mouse
/// movem; botão direito arrastando ou Q/E giram; um clique direito manda andar; a roda dá zoom; um toque no espaço
/// segue o herói; B volta à base; N põe o norte para cima; M ou Tab abrem o mapa grande.
/// </summary>
public partial class RtsCamera : Camera3D
{
    /// <summary>Até onde o foco pode ir a partir do centro.</summary>
    public Vector2 PanLimit { get; set; } = new(34, 24);
    /// <summary>Onde está o herói, nas telas que têm um.</summary>
    public Func<Vector3>? Hero { get; set; }
    /// <summary>O que B faz: ir à base ou, sem base, voltar ao enquadramento do começo.</summary>
    public Action? Home { get => _controls.Home; set => _controls.Home = value; }
    /// <summary>Abre e fecha o mapa grande, nas telas que têm um.</summary>
    public Action? ToggleMap { get; set; }
    /// <summary>Clique direito num ponto do chão, sem arrastar.</summary>
    public event Action<Vector3>? Ordered;
    /// <summary>A câmera acompanha o herói até alguém mexer nela.</summary>
    public bool Following { get; private set; }

    private const float MinDistance = 8, MaxDistance = 230;
    /// <summary>Menos que isso, em pixels, é um clique ou um toque, não um arrasto.</summary>
    private const float Click = 8;

    private readonly MapControls _controls = new();
    private Vector2? _rightDown, _spaceDown;

    private Vector3 _focus, _focusGoal;
    private float _yaw, _yawGoal, _pitch, _pitchGoal, _distance, _distanceGoal;

    public RtsCamera()
    {
        Fov = 40;
        Far = 1600;
        AddChild(_controls);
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

    public override void _ExitTree() => _rightDown = _spaceDown = null;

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
            case Key.N: FaceNorth(); break;
            case Key.M or Key.Tab: ToggleMap?.Invoke(); break;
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
            _distanceGoal = Mathf.Clamp(_distanceGoal * MapControls.Zoom(button), MinDistance, MaxDistance);
        }
        else if (e is InputEventMouseMotion motion && (motion.ButtonMask & MouseButtonMask.Right) != 0)
        {
            _yawGoal -= motion.Relative.X * 0.005f;
            _pitchGoal = Mathf.Clamp(_pitchGoal + motion.Relative.Y * 0.004f, Mathf.DegToRad(12), Mathf.DegToRad(85));
        }
        else if (e is InputEventMouseMotion drag && _controls.Drags(drag)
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
        Vector2 way = _controls.Pan();
        if (way != Vector2.Zero)
        {
            Following = false;
            _focusGoal += new Vector3(way.X, 0, way.Y).Rotated(Vector3.Up, _yaw) * _distance * MapControls.PanSpeed * dt;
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

    private static float Held(Key key) => Input.IsPhysicalKeyPressed(key) ? 1 : 0;
}
