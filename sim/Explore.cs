namespace IronGambit.Sim;

/// <summary>
/// Passeio pelo território: só o herói, sem inimigos (é dia), para conferir caminhos e pontos.
/// Guarda também a névoa: o que nunca foi visto, o que já foi explorado e o que está à vista.
/// </summary>
public sealed class Explore : Battle
{
    public const float FogCell = 4;
    public const int FogSize = (int)(Territory.Half * 2 / FogCell);
    public const byte Unseen = 0, Explored = 1, Visible = 2;
    private const float HeroSight = 60, BaseSight = 135;

    private readonly Territory _land;
    private readonly PathFinder _finder;
    private readonly byte[] _fog = new byte[FogSize * FogSize];
    private List<Vec2> _way = [];
    private int _step;
    private Vec2 _lit;

    public Unit Hero { get; }
    public Territory.Point Hive { get; }
    public IReadOnlyList<byte> Fog => _fog;
    /// <summary>Sobe a cada mudança da névoa.</summary>
    public int FogRevision { get; private set; }

    public Explore(MatchRules rules, Territory land, ulong seed = 1) : base(seed)
    {
        _land = land;
        _finder = new PathFinder(land);
        Hive = land.Hives[(int)(seed % (ulong)land.Hives.Length)];
        var hero = rules.Units.First(d => d.Id == "hero");
        Hero = Spawn(hero, 0, land.Base + new Vec2(0, 22));
        _lit = Hero.Pos;
        Light(land.Base, BaseSight, Visible);
        Look();
    }

    /// <summary>Manda o herói andar. Um ponto dentro da rocha vira o chão livre mais próximo.</summary>
    public Vec2 MoveTo(Vec2 point)
    {
        point = Free(point);
        _way = _finder.Find(Hero.Pos, point);
        _step = 0;
        return _way.Count > 0 ? _way[^1] : Hero.Pos;
    }

    public bool Walking => _step < _way.Count;
    /// <summary>O caminho que falta.</summary>
    public IEnumerable<Vec2> Ahead => _way.Skip(_step);

    public byte SeenAt(Vec2 p) => _fog[FogAt(p.Y) * FogSize + FogAt(p.X)];
    private static int FogAt(float v) => Math.Clamp((int)((v + Territory.Half) / FogCell), 0, FogSize - 1);

    public void RevealAll()
    {
        Array.Fill(_fog, Visible);
        FogRevision++;
    }

    private Vec2 Free(Vec2 point)
    {
        if (!_land.Blocked(point)) return point;
        for (float r = 2; r < Territory.Half * 2; r += 2)
            for (int i = 0; i < 32; i++)
            {
                var at = point + new Vec2(MathF.Cos(i * MathF.Tau / 32), MathF.Sin(i * MathF.Tau / 32)) * r;
                if (!_land.Blocked(at)) return at;
            }
        return Hero.Pos;
    }

    private void Light(Vec2 at, float radius, byte level)
    {
        for (int y = FogAt(at.Y - radius); y <= FogAt(at.Y + radius); y++)
            for (int x = FogAt(at.X - radius); x <= FogAt(at.X + radius); x++)
            {
                var center = new Vec2((x + 0.5f) * FogCell - Territory.Half, (y + 0.5f) * FogCell - Territory.Half);
                if ((center - at).LengthSquared > radius * radius) continue;
                // O que a base vê continua à vista.
                if (level == Explored && (center - _land.Base).LengthSquared <= BaseSight * BaseSight) continue;
                _fog[y * FogSize + x] = level;
            }
    }

    private void Look()
    {
        Light(_lit, HeroSight, Explored);
        _lit = Hero.Pos;
        Light(_lit, HeroSight, Visible);
        FogRevision++;
    }

    protected override void BeginStep()
    {
        if ((Hero.Pos - _lit).LengthSquared > FogCell * FogCell) Look();
    }

    protected override Unit? ChooseTarget(Unit u) => null;

    protected override bool Obey(Unit u)
    {
        if (u != Hero || !Walking) return false;
        Vec2 way = _way[_step] - u.Pos;
        float length = way.Length;
        while (length < 0.5f)
        {
            if (++_step >= _way.Count) return false;
            way = _way[_step] - u.Pos;
            length = way.Length;
        }
        Vec2 dir = way * (1 / length);
        Turn(u, dir);
        u.Move = dir * MathF.Min(u.Def.Speed * Dt, length);
        return true;
    }

    protected override void Constrain()
    {
        if (!_land.Blocked(Hero.Pos)) return;
        // Escorrega pela rocha em vez de entrar nela.
        Vec2 x = new(Hero.Pos.X, Hero.PrevPos.Y), y = new(Hero.PrevPos.X, Hero.Pos.Y);
        Hero.Pos = !_land.Blocked(x) ? x : !_land.Blocked(y) ? y : Hero.PrevPos;
    }

    protected override void CheckEnd() { }
}
