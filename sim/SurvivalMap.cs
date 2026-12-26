namespace IronGambit.Sim;

/// <summary>Jazida de metal. Acaba.</summary>
public sealed class Deposit(Vec2 pos, int amount)
{
    public Vec2 Pos { get; } = pos;
    public int Total { get; } = amount;
    public int Left { get; internal set; } = amount;
}

/// <summary>Mapa da Sobrevivência, sorteado pela semente: base no centro, ruínas e jazidas em volta.</summary>
public static class SurvivalMap
{
    public const float Half = 240;

    public static (MapDef Map, List<Deposit> Deposits) Create(ulong seed)
    {
        var rng = new Rng(seed * 31 + 7);
        var deposits = new List<Deposit>();
        var obstacles = new List<Obstacle>();

        // Anéis: quanto mais longe, mais metal. Os primeiros ficam sempre ao alcance da base.
        foreach (var (count, near, far, amount) in ((int, float, float, int)[])[(3, 36, 44, 700), (5, 62, 85, 1000), (8, 100, 150, 1800), (10, 165, 225, 3000)])
            for (int i = 0; i < count; i++)
            {
                float angle = MathF.Tau * (i + rng.Range(0.15f, 0.85f)) / count, distance = rng.Range(near, far);
                deposits.Add(new Deposit(new Vec2(MathF.Cos(angle), MathF.Sin(angle)) * distance, amount));
            }

        for (int tries = 0; tries < 4000 && obstacles.Count < 110; tries++)
        {
            var at = new Vec2(rng.Range(-Half + 12, Half - 12), rng.Range(-Half + 12, Half - 12));
            bool building = rng.NextInt(3) != 0;
            float radius = building ? rng.Range(3, 6.5f) : rng.Range(1, 2.2f);
            if (at.Length < 66 || deposits.Any(d => (d.Pos - at).Length < radius + 9)
                || obstacles.Any(o => (o.Pos - at).Length < radius + o.Radius + 8)) continue;
            obstacles.Add(new Obstacle(building ? ObstacleKind.Building : ObstacleKind.Rubble, at.X, at.Y, radius));
        }
        return (new MapDef("Sobrevivência", Half, Half, 0, 0, 0, [.. obstacles]), deposits);
    }
}
