using System.Globalization;

namespace IronGambit.Sim;

/// <summary>Números escritos como o jogo os mostra.</summary>
public static class Format
{
    public static string Number(float value) => value.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', ',');
    public static string Seconds(int ticks) => $"{Number(ticks * Battle.Dt)} s";
    /// <summary>Com uma casa.</summary>
    public static string Meters(float value) => $"{Number(MathF.Round(value, 1))} m";
}

/// <summary>
/// Um atributo de unidade, com o nome usado em docs/jogo/unidades/atributos.md. Atributo novo entra só em <see cref="All"/>:
/// o Lab, a comparação e as fichas leem daqui.
/// </summary>
/// <param name="Has">Se a unidade tem este atributo; quem não tem fica fora do Lab.</param>
/// <param name="InSheet">Se entra na tabela gerada da ficha.</param>
public sealed record UnitAttribute(string Name, Func<UnitDef, string> Value, Func<UnitDef, bool> Has, bool InSheet = true)
{
    private static bool Always(UnitDef d) => true;

    public static readonly IReadOnlyList<UnitAttribute> All =
    [
        new("Vida", d => Format.Number(d.MaxHp), Always),
        new("Blindagem", d => Format.Number(d.Armor), Always),
        new("Escudo frontal", d => $"{Format.Number(d.Shield * 100)}%", d => d.Shield > 0, InSheet: false),
        new("Dano normal", d => Format.Number(d.Damage), Always),
        new("Dano por segundo", d => Format.Number(d.DamagePerSecond), Always, InSheet: false),
        new("Intervalo de ataque", d => Format.Seconds(d.ShotTicks), Always),
        new("Preparo", d => Format.Seconds(d.WindupTicks), d => d.WindupTicks > 0),
        new("Alcance", d => $"{Format.Number(d.Range)} m", Always),
        new("Projétil", d => d.Melee ? "não usa" : $"{Format.Number(d.ProjectileSpeed)} m/s", d => !d.Melee),
        new("Área", d => $"{Format.Number(d.SplashRadius)} m", d => d.SplashRadius > 0),
        new("Velocidade", d => $"{Format.Number(d.Speed)} m/s", Always),
        new("Arranque", d => d.PounceRange > 0 ? $"bote de até {Format.Number(d.PounceRange)} m{(d.PounceCooldownTicks == 0 ? ", uma vez" : "")}" : "não tem", d => d.PounceRange > 0),
        new("Giro", d => d.TurnSpeed > 0 ? $"{Format.Number(d.TurnSpeed)}°/s" : "na hora", Always),
        new("Tamanho (raio)", d => $"{Format.Number(d.Radius)} m", Always),
        new("Peso", d => Format.Number(d.Weight), Always),
        new("Voo", d => d.Flying ? "sim" : "não", Always),
        new("Cura", d => $"{Format.Number(d.Heal)}/s", d => d.Heal > 0),
    ];
}
