using System.Text.Json;
using IronGambit.Sim;
using Microsoft.Data.Sqlite;

namespace IronGambit.Player;

/// <summary>
/// As escolhas de quem joga: cor do esquadrão, apelidos e tecnologias. Fica na memória para ler a cada quadro, e cada mudança vai na
/// hora para o banco.
/// </summary>
public sealed class PlayerProfile : IDisposable
{
    private readonly PlayerDatabase _database;
    private readonly int _id;
    private readonly Dictionary<string, string> _nicknames;
    private readonly Dictionary<string, List<string>> _techs;
    private int _squadColor;

    /// <param name="id">Qual jogador; hoje só existe um.</param>
    public PlayerProfile(PlayerDatabase database, int id = 1)
    {
        (_database, _id) = (database, id);
        database.Run("INSERT INTO player (id) VALUES ($id) ON CONFLICT DO NOTHING", ("$id", id));
        _squadColor = Convert.ToInt32(database.Scalar("SELECT squad_color FROM player WHERE id = $id", ("$id", id)));
        _nicknames = database.Read("SELECT unit_id, nickname FROM unit_nickname WHERE player_id = $id",
            row => (Unit: row.GetString(0), Name: row.GetString(1)), ("$id", id)).ToDictionary(n => n.Unit, n => n.Name);
        _techs = database.Read("SELECT unit_id, tech_id FROM unit_tech WHERE player_id = $id ORDER BY unit_id, position",
            row => (Unit: row.GetString(0), Tech: row.GetString(1)), ("$id", id)).GroupBy(t => t.Unit, t => t.Tech).ToDictionary(g => g.Key, g => g.ToList());
    }

    /// <summary>
    /// Abre o jogador do arquivo. Se o banco estiver estragado, guarda-o ao lado com a data no nome e começa outro; se não der para
    /// usá-lo (bloqueado, ou feito por uma versão mais nova do jogo), não toca nele e usa um só na memória.
    /// </summary>
    /// <param name="problem">O que houve, para avisar; nulo quando deu tudo certo.</param>
    public static PlayerProfile Open(string path, out string? problem)
    {
        problem = null;
        try
        {
            return Load(path);
        }
        catch (SqliteException e) when (e.SqliteErrorCode is 11 or 26) // estragado, ou nem é um banco
        {
            string kept = $"{path}.estragado-{DateTime.Now:yyyyMMdd-HHmmss}";
            problem = $"O banco do jogador estava estragado e foi guardado em {kept}. Começamos um novo.";
            try
            {
                File.Move(path, kept);
                return Load(path);
            }
            catch (Exception other) when (CannotUse(other))
            {
                problem = $"O banco do jogador está estragado e não pôde ser trocado ({other.Message}). Nada será guardado desta vez.";
            }
        }
        catch (Exception e) when (CannotUse(e))
        {
            problem = $"O banco do jogador não pôde ser aberto ({e.Message}). Nada será guardado desta vez.";
        }
        return Load(null);
    }

    private static bool CannotUse(Exception e) => e is SqliteException or NotSupportedException or IOException or UnauthorizedAccessException;

    private static PlayerProfile Load(string? path)
    {
        var database = new PlayerDatabase(path);
        try
        {
            return new PlayerProfile(database);
        }
        catch
        {
            database.Dispose(); // solta o arquivo, para poder guardá-lo com outro nome
            throw;
        }
    }

    /// <summary>Uma escolha não pôde ser gravada; ela vale até fechar o jogo.</summary>
    public event Action<string>? SaveFailed;

    /// <summary>A posição da cor na paleta do esquadrão.</summary>
    public int SquadColor
    {
        get => _squadColor;
        set
        {
            _squadColor = value;
            Save(SaveColor);
        }
    }

    /// <summary>O apelido que o jogador deu, ou vazio.</summary>
    public string Nickname(string unit) => _nicknames.GetValueOrDefault(unit, "");

