using IronGambit.Player;
using IronGambit.Sim;
using Microsoft.Data.Sqlite;
using Xunit;

namespace IronGambit.Tests;

/// <summary>O banco do jogador: o que se escolhe volta depois de fechar, e nada do jogador se perde em silêncio.</summary>
public sealed class PlayerTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("irongambit").FullName;
    private string File_ => Path.Combine(_folder, "jogador.db");

    public void Dispose() => Directory.Delete(_folder, true);

    private static TechDef Tech(string id, string unit = "corredor") => new(id, unit, id, "", Hp: 2);

    /// <summary>Abre, usa e fecha, como uma sessão do jogo.</summary>
    private T Session<T>(Func<PlayerProfile, T> use)
    {
        using var database = new PlayerDatabase(File_);
        return use(new PlayerProfile(database));
    }

    private void Session(Action<PlayerProfile> use) => Session(p => { use(p); return 0; });

    [Fact]
    public void ChoicesSurviveClosingTheGame()
    {
        Session(p =>
        {
            p.SquadColor = 3;
            p.Rename("corredor", "  D'Ávila \"Zé\"; DROP TABLE player  ");
            p.Toggle(Tech("a"));
        });
        Session(p =>
        {
            Assert.Equal(3, p.SquadColor);
            Assert.Equal("D'Ávila \"Zé\"; DROP TABLE player", p.Nickname("corredor"));
            Assert.True(p.Has(Tech("a")));
            p.Rename("corredor", " ");
            p.Toggle(Tech("a"));
        });
        Session(p =>
        {
            Assert.Equal("", p.Nickname("corredor"));
            Assert.False(p.Has(Tech("a")));
        });
    }

    [Fact]
    public void AThirdTechReplacesTheOldestEvenAfterReopening()
    {
        Session(p => { p.Toggle(Tech("z")); p.Toggle(Tech("b")); });
        Session(p => p.Toggle(Tech("a")));
        string kept = Session(p => string.Concat(new[] { "z", "b", "a" }.Where(id => p.Has(Tech(id)))));
        Assert.Equal("ba", kept);
    }

    [Fact]
    public void InstalledTechsChangeOnlyTheirUnit()
    {
        using var database = new PlayerDatabase(null);
        var profile = new PlayerProfile(database);
        profile.Toggle(Tech("a"));
        var unit = TestData.Game.Units[GameData.Lead];
        Assert.Equal(unit.MaxHp * 2, profile.Apply(unit, [Tech("a"), Tech("a", "outro"), Tech("b")]).MaxHp);
    }

    [Fact]
    public void TheOldFileComesInOnceAndNeverOverNewerChoices()
    {
        const string old = """{"Color":2,"Names":{"corredor":"Rex","outro":""},"Techs":{"corredor":["b","a","a"],"outro":[]}}""";
        Session(p => Assert.True(p.Import(old)));
        Session(p =>
        {
            Assert.Equal((2, "Rex", ""), (p.SquadColor, p.Nickname("corredor"), p.Nickname("outro")));
            Assert.True(p.Has(Tech("a")) && p.Has(Tech("b")));
            Assert.False(p.Import("""{"Color":5}"""));
            Assert.Equal(2, p.SquadColor);
        });
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ quebrado")]
    [InlineData("null")]
    public void ABrokenOldFileIsIgnored(string json)
    {
        using var database = new PlayerDatabase(null);
        Assert.False(new PlayerProfile(database).Import(json));
    }

    [Fact]
    public void ADamagedDatabaseIsKeptAsideAndReplaced()
    {
        string garbage = new('x', 5000);
        File.WriteAllText(File_, garbage);
        var profile = PlayerProfile.Open(File_, out string? problem);
        Assert.NotNull(problem);
        profile.SquadColor = 4;
        profile.Dispose();
        Assert.Equal(garbage, File.ReadAllText(Assert.Single(Directory.GetFiles(_folder, "*.estragado-*"))));
        Assert.Equal(4, Session(p => p.SquadColor));
    }

    [Fact]
    public void ADatabaseFromANewerGameIsLeftAlone()
    {
        Session(p => p.SquadColor = 1);
        Execute("PRAGMA user_version = 999");
        byte[] before = File.ReadAllBytes(File_);
        using (var profile = PlayerProfile.Open(File_, out string? problem))
        {
            Assert.Contains("mais nova", problem);
            profile.SquadColor = 5;
        }
        Assert.Equal(before, File.ReadAllBytes(File_));
    }

    [Fact]
    public void AFailedSaveWarnsAndKeepsTheChoiceInMemory()
    {
        using var database = new PlayerDatabase(File_);
        var profile = new PlayerProfile(database);
        string? reason = null;
        profile.SaveFailed += r => reason = r;
        database.Run("PRAGMA query_only = 1");
        profile.SquadColor = 2;
        Assert.NotNull(reason);
        Assert.Equal(2, profile.SquadColor);
    }

    [Fact]
    public void TwoWindowsCanSaveToTheSameFile()
    {
        using var first = new PlayerDatabase(File_);
        using var second = new PlayerDatabase(File_);
        var (a, b) = (new PlayerProfile(first), new PlayerProfile(second));
        a.Rename("corredor", "Rex");
        b.SquadColor = 3;
        Session(p => Assert.Equal((3, "Rex"), (p.SquadColor, p.Nickname("corredor"))));
    }

    private void Execute(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={File_};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
