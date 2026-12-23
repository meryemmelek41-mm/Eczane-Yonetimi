using Microsoft.Data.Sqlite;

namespace Eczane.Core;

public interface IBackupService
{
    FileStream AcquireMaintenanceLock();
    string Backup(string destination);
    string? Restore(string sourceFile);
}

public sealed class Backups(string databasePath, TimeProvider clock) : IBackupService
{
    internal const int ApplicationId = 0x455A4E31;
    private readonly string databasePath = Path.GetFullPath(databasePath);

    public FileStream AcquireMaintenanceLock()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);
        try
        {
            return new FileStream(databasePath + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException error)
        {
            throw new RuleException($"Veritabanı kilidi açılamadı. Uygulamayı durdurup tekrar dene. ({error.GetType().Name})");
        }
    }

    public string Backup(string destination)
    {
        var target = DifferentPath(destination);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        var temp = target + $".{Guid.NewGuid():N}.tmp";
        try
        {
            using (var source = Open(databasePath, SqliteOpenMode.ReadOnly))
            {
                using var copy = Open(temp, SqliteOpenMode.ReadWriteCreate);
                source.BackupDatabase(copy);
                Check(copy);
            }
            File.Move(temp, target, overwrite: false);
            return target;
        }
        finally
        {
            File.Delete(temp);
        }
    }

    public string? Restore(string sourceFile)
    {
        var sourcePath = DifferentPath(sourceFile);
        var temp = databasePath + $".{Guid.NewGuid():N}.tmp";
        try
        {
            using (var source = Open(sourcePath, SqliteOpenMode.ReadOnly))
            {
                Check(source);
                using var copy = Open(temp, SqliteOpenMode.ReadWriteCreate);
                source.BackupDatabase(copy);
                using var journal = copy.Command("PRAGMA journal_mode=DELETE;", null);
                journal.ExecuteScalar();
                Check(copy);
            }

            SqliteConnection.ClearAllPools();

            string? previous = null;
            if (File.Exists(databasePath))
            {
                previous = Backup(databasePath + $".onceki-{clock.GetUtcNow():yyyyMMddHHmmss}-{Guid.NewGuid():N}.sqlite");
                using var existing = Open(databasePath, SqliteOpenMode.ReadWrite);
                using var checkpoint = existing.Command("PRAGMA wal_checkpoint(TRUNCATE);", null);
                using var result = checkpoint.ExecuteReader();
                result.Read();
                if (result.GetInt32(0) != 0)
                    throw new RuleException("SQLite dosyası açık. Geri yükleme durduruldu.");
            }

            if (File.Exists(databasePath + "-wal") || File.Exists(databasePath + "-shm"))
                throw new RuleException("SQLite yan dosyaları hâlâ açık. Geri yükleme durduruldu.");

            File.Move(temp, databasePath, overwrite: true);
            return previous;
        }
        finally
        {
            File.Delete(temp);
        }
    }

    private string DifferentPath(string file)
    {
        var full = Path.GetFullPath(file);
        if (string.Equals(full, databasePath, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            throw new RuleException("Yedek ve çalışma veritabanı farklı dosyalar olmalı.");
        return full;
    }

    private static SqliteConnection Open(string path, SqliteOpenMode mode)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = mode,
            Pooling = false,
            ForeignKeys = true
        }.ToString());
        connection.Open();
        return connection;
    }

    private static void Check(SqliteConnection connection)
    {
        using var app = connection.Command("PRAGMA application_id;", null);
        using var quick = connection.Command("PRAGMA quick_check;", null);
        using var tables = connection.Command("""
            SELECT COUNT(*) FROM sqlite_schema WHERE type='table'
            AND name IN ('products','stock','sales','audit_events');
            """, null);
        using var foreignKeys = connection.Command("PRAGMA foreign_key_check;", null);
        if ((long)app.ExecuteScalar()! != ApplicationId || !Equals(quick.ExecuteScalar(), "ok")
            || (long)tables.ExecuteScalar()! != 4 || foreignKeys.ExecuteScalar() is not null)
            throw new RuleException("Yedek dosyasının uygulama biçimi veya bütünlük kontrolü geçersiz.");
    }
}
