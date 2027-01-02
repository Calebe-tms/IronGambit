using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>Um boneco do Lab: quem é, e tudo o que foi guardado dele. Os dados ficam em data/bonecos.json.</summary>
public sealed record Figure(string Id, string Race, string Role, bool InGame, string Summary)
{
    // Cada boneco é um só: comparar por valor daria voltas entre ele e as versões.
    public bool Equals(Figure? other) => ReferenceEquals(this, other);
    public override int GetHashCode() => Id.GetHashCode();

    public Edition Current { get; set; } = null!;
    /// <summary>Da mais nova para a mais antiga.</summary>
    public Edition[] Versions { get; set; } = [];
    /// <summary>Imagens de referência, em docs/jogo/unidades/imagens.</summary>
    public string[] Images { get; init; } = [];
    /// <summary>Classe de combate, de data/classes.json; nula enquanto não for definida.</summary>
    public UnitClass? Class { get; init; }
    /// <summary>O que ele faz e com que animação, de data/animacoes.json.</summary>
    public UnitAction[] Actions { get; init; } = [];

    public string Name => Current.Def.Name;
    public IEnumerable<Edition> All => Versions.Prepend(Current);

    /// <summary>O que mudou do boneco desde a última versão guardada; vazio se nada.</summary>
    public string[] Changes()
    {
        if (Versions.Length == 0) return [];
        var last = Versions[0];
        var changes = new List<string>();
        if (Current.Model != last.Model) changes.Add("modelo");
        // Record compara valor a valor; o nome da versão não conta.
        if (Current.Def != last.Def with { Id = Id, Name = Name }) changes.Add("números");
        if (Current.Sheet != last.Sheet) changes.Add("ficha");
        return [.. changes];
    }
}

/// <summary>Um estado de um boneco: o atual (número 0) ou uma versão guardada por tools/versionar.ps1.</summary>
/// <param name="Model">Impressão digital do arquivo do modelo, para saber se mudou.</param>
public sealed record Edition(Figure Figure, int Number, string Date, string Note, bool Official, UnitDef Def, string Sheet, string Model)
{
    public bool Equals(Edition? other) => ReferenceEquals(this, other);
    public override int GetHashCode() => Key.GetHashCode();

    public string Key => Def.Id;
    public string Label => Number == 0 ? "Atual" : $"Versão {Number}";
    public string FullName => Number == 0 ? Figure.Name : $"{Figure.Name} v{Number}";
}

/// <summary>Uma classe, o que ela vence e o que a countera.</summary>
public sealed record UnitClass(string Name, string[] Beats, string[] LosesTo);

/// <summary>Uma ação ou habilidade, o botão do Lab que a mostra e as animações do modelo que ela usa.</summary>
public sealed record UnitAction(string Id, string Name, Act Button, string[] Clips);

public sealed class Catalog
{
    public const string Versions = "res://assets/versoes", Sheets = "res://docs/jogo/unidades";
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    private sealed record Entry(string Id, string Race, string Role, bool InGame, string Summary, string? Class = null);
    private sealed record Stamp(int Number, string Date, string Note, string Model);

    public Figure[] Figures { get; }

    public Catalog()
    {
        var units = UnitDef.ParseAll(Read("res://data/units.json"));
        var entries = JsonSerializer.Deserialize<Entry[]>(Read("res://data/bonecos.json"), Options)!.ToList();
        // Boneco sem cadastro aparece mesmo assim, para ninguém sumir do Lab.
        entries.AddRange(units.Keys.Except(entries.Select(e => e.Id)).Select(id => new Entry(id, "Sem raça", "A definir", false, "")));
        var models = FileAccess.FileExists("res://data/modelos.json") ? JsonSerializer.Deserialize<Dictionary<string, string>>(Read("res://data/modelos.json"))! : [];
        string[] images = ResourceLoader.ListDirectory($"{Sheets}/imagens");
        var classes = JsonSerializer.Deserialize<UnitClass[]>(Read("res://data/classes.json"), Options)!.ToDictionary(k => k.Name);
        var json = new JsonSerializerOptions(Options) { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };
        var actions = JsonSerializer.Deserialize<Dictionary<string, UnitAction[]>>(Read("res://data/animacoes.json"), json)!;
        // Boneco ainda sem tabela mostra o básico.
        UnitAction[] basic = [.. new[] { (Act.Idle, "Parado"), (Act.Walk, "Andar"), (Act.Fire, "Atacar"), (Act.Destroy, "Destruir") }.Select(a => new UnitAction(a.Item2, a.Item2, a.Item1, []))];
        Figures = [.. entries.Where(e => units.ContainsKey(e.Id)).Select(Load)];

        Figure Load(Entry e)
        {
            var figure = new Figure(e.Id, e.Race, e.Role, e.InGame, e.Summary)
            {
                Class = e.Class is { } name ? classes[name] : null,
                Actions = actions.GetValueOrDefault(e.Id, basic),
                Images = [.. images.Where(i => i.StartsWith(e.Id + "_")).Order().Select(i => $"{Sheets}/imagens/{i}")],
            };
            figure.Current = new Edition(figure, 0, "", "", false, units[e.Id],
                Sheet($"{Sheets}/{e.Id}.md"), ModelHash(e.Id, models));
            string folder = $"{Versions}/{e.Id}";
            if (!DirAccess.DirExistsAbsolute(folder)) return figure;
            int official = int.TryParse(Read($"{folder}/oficial.txt"), out int number) ? number : 0;
            figure.Versions = [.. DirAccess.GetDirectoriesAt(folder).Where(d => FileAccess.FileExists($"{folder}/{d}/versao.json"))
                .Select(d => Saved(figure, $"{folder}/{d}", official)).OrderByDescending(v => v.Number)];
            return figure;
        }
    }

