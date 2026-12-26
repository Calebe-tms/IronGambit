using System.Text.Json;
using System.Text.Json.Serialization;

namespace IronGambit.Sim;

/// <summary>Building: construção alta, segura tiros. Os outros só atrapalham o caminho.</summary>
public enum ObstacleKind { Building, Rubble, Wreck, Fountain }

public readonly record struct Obstacle(ObstacleKind Kind, float X, float Y, float Radius)
{
    [JsonIgnore] public Vec2 Pos => new(X, Y);
}

/// <summary>Campo de batalha. O arquivo descreve só o lado esquerdo e o meio; o direito é o espelho.</summary>
public sealed record MapDef(string Name, float HalfX, float HalfY, float CoreX, float BuildLimitX, float CenterRadius, Obstacle[] Obstacles)
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        RespectRequiredConstructorParameters = true, Converters = { new JsonStringEnumConverter() },
    };

    public static MapDef Parse(string json)
    {
        var half = JsonSerializer.Deserialize<MapDef>(json, Options)!;
        return half with { Obstacles = [.. half.Obstacles, .. half.Obstacles.Where(o => o.X != 0).Select(o => o with { X = -o.X })] };
    }

    public Vec2 Core(int team) => new(team == 0 ? -CoreX : CoreX, 0);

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
