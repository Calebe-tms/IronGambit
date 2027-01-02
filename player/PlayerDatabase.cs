using Microsoft.Data.Sqlite;

namespace IronGambit.Player;

/// <summary>
/// O banco de dados de quem joga, em um arquivo SQLite. Cuida da conexão e da estrutura das tabelas; o que se lê e grava está em
/// <see cref="PlayerProfile"/>.
/// </summary>
public sealed class PlayerDatabase : IDisposable
{
    /// <summary>
    /// A estrutura, em passos. Um passo já publicado nunca muda: o que for novo entra como passo no fim, e o banco de quem já joga
    /// recebe só os que faltam.
    /// </summary>
    private static readonly string[] Steps =
    [
        """
        CREATE TABLE player (
            id          INTEGER PRIMARY KEY,
            squad_color INTEGER NOT NULL DEFAULT 0,
            created_at  TEXT    NOT NULL DEFAULT CURRENT_TIMESTAMP
        ) STRICT;
        CREATE TABLE unit_nickname (
            player_id INTEGER NOT NULL REFERENCES player(id) ON DELETE CASCADE,
            unit_id   TEXT    NOT NULL,
            nickname  TEXT    NOT NULL,
            PRIMARY KEY (player_id, unit_id)
        ) STRICT, WITHOUT ROWID;
        CREATE TABLE unit_tech (
            player_id INTEGER NOT NULL REFERENCES player(id) ON DELETE CASCADE,
            unit_id   TEXT    NOT NULL,
            tech_id   TEXT    NOT NULL,
            position  INTEGER NOT NULL,
            PRIMARY KEY (player_id, unit_id, tech_id)
        ) STRICT, WITHOUT ROWID;
        """,
    ];

    private readonly SqliteConnection _connection;

    /// <param name="path">O arquivo, criado se não existir; nulo para um banco só na memória, que some ao fechar.</param>
    public PlayerDatabase(string? path)
    {
        _connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            // Sem reserva de conexões: fechar solta o arquivo na hora.
            DataSource = path ?? ":memory:", ForeignKeys = true, Pooling = false, DefaultTimeout = 5,
        }.ToString());
        try
        {
            _connection.Open();
            Upgrade();
        }
        catch
        {
            _connection.Dispose();
            throw;
        }
    }

    /// <summary>Quantos passos da estrutura este banco já tem.</summary>
    public int Version => Convert.ToInt32(Scalar("PRAGMA user_version"));

    private void Upgrade()
    {
        if (Version == Steps.Length) return;
        Atomic(() =>
        {
            // Lida de novo já com a trava: outra janela pode ter atualizado o banco no meio tempo.
            int version = Version;
            if (version > Steps.Length) throw new NotSupportedException("ele foi feito por uma versão mais nova do jogo");
            foreach (string step in Steps[version..]) Run(step);
            Run($"PRAGMA user_version = {Steps.Length}");
        });
    }

    /// <summary>Tudo ou nada: se algo falhar no meio, o banco fica como estava.</summary>
    internal void Atomic(Action changes)
    {
        using var transaction = _connection.BeginTransaction();
        changes();
        transaction.Commit();
    }

    internal void Run(string sql, params (string Name, object Value)[] values)
    {
        using var command = Command(sql, values);
        command.ExecuteNonQuery();
    }

    internal object? Scalar(string sql, params (string Name, object Value)[] values)
    {
        using var command = Command(sql, values);
        return command.ExecuteScalar();
    }

    internal List<T> Read<T>(string sql, Func<SqliteDataReader, T> row, params (string Name, object Value)[] values)
    {
        using var command = Command(sql, values);
        using var reader = command.ExecuteReader();
        var rows = new List<T>();
        while (reader.Read()) rows.Add(row(reader));
        return rows;
    }

    // Os valores vão sempre por parâmetro, nunca colados no texto do comando.
    private SqliteCommand Command(string sql, (string Name, object Value)[] values)
    {
        var command = _connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in values) command.Parameters.AddWithValue(name, value);
        return command;
    }

    public void Dispose() => _connection.Dispose();
}
