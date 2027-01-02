using System.Collections.Generic;
using Godot;

namespace IronGambit;

/// <summary>Aparência de uma unidade no campo.</summary>
public interface IUnitView
{
    Vector3 Position { get; }
    /// <summary>Altura onde os tiros inimigos acertam.</summary>
    float CenterHeight { get; }
    /// <summary>Pontos onde pés pesados tocaram o chão neste quadro.</summary>
    IEnumerable<Vector3> Footfalls { get; }
    /// <summary>Força da poeira e do tremor de cada passo; 1 é o gigante.</summary>
    float StepWeight => 1;
    /// <summary>Meio tamanho de quem é mais comprido que alto, para o hangar enquadrar; 0 usa a altura e o raio.</summary>
    float Extent => 0;
    /// <summary>Velocidade do andar no palco, em m/s; 0 usa a da ficha.</summary>
    float WalkSpeed => 0;
    /// <summary>No ar, no meio do bote. Quem não salta ignora.</summary>
    bool Leaping { set { } }
    /// <summary>Preparando o golpe: a animação pode começar antes do dano. Quem não mostra o preparo ignora.</summary>
    bool WindingUp { set { } }

    void Animate(Vector3 position, Vector3 velocity, Vector3 facing, float dt);
    /// <summary>Dispara e devolve a posição da boca da arma no mundo.</summary>
    Vector3 Fire();
    void Hide();
}

/// <summary>Unidade grande: desaba e deixa a carcaça no campo.</summary>
public interface IHeavyView : IUnitView
{
    /// <summary>Duração da queda, em segundos.</summary>
    float FallTime { get; }
    /// <summary>Cai inteira, soltando fumaça, e some ao bater no chão, sem explosão grande nem carcaça.</summary>
    bool Light => false;
    /// <summary>Solta chama e fumaça enquanto cai inteira.</summary>
    bool Burns => true;
    void StartFall();
    void AdvanceFall(float dt);
    /// <summary>Deixa a carcaça queimada no campo.</summary>
    void BecomeWreck();
}

public static class Motion
{
    /// <summary>Ângulo em Y para um objeto cuja frente é -Z.</summary>
    public static float Yaw(Vector3 dir) => Mathf.Atan2(-dir.X, -dir.Z);
    /// <summary>Fator de suavização que não depende do FPS.</summary>
    public static float Smooth(float rate, float dt) => 1 - Mathf.Exp(-rate * dt);
}
