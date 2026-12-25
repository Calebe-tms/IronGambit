using System.Collections.Generic;
using Godot;

namespace RobotChess;

/// <summary>Aparência de uma unidade no campo.</summary>
public interface IUnitView
{
    Vector3 Position { get; }
    /// <summary>Altura onde os tiros inimigos acertam.</summary>
    float CenterHeight { get; }
    /// <summary>Pontos onde pés pesados tocaram o chão neste quadro.</summary>
    IEnumerable<Vector3> Footfalls { get; }

    void Animate(Vector3 position, Vector3 velocity, Vector3 facing, float dt);
    /// <summary>Dispara e devolve a posição da boca da arma no mundo.</summary>
    Vector3 Fire();
    void Hide();
}

public static class Motion
{
    /// <summary>Ângulo em Y para um objeto cuja frente é -Z.</summary>
    public static float Yaw(Vector3 dir) => Mathf.Atan2(-dir.X, -dir.Z);
    /// <summary>Fator de suavização que não depende do FPS.</summary>
    public static float Smooth(float rate, float dt) => 1 - Mathf.Exp(-rate * dt);
}
