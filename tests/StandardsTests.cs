using System.Text.RegularExpressions;
using Xunit;

namespace IronGambit.Tests;

/// <summary>As regras padrão do projeto: cada assunto tem um lugar só. Quem escrever fora dele é apontado aqui.</summary>
public class StandardsTests
{
    private static void Forbid(string pattern, string why, string[] folders, params string[] except)
    {
        var found = new List<string>();
        foreach (string folder in folders)
            foreach (string file in Directory.EnumerateFiles(TestData.At(folder), "*.cs", SearchOption.AllDirectories))
            {
                string path = Path.GetRelativePath(TestData.Root, file).Replace('\\', '/');
                if (path.Contains("/bin/") || path.Contains("/obj/") || except.Contains(path)) continue;
                string[] lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                    if (!lines[i].TrimStart().StartsWith("//") && Regex.IsMatch(lines[i], pattern)) found.Add($"{path}:{i + 1}: {why}");
            }
        Assert.True(found.Count == 0, string.Join("\n", found));
    }

    // Stage e Portrait acendem luzes de cena, que não são interface.
    [Fact]
    public void InterfaceColorsComeFromThePalette() => Forbid(
        @"new Color\(|""#?[0-9a-fA-F]{6}([0-9a-fA-F]{2})?""|=#[0-9a-fA-F]{6}", "cor escrita à mão; use game/interface/Palette.cs",
        ["game/telas", "game/interface", "game/mapa", "lab"],
        "game/interface/Palette.cs", "game/interface/Portrait.cs", "lab/bonecos/Stage.cs", "game/mapa/World.cs", "game/mapa/HullBuilder.cs", "game/mapa/StructureModels.cs");

    [Fact]
    public void GameContentIsReadOnlyThroughGameData() => Forbid(
        @"res://data|JsonSerializerDefaults", "leitura de data/ fora do lugar; use GameFiles.Data",
        ["game", "lab", "sim"], "game/dados/GameFiles.cs", "sim/GameData.cs");

    [Fact]
    public void NoScreenKnowsAUnitByName()
    {
        foreach (string id in TestData.Game.Units.Keys)
            Forbid($@"""{id}""|\b{id}View\b".Replace($"{id}View", $"{char.ToUpper(id[0])}{id[1..]}View"), $"trata {id} à parte; use IUnitView ou os dados dele",
                ["game/telas", "game/interface", "game/mapa", "game/efeitos", "game/dados", "lab", "sim"], "sim/GameData.cs");
    }

    [Fact]
    public void ScreensAreBuiltFromTheSharedPieces() => Forbid(
        @"new (Button|OptionButton|LineEdit|ProgressBar|PanelContainer|MarginContainer|HFlowContainer|StyleBoxFlat)\b(?!\[)|SetAnchors|\bOffset(Left|Right|Top|Bottom)\b",
        "peça de interface montada na tela; use ou acrescente em game/interface/Ui*.cs", ["game/telas", "lab"]);

    [Fact]
    public void MapAndAppKeysLiveInOnePlace() => Forbid(
        @"Key\.(F11|W|A|S|D|Q|E|B|N|M|Tab|Left|Right|Up|Down)\b|MouseButton\.Wheel|WindowSetMode", "tecla de mapa ou do programa tratada na tela; use RtsCamera, MapControls ou AppKeys",
        ["game", "lab"], "game/interface/RtsCamera.cs", "game/interface/MapControls.cs", "game/interface/AppKeys.cs", "game/interface/OrbitCamera.cs", "game/telas/Automation.cs");

    [Fact]
    public void OnlyTheBattleScreenRunsTheClock() => Forbid(
        @"_accumulator|new BattleView\(|new RtsCamera\(", "relógio ou montagem de batalha fora do lugar; herde de BattleScreen",
        ["game", "lab"], "game/telas/BattleScreen.cs");

    // O Lab é uma ferramenta por cima do jogo: o jogo tem de funcionar sem ele.
    [Fact]
    public void TheGameDoesNotDependOnTheLab()
    {
        var types = Directory.EnumerateFiles(TestData.At("lab"), "*.cs", SearchOption.AllDirectories)
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), @"^(?:public|internal) .*?\b(?:class|record|struct|enum|interface) (\w+)", RegexOptions.Multiline))
            .Select(m => m.Groups[1].Value).Distinct().ToArray();
        Assert.Contains("LabApp", types);
        Forbid($@"\b({string.Join("|", types)})\b|res://lab", "o jogo usa algo do Lab; mova a peça para game", ["game"]);
    }

    [Fact]
    public void PlayerChoicesAreSavedOnlyInTheDatabase() => Forbid(
        @"user://|Sqlite|new PlayerProfile|PlayerProfile\.Open", "dado do jogador guardado fora do banco; use PlayerData.Profile",
        ["game", "lab", "sim"], "game/dados/PlayerData.cs");
}
