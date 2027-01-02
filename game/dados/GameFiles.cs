using Godot;
using IronGambit.Sim;

namespace IronGambit;

/// <summary>Lê os arquivos do projeto pelo Godot, que também os acha dentro do executável. Nenhuma tela abre arquivo de data/ por conta própria.</summary>
public static class GameFiles
{
    /// <summary>O conteúdo do jogo, um só para todas as telas.</summary>
    public static GameData Data { get; } = new(name => Read($"res://data/{name}"));

    /// <summary>O texto de um arquivo; vazio se ele não existe.</summary>
    public static string Read(string path) => FileAccess.FileExists(path) ? FileAccess.GetFileAsString(path).Replace("\r\n", "\n").Trim() : "";
}
