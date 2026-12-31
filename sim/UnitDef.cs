using System.Text.Json;

namespace IronGambit.Sim;

public sealed record UnitDef(
    string Id, string Name, float MaxHp, float Damage, float Range, float Speed,
    float Radius, int CooldownTicks, float ProjectileSpeed, float SplashRadius,
    string? StrongAgainst = null, float StrongFactor = 1,
    // Blindagem tira um valor fixo de cada golpe. Precisão e crítico são chances de 0 a 1.
    float Armor = 0, float Accuracy = 1, float CritChance = 0, float CritFactor = 1,
    // Magazine 0: não recarrega.
    int Magazine = 0, int ReloadTicks = 0,
    // Modo cerco: com inimigo até AnchorRange, para, leva AnchorTicks para se firmar e ganha alcance e precisão.
    float AnchorRange = 0, float AnchorAccuracy = 0, int AnchorTicks = 0,
    // Voa: passa por cima de rochas e muralhas, e só esbarra em quem também voa.
    bool Flying = false,
    // Passos carregando cada tiro, com o alvo ao alcance, depois da recarga.
    int WindupTicks = 0,
    // Escudo frontal: fração do dano que some quando o golpe vem de frente.
    float Shield = 0,
    // Vida por segundo que devolve a um aliado ferido.
    float Heal = 0,
    // Graus por segundo que consegue girar; 0 vira na hora. So atira de frente para o alvo.
    float TurnSpeed = 0)
{
    /// <summary>Ataca encostado: não há bala para desenhar.</summary>
    public bool Melee => Range <= 1.5f;
    /// <summary>Passos entre um tiro e o seguinte.</summary>
    public int ShotTicks => CooldownTicks + WindupTicks;
    /// <summary>Alguns robôs causam mais dano a um tipo específico.</summary>
    public float DamageTo(UnitDef target, float factor = 1) =>
        Damage <= 0 || factor <= 0 ? 0 : MathF.Max(1, (target.Id == StrongAgainst ? Damage * StrongFactor : Damage) * factor - target.Armor);

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        RespectRequiredConstructorParameters = true,
    };

    public static Dictionary<string, UnitDef> ParseAll(params string[] jsons) =>
        jsons.SelectMany(json => JsonSerializer.Deserialize<UnitDef[]>(json, Options)!).ToDictionary(d => d.Id);
}
