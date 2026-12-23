using Microsoft.Data.Sqlite;

namespace Eczane.Core;

public sealed class Database(string path, TimeProvider clock)
{
    private readonly AsyncLocal<string?> actor = new();

    public IDisposable As(string name)
    {
        var previous = actor.Value;
        actor.Value = name;
        return new ActorScope(() => actor.Value = previous);
    }

    private sealed class ActorScope(Action reset) : IDisposable
    {
        public void Dispose() => reset();
    }

    public DateTimeOffset Now => clock.GetUtcNow();

    public DateOnly Today => DateOnly.FromDateTime(
        TimeZoneInfo.ConvertTime(Now, TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul")).DateTime);

    public SqliteConnection Open()
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            ForeignKeys = true,
            DefaultTimeout = 15
        }.ToString());
        connection.CreateFunction("eczane_actor", () => actor.Value ?? "sistem");
        connection.Open();
        return connection;
    }

    public void Initialize(params string[] schemas)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA journal_mode=WAL;";
        command.ExecuteScalar();
        using var transaction = connection.BeginTransaction();
        using var id = connection.Command("PRAGMA application_id;", transaction);
        if (id.ExecuteScalar() is not long appId || (appId != 0 && appId != Backups.ApplicationId))
            throw new RuleException("Bu SQLite dosyası Eczane Yönetimi biçiminde değil.");
        connection.Execute($"PRAGMA application_id={Backups.ApplicationId};", transaction);
        foreach (var schema in schemas)
            connection.Execute(schema, transaction);
        transaction.Commit();
    }
}

internal static class Sql
{
    public static SqliteCommand Command(this SqliteConnection connection, string sql,
        SqliteTransaction? transaction, params object?[] values)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Transaction = transaction;
        for (var index = 0; index < values.Length; index++)
            command.Parameters.AddWithValue($"$p{index}", values[index] ?? DBNull.Value);
        return command;
    }

    public static int Execute(this SqliteConnection connection, string sql,
        SqliteTransaction? transaction, params object?[] values)
    {
        using var command = connection.Command(sql, transaction, values);
        return command.ExecuteNonQuery();
    }

    public static List<T> List<T>(this SqliteConnection connection, string sql,
        Func<SqliteDataReader, T> read, params object?[] values)
    {
        using var command = connection.Command(sql, null, values);
        using var reader = command.ExecuteReader();
        var result = new List<T>();
        while (reader.Read())
            result.Add(read(reader));
        return result;
    }
}
