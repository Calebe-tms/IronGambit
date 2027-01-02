using IronGambit.Sim;

namespace IronGambit.Tests;

/// <summary>Os arquivos do projeto, lidos do disco: os testes conferem os mesmos dados que o jogo usa.</summary>
internal static class TestData
{
    public static readonly string Root = FindRoot();
    public static readonly GameData Game = new(name => Text($"data/{name}"));

    public static string At(string path) => Path.Combine(Root, path);
    public static string Text(string path) => File.ReadAllText(At(path)).Replace("\r\n", "\n");

    private static string FindRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder != null && !File.Exists(Path.Combine(folder.FullName, "IronGambit.sln"))) folder = folder.Parent;
        return folder!.FullName;
    }
}