    private static Edition Saved(Figure figure, string folder, int official)
    {
        var stamp = JsonSerializer.Deserialize<Stamp>(Read($"{folder}/versao.json"), Options)!;
        var def = UnitDef.ParseAll(Read($"{folder}/numeros.json")).Values.First();
        return new Edition(figure, stamp.Number, stamp.Date, stamp.Note, stamp.Number == official,
            def with { Id = $"{figure.Id}@{stamp.Number}", Name = $"{def.Name} v{stamp.Number}" },
            Sheet($"{folder}/ficha.md"), stamp.Model);
    }

    public IEnumerable<Edition> Editions => Figures.SelectMany(f => f.All);

    public Edition? Find(string? key) => Editions.FirstOrDefault(e => e.Key == key);

    /// <summary>No projeto, lê o modelo; no executável o arquivo original não existe, e vale o que a publicação anotou.</summary>
    private static string ModelHash(string id, Dictionary<string, string> noted)
    {
        string file = UnitModels.ModelPath(id);
        return FileAccess.FileExists(file) && FileAccess.GetSha256(file) is { Length: > 0 } hash ? hash : noted.GetValueOrDefault(id, "");
    }

    private static string Read(string path) => FileAccess.FileExists(path) ? FileAccess.GetFileAsString(path).Replace("\r\n", "\n").Trim() : "";

    /// <summary>A ficha sem o que o Lab já mostra por conta própria: a tabela de números gerada e as marcas de geração.</summary>
    private static string Sheet(string path) =>
        Regex.Replace(Regex.Replace(Read(path), "<!-- gerado:numeros -->.*?<!-- /gerado:numeros -->\n?", "", RegexOptions.Singleline), "<!-- /?gerado:[a-z]+ -->\n?", "");

    /// <summary>Os itens de "Situação" da ficha: texto e se está feito.</summary>
    public static (string Text, bool Done)[] Progress(string sheet) =>
        [.. Regex.Matches(sheet, @"^- \[( |x|X)\] (.+)$", RegexOptions.Multiline).Select(m => (Markdown.Plain(m.Groups[2].Value), m.Groups[1].Value != " "))];

    /// <summary>Todos os atributos de uma unidade, com o nome usado na ficha. Vazio: não tem.</summary>
    public static readonly (string Name, Func<UnitDef, string> Value)[] Attributes =
    [
        ("Vida", d => Number(d.MaxHp)), ("Blindagem", d => Number(d.Armor)), ("Escudo frontal", d => Percent(d.Shield)),
        ("Dano", d => Number(d.Damage)), ("Dano por segundo", d => Number(DamagePerSecond(d))),
        ("Recarga", d => Seconds(d.CooldownTicks)), ("Preparo do tiro", d => Seconds(d.WindupTicks)),
        ("Alcance", d => $"{Number(d.Range)} m"), ("Projétil", d => d.Melee ? "" : $"{Number(d.ProjectileSpeed)} m/s"), ("Área", d => d.SplashRadius > 0 ? $"{Number(d.SplashRadius)} m" : ""),
        ("Velocidade", d => $"{Number(d.Speed)} m/s"), ("Giro", d => d.TurnSpeed > 0 ? $"{Number(d.TurnSpeed)}°/s" : "na hora"), ("Tamanho (raio)", d => $"{Number(d.Radius)} m"),
        ("Voa", d => d.Flying ? "Sim" : "Não"),
        ("Cura", d => d.Heal > 0 ? $"{Number(d.Heal)}/s" : ""),
    ];

    public static float DamagePerSecond(UnitDef d) => d.Damage * Battle.TicksPerSecond / Math.Max(1, d.ShotTicks);

    public static string Number(float value) => value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');
    private static string Percent(float share) => share > 0 ? $"{Number(share * 100)}%" : "";
    private static string Seconds(int ticks) => ticks > 0 ? $"{Number(ticks * Battle.Dt)} s" : "";
}
