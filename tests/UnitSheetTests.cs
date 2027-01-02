using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using IronGambit.Sim;
using Xunit;

namespace IronGambit.Tests;

/// <summary>
/// Confere se cada boneco do jogo está completo: classe, ficha, atributos, modelo e animações.
/// Com IRONGAMBIT_FICHAS=1 (tools/fichas.ps1), reescreve as partes geradas das fichas.
/// </summary>
public class UnitSheetTests
{
    private static GameData Game => TestData.Game;
    private static string At(string path) => TestData.At(path);
    private static string Text(string path) => TestData.Text(path);

    private static FigureEntry[] InGame() => [.. Game.Figures.Where(f => f.InGame)];
    private static string SheetPath(string id) => $"docs/jogo/unidades/{id}.md";
    private static string ModelPath(string id) => $"assets/personagens/{id}/{id}.glb";

    [Fact]
    public void EveryUnitInTheGameHasClassSheetAndModel()
    {
        var classes = Game.Classes;
        var units = Game.Units;
        var missing = new List<string>();
        foreach (var figure in InGame())
        {
            if (!units.ContainsKey(figure.Id)) missing.Add($"{figure.Id}: sem números em data/units.json");
            if (figure.Class == null || !classes.ContainsKey(figure.Class)) missing.Add($"{figure.Id}: sem classe válida");
            if (!File.Exists(At(ModelPath(figure.Id)))) missing.Add($"{figure.Id}: sem modelo");
            if (!File.Exists(At(SheetPath(figure.Id)))) missing.Add($"{figure.Id}: sem ficha");
        }
        Assert.True(missing.Count == 0, string.Join("\n", missing));
    }

    [Fact]
    public void EverySheetHasAllSectionsAndAttributes()
    {
        string[] sections = ["Nome", "Conceito", "Atributos", "Habilidades", "Aparência", "Comportamento", "Silhueta", "Animações", "Efeitos e som", "Situação"];
        // Os nomes em negrito das tabelas de atributos.md, fora a dos efeitos.
        string decided = Regex.Replace(Text("docs/jogo/unidades/atributos.md"), "### Efeitos.*?\n## ", "## ", RegexOptions.Singleline);
        string[] attributes = [.. Regex.Matches(decided, @"^\| \*\*(.+?)\*\*", RegexOptions.Multiline).Select(m => m.Groups[1].Value)];
        Assert.True(attributes.Length > 20, "não achei os atributos em atributos.md");
        var missing = new List<string>();
        foreach (var figure in InGame())
        {
            string sheet = Text(SheetPath(figure.Id));
            foreach (string section in sections)
                if (!Regex.IsMatch(sheet, $@"^##+ .*{section}", RegexOptions.Multiline)) missing.Add($"{figure.Id}: falta a seção {section}");
            // Cada atributo é uma linha de tabela, na parte gerada ou na escrita à mão.
            foreach (string attribute in attributes)
                if (!Regex.IsMatch(sheet, $@"^\|[^|\n]*\b{Regex.Escape(attribute)}\b", RegexOptions.Multiline)) missing.Add($"{figure.Id}: falta o atributo {attribute}");
        }
        Assert.True(missing.Count == 0, string.Join("\n", missing));
    }

    [Fact]
    public void EveryActionHasAnAnimationThatExistsInTheModel()
    {
        var actions = Game.Actions;
        var units = Game.Units;
        var missing = new List<string>();
        foreach (var figure in InGame())
        {
            if (!actions.TryGetValue(figure.Id, out var list))
            {
                missing.Add($"{figure.Id}: fora de data/animacoes.json");
                continue;
            }
            var def = units[figure.Id];
            List<string> required = ["parado", "andar", "morrer"];
            if (def.Damage > 0) required.Add("ataque");
            if (def.PounceRange > 0) required.Add("bote");
            if (def.Heal > 0) required.Add("cura");
            missing.AddRange(required.Except(list.Select(a => a.Id)).Select(id => $"{figure.Id}: falta a ação {id}"));
            var clips = Clips(ModelPath(figure.Id));
            foreach (var action in list)
            {
                if (action.Clips.Length == 0 && string.IsNullOrEmpty(action.Code)) missing.Add($"{figure.Id}/{action.Id}: sem animação e sem explicação em code");
                missing.AddRange(action.Clips.Where(c => !clips.Contains(c)).Select(c => $"{figure.Id}/{action.Id}: o modelo não tem a animação {c}"));
            }
        }
        Assert.True(missing.Count == 0, string.Join("\n", missing));
    }

    [Fact]
    public void GeneratedPartsOfTheSheetsMatchTheData()
    {
        bool write = Environment.GetEnvironmentVariable("IRONGAMBIT_FICHAS") == "1";
        var units = Game.Units;
        var actions = Game.Actions;
        var stale = new List<string>();
        foreach (var figure in InGame())
        {
            string sheet = Text(SheetPath(figure.Id));
            string fresh = Block(sheet, "numeros", Numbers(units[figure.Id]));
            fresh = Block(fresh, "animacoes", Animations(actions[figure.Id]));
            if (fresh == sheet) continue;
            if (write) File.WriteAllText(At(SheetPath(figure.Id)), fresh, new UTF8Encoding(false));
            else stale.Add($"{figure.Id}: ficha desatualizada; rode tools/fichas.ps1");
        }
        Assert.True(stale.Count == 0, string.Join("\n", stale));
    }

    private static string Block(string sheet, string name, string content)
    {
        var block = new Regex($"<!-- gerado:{name} -->.*?<!-- /gerado:{name} -->", RegexOptions.Singleline);
        Assert.True(block.IsMatch(sheet), $"a ficha precisa das marcas <!-- gerado:{name} --> e <!-- /gerado:{name} -->");
        return block.Replace(sheet, _ => $"<!-- gerado:{name} -->\n{content}<!-- /gerado:{name} -->", 1);
    }

    private static string Numbers(UnitDef unit)
    {
        var table = new StringBuilder("| Atributo | Valor |\n|---|---|\n");
        foreach (var row in UnitAttribute.All.Where(a => a.InSheet)) table.Append($"| {row.Name} | {row.Value(unit)} |\n");
        return table.ToString();
    }

    private static string Animations(ActionEntry[] actions)
    {
        var table = new StringBuilder("| Ação ou habilidade | Animação no modelo | Momento do efeito |\n|---|---|---|\n");
        foreach (var action in actions)
            table.Append($"| {action.Name} | {(action.Clips.Length > 0 ? string.Join(", ", action.Clips) : action.Code)} | {(string.IsNullOrEmpty(action.Effect) ? "nenhum" : action.Effect)} |\n");
        return table.ToString();
    }

    /// <summary>Os nomes das animações dentro do .glb: o arquivo começa com um bloco de JSON.</summary>
    private static HashSet<string> Clips(string path)
    {
        var bytes = File.ReadAllBytes(At(path));
        using var json = JsonDocument.Parse(bytes.AsMemory(20, BitConverter.ToInt32(bytes, 12)));
        return [.. json.RootElement.GetProperty("animations").EnumerateArray().Select(a => a.GetProperty("name").GetString()!)];
    }
}
