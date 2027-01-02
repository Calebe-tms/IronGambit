using Godot;

namespace IronGambit;

/// <summary>Câmera de vitrine: arrastar gira em volta do robô, a roda aproxima e dois cliques voltam ao início.</summary>
public partial class OrbitCamera : Camera3D
{
    private static readonly Vector2 Start = new(35, 14);

    private float _yaw, _yawGoal, _pitch, _pitchGoal, _distance = 10, _distanceGoal = 10, _fit = 10;
    private Vector3 _focus;

    /// <summary>Quanto o centro livre da tela fica à esquerda do meio, em alturas da tela.</summary>
    public float Shift { get; set; }
    /// <summary>Para a direita da tela, no chão.</summary>
    public Vector3 Right => Vector3.Right.Rotated(Vector3.Up, _yaw);

    /// <summary>Gira devagar enquanto ninguém mexe.</summary>
    public bool AutoTurn { get; set; } = true;
    public event System.Action? Dragged;

    public OrbitCamera()
    {
        (Fov, Near, Far) = (35, 0.05f, 200);
        (_yaw, _pitch) = (_yawGoal, _pitchGoal) = (Mathf.DegToRad(Start.X), Mathf.DegToRad(Start.Y));
    }

    /// <summary>Enquadra um robô com o centro e a distância dados.</summary>
    public void Fit(Vector3 focus, float distance)
    {
        (_focus, _fit) = (focus, distance);
        _distance = _distanceGoal = distance;
    }

    /// <summary>Giro, inclinação (radianos) e distância em relação ao enquadramento.</summary>
    public float[] View
    {
        get => [_yawGoal, _pitchGoal, _distanceGoal / _fit];
        set => (_yaw, _pitch, _distance) = (_yawGoal, _pitchGoal, _distanceGoal) = (value[0], value[1], value[2] * _fit);
    }

    /// <summary>Vai até o ângulo dado, em graus, pelo caminho mais curto.</summary>
    public void LookFrom(float yaw, float pitch)
    {
        _yawGoal = _yaw + Mathf.Wrap(Mathf.DegToRad(yaw) - _yaw, -Mathf.Pi, Mathf.Pi);
        _pitchGoal = Mathf.DegToRad(pitch);
        _distanceGoal = _fit;
    }

    /// <summary>Vai para um ângulo e uma distância em metros, mesmo fora do enquadramento.</summary>
    public void LookFromAfar(float pitch, float distance)
    {
        _pitchGoal = Mathf.DegToRad(pitch);
        _distanceGoal = distance;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true } button)
        {
            float factor = button.ButtonIndex switch { MouseButton.WheelUp => 0.88f, MouseButton.WheelDown => 1 / 0.88f, _ => 1 };
            _distanceGoal = Mathf.Clamp(_distanceGoal * factor, _fit * 0.25f, Mathf.Max(_fit * 2.2f, _distanceGoal));
            if (button is { ButtonIndex: MouseButton.Left, DoubleClick: true }) LookFrom(Start.X, Start.Y);
        }
        else if (e is InputEventMouseMotion motion && motion.ButtonMask != 0)
        {
            _yawGoal -= motion.Relative.X * 0.007f;
            _pitchGoal = Mathf.Clamp(_pitchGoal + motion.Relative.Y * 0.006f, -1.5f, 1.55f);
            Dragged?.Invoke();
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta, k = Motion.Smooth(10, dt);
        if (AutoTurn) _yawGoal += 0.25f * dt;
        _yaw = Mathf.Lerp(_yaw, _yawGoal, k);
        _pitch = Mathf.Lerp(_pitch, _pitchGoal, k);
        _distance = Mathf.Lerp(_distance, _distanceGoal, k);
        var basis = new Basis(Vector3.Up, _yaw) * new Basis(Vector3.Right, -_pitch);
        Transform = new Transform3D(basis, _focus + basis.Z * _distance);
        HOffset = Shift * 2 * _distance * Mathf.Tan(Mathf.DegToRad(Fov / 2));
    }
}
