using Godot;

namespace IronGambit;

/// <summary>Câmera de estratégia: WASD move, roda dá zoom, botão direito ou Q/E gira.</summary>
public partial class RtsCamera : Camera3D
{
    private static readonly Vector2 PanLimit = new(34, 24);
    private const float MinDistance = 8, MaxDistance = 75;

    private Vector3 _focus, _focusGoal;
    private readonly FastNoiseLite _noise = new() { Frequency = 1 };
    private float _shake, _time;
    private float _yaw, _yawGoal, _pitch, _pitchGoal, _distance, _distanceGoal;

    public RtsCamera()
    {
        Fov = 40;
        Far = 500;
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

    /// <summary>Tremor de 0 a 1; enfraquece com a distância até a origem.</summary>
    public void Shake(float amount, Vector3 origin) =>
        _shake = Mathf.Min(1, _shake + amount * Mathf.Clamp(35 / Position.DistanceTo(origin), 0.3f, 1.3f));

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true } button)
        {
            float factor = button.ButtonIndex switch { MouseButton.WheelUp => 0.88f, MouseButton.WheelDown => 1 / 0.88f, _ => 1 };
            _distanceGoal = Mathf.Clamp(_distanceGoal * factor, MinDistance, MaxDistance);
        }
        else if (e is InputEventMouseMotion motion && (motion.ButtonMask & (MouseButtonMask.Right | MouseButtonMask.Middle)) != 0)
        {
            _yawGoal -= motion.Relative.X * 0.005f;
            _pitchGoal = Mathf.Clamp(_pitchGoal + motion.Relative.Y * 0.004f, Mathf.DegToRad(12), Mathf.DegToRad(85));
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _yawGoal += (Held(Key.E) - Held(Key.Q)) * 1.8f * dt;
        var pan = new Vector3(Held(Key.D) - Held(Key.A), 0, Held(Key.S) - Held(Key.W));
        if (pan != Vector3.Zero)
            _focusGoal += pan.Normalized().Rotated(Vector3.Up, _yaw) * _distance * 0.8f * dt;
        _focusGoal.X = Mathf.Clamp(_focusGoal.X, -PanLimit.X, PanLimit.X);
        _focusGoal.Z = Mathf.Clamp(_focusGoal.Z, -PanLimit.Y, PanLimit.Y);

        float k = 1 - Mathf.Exp(-12 * dt);
        _yaw = Mathf.Lerp(_yaw, _yawGoal, k);
        _pitch = Mathf.Lerp(_pitch, _pitchGoal, k);
        _distance = Mathf.Lerp(_distance, _distanceGoal, k);
        _focus = _focus.Lerp(_focusGoal, k);

        var basis = new Basis(Vector3.Up, _yaw) * new Basis(Vector3.Right, -_pitch);
        Vector3 position = _focus + basis.Z * _distance;

        _time += dt;
        _shake = Mathf.Max(0, _shake - dt * 1.6f);
        float angle = _shake * _shake * 0.035f;
        Vector3 Noise(float t) => new(_noise.GetNoise2D(t, 0), _noise.GetNoise2D(t, 50), _noise.GetNoise2D(t, 100));
        basis *= Basis.FromEuler(Noise(_time * 18) * angle);
        Transform = new Transform3D(basis, position);
    }

    private static float Held(Key key) => Input.IsPhysicalKeyPressed(key) ? 1 : 0;
}
