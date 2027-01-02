using System.Text.Json;

namespace IronGambit.Sim;

/// <summary>O cadastro de um boneco: raça, papel, classe e se já está no jogo.</summary>
public sealed record FigureEntry(string Id, string Race, string Role, bool InGame, string Summary, string? Class = null);

/// <summary>Uma classe, o que ela vence e o que a countera.</summary>
public sealed record UnitClass(string Name, string[] Beats, string[] LosesTo);

/// <summary>Uma ação ou habilidade e as animações do modelo que ela usa; sem animação, <paramref name="Code"/> diz por quê.</summary>
/// <param name="Button">O botão do Lab que a mostra.</param>
/// <param name="Effect">Em que momento da animação o efeito acontece.</param>
public sealed record ActionEntry(string Id, string Name, string Button, string[] Clips, string Effect = "", string Code = "");

/// <summary>
/// O conteúdo do jogo, de data/, e o único lugar que sabe em que arquivo fica cada coisa. Lê cada arquivo na primeira vez que
/// alguém pede. Quem cria diz como ler: o jogo lê pelo Godot, os testes leem do disco.
/// </summary>
/// <param name="read">Recebe o nome do arquivo em data/ e devolve o texto; vazio se ele não existe.</param>
public sealed class GameData(Func<string, string> read)
{
    /// <summary>Quem explora o território e quem ataca no teste de ataque, enquanto não há herói.</summary>
    public const string Lead = "corredor";

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { RespectRequiredConstructorParameters = true };

    /// <summary>Lê qualquer JSON do projeto; falta de um campo obrigatório é erro.</summary>
    public static T Parse<T>(string json) => JsonSerializer.Deserialize<T>(json, Options)!;

    public IReadOnlyDictionary<string, UnitDef> Units => field ??= UnitDef.ParseAll(read("units.json"));
    /// <summary>Núcleo, torre, muralha e ninho.</summary>
    public IReadOnlyDictionary<string, UnitDef> Buildings => field ??= UnitDef.ParseAll(read("construcoes.json"));
    public IReadOnlyList<FigureEntry> Figures => field ??= Parse<FigureEntry[]>(read("bonecos.json"));
    public IReadOnlyDictionary<string, UnitClass> Classes => field ??= Parse<UnitClass[]>(read("classes.json")).ToDictionary(c => c.Name);
    /// <summary>As ações de cada boneco, pelo id dele.</summary>
    public IReadOnlyDictionary<string, ActionEntry[]> Actions => field ??= Parse<Dictionary<string, ActionEntry[]>>(read("animacoes.json"));
    public IReadOnlyList<TechDef> Techs => field ??= TechDef.ParseAll(read("techs.json"));
    /// <summary>Impressão digital de cada modelo; o arquivo é gerado e pode não existir.</summary>
    public IReadOnlyDictionary<string, string> Models => field ??= read("modelos.json") is { Length: > 0 } text ? Parse<Dictionary<string, string>>(text) : [];
    public Territory Territory => field ??= new Territory(read("territorio.json"));
}
