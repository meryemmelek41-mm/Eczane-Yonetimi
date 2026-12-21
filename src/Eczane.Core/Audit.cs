namespace Eczane.Core;

public sealed record AuditEntry(long Id, string Actor, string Area, string Action, string Key, DateTimeOffset Time);

public class Audit(Database database) : ModuleServiceBase(database)
{
    public override string ModuleTitle => "Denetim Kaydı";

    public override int CountRecords() => Recent().Count;

    public override string BuildSummary() => $"{ModuleTitle}: son {Recent().Count} işlem izleniyor";

    public const string Schema = """
        CREATE TABLE IF NOT EXISTS audit_events (
            id INTEGER PRIMARY KEY,
            actor TEXT NOT NULL,
            area TEXT NOT NULL,
            action TEXT NOT NULL,
            key TEXT NOT NULL,
            time TEXT NOT NULL
        );
        """;

    public static IEnumerable<string> TriggerSchemas()
    {
        var logs = new (string Table, string Key, bool AlsoUpdate, bool AlsoDelete)[]
        {
            ("products", "gtin", true, true),
            ("movements", "id", false, false),
            ("suppliers", "code", true, true),
            ("receiving", "id", false, false),
            ("stock_counts", "id", false, false),
            ("recalls", "reference", true, true),
            ("temperatures", "id", false, false),
            ("sales", "reference", true, false),
            ("shortages", "reference", true, true),
            ("prescriptions", "reference", true, true),
            ("prescription_lines", "reference", true, true),
            ("official_task_events", "id", false, false),
            ("expenses", "reference", false, true),
            ("cash_counts", "reference", false, false)
        };

        foreach (var (table, key, alsoUpdate, alsoDelete) in logs)
        {
            yield return Trigger(table, key, "INSERT", "Ekleme", useOldRow: false);
            if (alsoUpdate)
                yield return Trigger(table, key, "UPDATE", "Güncelleme", useOldRow: false);
            if (alsoDelete)
                yield return Trigger(table, key, "DELETE", "Silme", useOldRow: true);
        }
    }

    private static string Trigger(string table, string key, string operation, string label, bool useOldRow)
    {
        var rowRef = useOldRow ? "OLD" : "NEW";
        return $"""
            CREATE TRIGGER IF NOT EXISTS audit_{table}_{operation.ToLowerInvariant()} AFTER {operation} ON {table}
            BEGIN
                INSERT INTO audit_events (actor,area,action,key,time)
                VALUES (eczane_actor(),'{table}','{label}',CAST({rowRef}.{key} AS TEXT),
                    strftime('%Y-%m-%dT%H:%M:%fZ','now'));
            END;
            """;
    }

    public IReadOnlyList<AuditEntry> Recent()
    {
        using var connection = Database.Open();
        return connection.List("SELECT id,actor,area,action,key,time FROM audit_events ORDER BY id DESC LIMIT 500;",
            row => new AuditEntry(row.GetInt64(0), row.GetString(1), row.GetString(2), row.GetString(3),
                row.GetString(4), DateTimeOffset.Parse(row.GetString(5))));
    }
}
