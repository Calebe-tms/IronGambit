namespace IronGambit.Sim;

public enum OrderKind { Build, Sell, Toggle }

/// <summary>Tudo o que um jogador pode fazer. Em rede, basta trocar estas ordens.</summary>
public readonly record struct Order(int Team, OrderKind Kind, string Def, Vec2 Pos);

public enum BuildCheck { Ok, NoMoney, OutOfZone, Occupied, Limit, BlocksPath }

/// <summary>Um modo em que se constrói: o que o cursor de construção precisa saber.</summary>
public interface IBuildSite
{
    bool Finished { get; }
    BuildCheck CanBuild(int team, StructureDef def, Vec2 pos);
    Unit? StructureAt(Vec2 pos);
    void Issue(Order order);
}

/// <summary>A malha de construção e o espaço que as construções ocupam.</summary>
public static class Building
{
    /// <summary>Lado do quadrado da malha de construção, em metros.</summary>
    public const float Cell = 2;
    public const float SellRefund = 0.5f;

    /// <summary>Encaixa a construção na malha.</summary>
    public static Vec2 Snap(StructureDef def, Vec2 pos)
    {
        static float Axis(float v, float size)
        {
            float shift = (int)(size / Cell) % 2 == 0 ? 0 : Cell / 2;
            return MathF.Floor((v - shift) / Cell + 0.5f) * Cell + shift;
        }
        return new(Axis(pos.X, def.SizeX), Axis(pos.Y, def.SizeY));
    }

    /// <summary>Parte de um deslocamento que fica fora do retângulo; zero quando está dentro.</summary>
    internal static Vec2 Outside(Vec2 d, float halfX, float halfY) =>
        new(d.X - Math.Clamp(d.X, -halfX, halfX), d.Y - Math.Clamp(d.Y, -halfY, halfY));

    /// <summary>Ninguém atravessa rocha, construção ou a borda do mapa.</summary>
    internal static void PushOut(List<Unit> units, MapDef map)
    {
        var solids = units.Where(u => u is { Alive: true, Structure: not null }).ToArray();
        foreach (var u in units)
        {
            if (!u.Alive || u.Structure != null) continue;
            float r = u.Def.Radius;
            if (u.Def.Flying)
            {
                // Só a borda do mapa segura quem voa.
                float fromCenter = u.Pos.Length;
                if (fromCenter > map.Radius - r) u.Pos *= (map.Radius - r) / fromCenter;
                continue;
            }
            foreach (var o in map.Obstacles)
            {
                Vec2 d = u.Pos - o.Pos;
                float min = o.Radius + r, distSq = d.LengthSquared;
                if (distSq >= min * min) continue;
                float dist = MathF.Sqrt(distSq);
                u.Pos = o.Pos + (dist > 0.001f ? d * (min / dist) : new Vec2(0, min));
            }
            foreach (var wall in solids)
            {
                var s = wall.Structure!;
                Vec2 d = u.Pos - wall.Pos;
                float halfX = s.SizeX / 2, halfY = s.SizeY / 2;
                if (MathF.Abs(d.X) >= halfX + r || MathF.Abs(d.Y) >= halfY + r) continue;
                Vec2 away = Outside(d, halfX, halfY);
                float dist = away.Length;
                if (dist >= r) continue;
                if (dist > 0.001f) u.Pos += away * ((r - dist) / dist);
                else if (halfX - MathF.Abs(d.X) < halfY - MathF.Abs(d.Y)) u.Pos += new Vec2((d.X < 0 ? -1 : 1) * (halfX + r) - d.X, 0);
                else u.Pos += new Vec2(0, (d.Y < 0 ? -1 : 1) * (halfY + r) - d.Y);
            }
            u.Pos = new Vec2(Math.Clamp(u.Pos.X, r - map.HalfX, map.HalfX - r), Math.Clamp(u.Pos.Y, r - map.HalfY, map.HalfY - r));
            float center = u.Pos.Length;
            if (center > map.Radius - r) u.Pos *= (map.Radius - r) / center;
        }
    }
}
