using System.Text.Json;

namespace IronGambit.Sim;

public sealed record UnitDef(
    string Id, string Name, float MaxHp, float Damage, float Range, float Speed,
    float Radius, int CooldownTicks, float ProjectileSpeed, float SplashRadius,
    // Blindagem tira um valor fixo de cada golpe.
    float Armor = 0,
    // Voa: passa por cima de rochas e muralhas, e só esbarra em quem também voa.
    bool Flying = false,
    // Passos carregando cada tiro, com o alvo ao alcance, depois da recarga.
    int WindupTicks = 0,
    // Escudo frontal: fração do dano que some quando o golpe vem de frente.
    float Shield = 0,
    // Vida por segundo que devolve a um aliado ferido.
    float Heal = 0,
    // Graus por segundo que consegue girar; 0 vira na hora. So atira de frente para o alvo.
    float TurnSpeed = 0,
    // Quanto a velocidade de cada um varia (0,12 = 12% para mais ou para menos) e quanto serpenteia ao correr (radianos).
    float SpeedSpread = 0, float Weave = 0,
    // Bote: o primeiro golpe, a até PounceRange metros, é um salto sem parar; sai no contato e empurra (Knockback). 0: não salta.
    // PounceCooldownTicks 0: salta uma vez só; acima disso, repete depois desse tempo.
    float PounceRange = 0, int PounceTicks = 0, int PounceCooldownTicks = 0, float Knockback = 0,
    // Peso, para saber quanto um golpe empurra; 0 sai do tamanho.
    float Mass = 0)
{
    public float Weight => Mass > 0 ? Mass : Radius * Radius * 400;
    /// <summary>Ataca encostado: não há bala para desenhar.</summary>
    public bool Melee => Range <= 1.5f;
    /// <summary>Passos entre um tiro e o seguinte.</summary>
    public int ShotTicks => CooldownTicks + WindupTicks;
    public float DamageTo(UnitDef target) =>
        Damage <= 0 ? 0 : MathF.Max(1, Damage - target.Armor);

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        RespectRequiredConstructorParameters = true,
    };

    public static Dictionary<string, UnitDef> ParseAll(params string[] jsons) =>
        jsons.SelectMany(json => JsonSerializer.Deserialize<UnitDef[]>(json, Options)!).ToDictionary(d => d.Id);
}
