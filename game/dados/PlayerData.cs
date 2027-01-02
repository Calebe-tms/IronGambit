using System;
using System.IO;
using Godot;
using IronGambit.Player;

namespace IronGambit;

/// <summary>
/// O jogador deste PC, guardado em user://jogador.db. Toda tela lê e muda as escolhas por aqui.
/// A verificação automática usa um banco vazio na memória, para não tocar no que é do jogador; com [--jogador=PASTA], um naquela pasta.
/// </summary>
public static class PlayerData
{
    private const string Database = "jogador.db", OldSave = "lab.json";

    public static PlayerProfile Profile => field ??= Load();

    private static PlayerProfile Load()
    {
        string? folder = Automation.Argument("--jogador=") ?? (Automation.Running ? null : ProjectSettings.GlobalizePath("user://"));
        if (folder == null) return new PlayerProfile(new PlayerDatabase(null));
        var profile = PlayerProfile.Open(Path.Combine(folder, Database), out string? problem);
        if (problem != null) GD.PushWarning(problem);
        profile.SaveFailed += reason => GD.PushWarning($"A escolha do jogador não foi gravada: {reason}");
        // Com problema, o banco pode ser só o da memória: o arquivo antigo espera a próxima vez.
        if (problem == null) ImportOldSave(profile, Path.Combine(folder, OldSave));
        return profile;
    }

    /// <summary>Uma vez só: o arquivo de antes do banco entra nele e fica guardado com outro nome.</summary>
    private static void ImportOldSave(PlayerProfile profile, string path)
    {
        try
        {
            if (File.Exists(path) && profile.Import(File.ReadAllText(path))) File.Move(path, $"{path}.importado", true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Não deu para trazer {path}: {e.Message}");
        }
    }
}