    /// <summary>Dá um apelido; vazio tira.</summary>
    public void Rename(string unit, string nickname)
    {
        nickname = nickname.Trim();
        if (nickname == Nickname(unit)) return;
        if (nickname.Length == 0) _nicknames.Remove(unit);
        else _nicknames[unit] = nickname;
        Save(() => SaveNickname(unit));
    }

    public bool Has(TechDef tech) => _techs.TryGetValue(tech.Unit, out var list) && list.Contains(tech.Id);

    /// <summary>Instala ou retira. Com as vagas cheias, sai a mais antiga.</summary>
    public void Toggle(TechDef tech)
    {
        if (!_techs.TryGetValue(tech.Unit, out var list)) _techs[tech.Unit] = list = [];
        if (!list.Remove(tech.Id))
        {
            if (list.Count >= TechDef.Slots) list.RemoveAt(0);
            list.Add(tech.Id);
        }
        Save(() => SaveTechs(tech.Unit));
    }

    /// <summary>A unidade com as tecnologias que o jogador instalou.</summary>
    public UnitDef Apply(UnitDef def, IEnumerable<TechDef> techs) =>
        techs.Where(t => t.Unit == def.Id && Has(t)).Aggregate(def, (current, tech) => tech.Apply(current));

    private sealed record OldSave(int Color, Dictionary<string, string>? Names, Dictionary<string, List<string>>? Techs);

    /// <summary>
    /// Traz o que estava em lab.json, de antes do banco. Só quando ainda não há escolha nenhuma, para nunca passar por cima do que é
    /// mais novo. Devolve se o conteúdo está no banco.
    /// </summary>
    public bool Import(string json)
    {
        if (_squadColor != 0 || _nicknames.Count > 0 || _techs.Count > 0) return false;
        OldSave? old;
        try
        {
            old = JsonSerializer.Deserialize<OldSave>(json);
        }
        catch (JsonException)
        {
            return false;
        }
        if (old == null) return false;
        _squadColor = old.Color;
        foreach (var (unit, name) in old.Names ?? [])
            if (!string.IsNullOrWhiteSpace(name)) _nicknames[unit] = name.Trim();
        foreach (var (unit, list) in old.Techs ?? [])
            if (list is { Count: > 0 }) _techs[unit] = [.. list.Distinct()];
        return Save(() =>
        {
            SaveColor();
            foreach (string unit in _nicknames.Keys) SaveNickname(unit);
            foreach (string unit in _techs.Keys) SaveTechs(unit);
        });
    }

    public void Dispose() => _database.Dispose();

    private bool Save(Action changes)
    {
        try
        {
            _database.Atomic(changes);
            return true;
        }
        catch (SqliteException e)
        {
            SaveFailed?.Invoke(e.Message);
            return false;
        }
    }

    private void SaveColor() => _database.Run("UPDATE player SET squad_color = $color WHERE id = $id", ("$color", _squadColor), ("$id", _id));

    private void SaveNickname(string unit)
    {
        if (_nicknames.TryGetValue(unit, out string? name))
            _database.Run("""
                INSERT INTO unit_nickname (player_id, unit_id, nickname) VALUES ($id, $unit, $name)
                ON CONFLICT (player_id, unit_id) DO UPDATE SET nickname = excluded.nickname
                """, ("$id", _id), ("$unit", unit), ("$name", name));
        else _database.Run("DELETE FROM unit_nickname WHERE player_id = $id AND unit_id = $unit", ("$id", _id), ("$unit", unit));
    }

    private void SaveTechs(string unit)
    {
        _database.Run("DELETE FROM unit_tech WHERE player_id = $id AND unit_id = $unit", ("$id", _id), ("$unit", unit));
        foreach (var (position, tech) in _techs[unit].Index())
            _database.Run("INSERT INTO unit_tech (player_id, unit_id, tech_id, position) VALUES ($id, $unit, $tech, $position)",
                ("$id", _id), ("$unit", unit), ("$tech", tech), ("$position", position));
    }
}
