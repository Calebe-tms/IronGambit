using System.Text.RegularExpressions;
using Xunit;

namespace IronGambit.Tests;

/// <summary>As regras dos documentos: as mecânicas valem para qualquer conteúdo, e nenhuma ligação aponta para o vazio.</summary>
public class DocsTests
{
    private static string Short(string file) => Path.GetRelativePath(TestData.Root, file).Replace('\\', '/');

    [Fact]
    public void MechanicsDoNotNameRacesOrUnits()
    {
        // O nome da raça é o título da ficha dela; o da unidade vem do cadastro.
        var races = Directory.EnumerateFiles(TestData.At("docs/conteudo/racas"), "*.md").Where(f => !Path.GetFileName(f).StartsWith('_'))
            .Select(f => File.ReadLines(f).First().TrimStart('#', ' '));
        string names = string.Join("|", races.Concat(TestData.Game.Units.Values.Select(u => u.Name)).Select(Regex.Escape));
        var found = from file in Directory.EnumerateFiles(TestData.At("docs/mecanicas"), "*.md")
            from match in Regex.Matches(File.ReadAllText(file), $@"\b({names})\b")
            select $"{Short(file)}: cita {match.Value}; o que é de uma raça ou unidade vai em docs/conteudo";
        Assert.Empty(found);
    }

    [Fact]
    public void LinksPointToExistingFiles()
    {
        // As fichas dos bonecos ficam de fora: uma versão antiga, restaurada, traz as ligações da época.
        var sheets = TestData.Game.Figures.Select(f => $"docs/conteudo/unidades/{f.Id}.md").ToHashSet();
        // Do arquivo, só o índice: o resto fica como era quando saiu do jogo.
        var files = Directory.EnumerateFiles(TestData.At("docs"), "*.md", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(TestData.Root, "*.md")).Append(TestData.At("arquivo/LEIA.md")).Where(f => !sheets.Contains(Short(f)));
        var broken = from file in files
            from match in Regex.Matches(File.ReadAllText(file), @"\]\((?!https?:|#)([^)#\s]+)")
            let target = Path.Combine(Path.GetDirectoryName(file)!, match.Groups[1].Value)
            where !File.Exists(target) && !Directory.Exists(target)
            select $"{Short(file)}: {match.Groups[1].Value}";
        Assert.Empty(broken);
    }
}
