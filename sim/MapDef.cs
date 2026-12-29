namespace IronGambit.Sim;

/// <summary>Building: construção alta, segura tiros. Os outros só atrapalham o caminho.</summary>
public enum ObstacleKind { Building, Rubble, Wreck, Fountain }

public readonly record struct Obstacle(ObstacleKind Kind, float X, float Y, float Radius)
{
    public Vec2 Pos => new(X, Y);
}

/// <summary>Campo de batalha.</summary>
public sealed record MapDef(string Name, float HalfX, float HalfY, Obstacle[] Obstacles)
{
    /// <summary>Nos mapas redondos, até onde se anda a partir do centro.</summary>
    public float Radius { get; init; } = float.PositiveInfinity;

    /// <summary>Verdadeiro se nenhuma construção corta a linha de tiro.</summary>
    public bool CanSee(Vec2 a, Vec2 b)
    {
        Vec2 d = b - a;
        float lengthSq = MathF.Max(d.LengthSquared, 0.0001f);
        foreach (var o in Obstacles)
        {
            if (o.Kind != ObstacleKind.Building) continue;
            Vec2 toRock = o.Pos - a;
            float t = Math.Clamp((toRock.X * d.X + toRock.Y * d.Y) / lengthSq, 0, 1);
            // Tiro de raspão na quina passa.
            float r = o.Radius * 0.8f;
            if ((a + d * t - o.Pos).LengthSquared < r * r) return false;
        }
        return true;
    }
}
