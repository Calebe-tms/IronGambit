using Godot;

namespace IronGambit;

/// <summary>Câmera de estratégia: botão direito arrasta o mapa, roda dá zoom, botão do meio ou Q/E gira, WASD move.</summary>
public partial class RtsCamera : Camera3D
{
    /// <summary>Até onde o foco pode ir a partir do centro.</summary>
    public Vector2 PanLimit { get; set; } = new(34, 24);
    public float MaxDistance { get; set; } = 75;
    private const float MinDistance = 8;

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

    /// <summary>Leva o foco a um ponto do chão, suavemente.</summary>
    public void FocusOn(Vector3 point) => _focusGoal = point;

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true } button)
        {
            float factor = button.ButtonIndex switch { MouseButton.WheelUp => 0.88f, MouseButton.WheelDown => 1 / 0.88f, _ => 1 };
            _distanceGoal = Mathf.Clamp(_distanceGoal * factor, MinDistance, MaxDistance);
        }
        else if (e is InputEventMouseMotion motion && (motion.ButtonMask & MouseButtonMask.Middle) != 0)
        {
            _yawGoal -= motion.Relative.X * 0.005f;
            _pitchGoal = Mathf.Clamp(_pitchGoal + motion.Relative.Y * 0.004f, Mathf.DegToRad(12), Mathf.DegToRad(85));
        }
        else if (e is InputEventMouseMotion drag && (drag.ButtonMask & MouseButtonMask.Right) != 0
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
        var pan = new Vector3(Held(Key.D) - Held(Key.A), 0, Held(Key.S) - Held(Key.W));
        if (pan != Vector3.Zero)
            _focusGoal += pan.Normalized().Rotated(Vector3.Up, _yaw) * _distance * 0.8f * dt;
        _focusGoal = Limit(_focusGoal);

        float k = 1 - Mathf.Exp(-12 * dt);
        _yaw = Mathf.Lerp(_yaw, _yawGoal, k);
        _pitch = Mathf.Lerp(_pitch, _pitchGoal, k);
        _distance = Mathf.Lerp(_distance, _distanceGoal, k);
        _focus = _focus.Lerp(_focusGoal, k);

        var basis = new Basis(Vector3.Up, _yaw) * new Basis(Vector3.Right, -_pitch);
        Vector3 position = _focus + basis.Z * _distance;

        Transform = new Transform3D(basis, position);
    }

    private static float Held(Key key) => Input.IsPhysicalKeyPressed(key) ? 1 : 0;
}
