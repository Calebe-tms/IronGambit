namespace IronGambit.Sim;

/// <summary>
/// Teste de ataque do Lab: um ou mais atacantes contra um alvo escolhido. O alvo fica no lugar, sem revidar,
/// a menos que se peça o contrário; o empurrão vale do mesmo jeito.
/// </summary>
public sealed class AttackDrill : Battle
{
    private readonly bool _fightsBack;

    public AttackDrill(UnitDef attacker, int count, UnitDef target, Vec2 center, float distance, bool fightsBack, ulong seed = 1) : base(seed)
    {
        _fightsBack = fightsBack;
        for (int i = 0; i < count; i++)
            AddUnit(attacker, 0, center + new Vec2(-distance / 2 - i / 5 * 1.6f, (i % 5 - (Math.Min(count, 5) - 1) / 2f) * 1.6f));
        Target = AddUnit(target, 1, center + new Vec2(distance / 2, 0));
    }

    public Unit Target { get; }

    protected override bool Obey(Unit u) => !_fightsBack && u == Target;

    // O teste não acaba: a tela é que recomeça.
    protected override void CheckEnd() { }
}
