using Microsoft.Data.Sqlite;

namespace Eczane.Core;

public sealed record WorkflowKind(string Key, string Label);
public sealed record OfficialTask(long Id, string Kind, string LocalReference, string State,
    string? SimulatedReference, DateTimeOffset Updated);
public sealed record OfficialTaskEvent(long Id, long TaskId, string State, string? SimulatedReference,
    DateTimeOffset Time);
public sealed record UnreconciledItem(string Area, string LocalReference, string SuggestedKind, string SuggestedLabel);

public class Reconciliation(Database database) : ModuleServiceBase(database)
{
    public static IReadOnlyList<WorkflowKind> Kinds { get; } = Array.AsReadOnly(new[]
    {
        new WorkflowKind("ITS-KABUL", "İTS · Mal alım"),
        new WorkflowKind("ITS-SATIS", "İTS · Satış"),
        new WorkflowKind("ITS-IPTAL", "İTS · Satış iptali"),
        new WorkflowKind("ITS-IADE", "İTS · Tedarikçiye iade"),
        new WorkflowKind("ITS-DEVIR", "İTS · Mal devir"),
        new WorkflowKind("ITS-DEAK", "İTS · Deaktivasyon incelemesi"),
        new WorkflowKind("ITS-STOK", "İTS · Stok mutabakatı"),
        new WorkflowKind("MEDULA-RECETE", "MEDULA · Reçete kontrolü"),
        new WorkflowKind("MEDULA-DONEM", "MEDULA · Dönem faturalaması"),
        new WorkflowKind("RECETEM", "Reçetem · İzlemeye tabi reçete"),
        new WorkflowKind("UTS-ALIM", "ÜTS · Ürün alım bildirimi incelemesi"),
        new WorkflowKind("UTS-VERME", "ÜTS · Ürün verme bildirimi incelemesi"),
        new WorkflowKind("GIB", "GİB · Mali belge mutabakatı")
    });

    public override string ModuleTitle => "Kurum Bildirim Takibi";

    public override int CountRecords() => History().Count;

    public override string BuildSummary()
    {
        var items = History();
        var pending = items.Count(item => item.State == "Bekliyor");
        var rejected = items.Count(item => item.State == "Demo ret");
        var confirmed = items.Count(item => item.State == "Demo teyit");
        return $"{ModuleTitle}: {pending} bekliyor, {rejected} ret, {confirmed} teyit";
    }

    public const string Schema = """
        CREATE TABLE IF NOT EXISTS official_tasks (
            id INTEGER PRIMARY KEY,
            kind TEXT NOT NULL,
            local_reference TEXT NOT NULL,
            state TEXT NOT NULL CHECK(state IN ('Bekliyor','Demo teyit','Demo ret')),
            simulated_reference TEXT,
            updated TEXT NOT NULL,
            UNIQUE(kind, local_reference)
        );
        CREATE TABLE IF NOT EXISTS official_task_events (
            id INTEGER PRIMARY KEY,
            task_id INTEGER NOT NULL REFERENCES official_tasks(id),
            state TEXT NOT NULL,
            simulated_reference TEXT,
            time TEXT NOT NULL
        );
        """;

    public void Queue(string? kind, string? localReference)
    {
        if (!Kinds.Any(entry => entry.Key == kind))
            throw new RuleException("Bir işlem türü seç.");
        var reference = Validate.Reference(localReference, "Yerel referans");
        using var connection = Database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        using var command = connection.Command("""
            INSERT INTO official_tasks (kind,local_reference,state,updated)
            VALUES ($p0,$p1,'Bekliyor',$p2) ON CONFLICT(kind,local_reference) DO NOTHING RETURNING id;
            """, transaction, kind, reference, Database.Now.ToString("O"));
        if (command.ExecuteScalar() is not long id)
            throw new RuleException("Bu işlem zaten takip listesinde.");
        Record(connection, transaction, id, "Bekliyor", null);
        transaction.Commit();
    }

    public void Update(long id, bool? success, string? input)
    {
        var next = success switch { true => "Demo teyit", false => "Demo ret", null => "Bekliyor" };
        var previous = success is null ? "Demo ret" : "Bekliyor";
        var reference = success is null ? null : Validate.Reference(input, "Demo yanıtı").ToUpperInvariant();
        if (reference is not null && (!reference.StartsWith("DEMO-", StringComparison.Ordinal) || reference.Length <= 5))
            throw new RuleException("Yanıt referansı DEMO- ile başlamalı.");
        using var connection = Database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        if (connection.Execute("""
            UPDATE official_tasks SET state=$p1,simulated_reference=$p2,updated=$p3 WHERE id=$p0 AND state=$p4;
            """, transaction, id, next, reference, Database.Now.ToString("O"), previous) != 1)
            throw new RuleException("İşlem bulunamadı veya durum geçişi geçersiz.");
        Record(connection, transaction, id, next, reference);
        transaction.Commit();
    }

    public void DeletePending(long id)
    {
        using var connection = Database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        using var check = connection.Command("SELECT state FROM official_tasks WHERE id=$p0;", transaction, id);
        var state = check.ExecuteScalar() as string
            ?? throw new RuleException("Silinecek takip kaydı bulunamadı.");
        if (state == "Demo teyit")
            throw new RuleException("Teyit edilmiş kurum bildirimi silinemez.");

        connection.Execute("DELETE FROM official_task_events WHERE task_id=$p0;", transaction, id);
        connection.Execute("DELETE FROM official_tasks WHERE id=$p0;", transaction, id);
        transaction.Commit();
    }

    public IReadOnlyList<OfficialTask> History()
    {
        using var connection = Database.Open();
        return connection.List("""
            SELECT id,kind,local_reference,state,simulated_reference,updated FROM official_tasks ORDER BY id DESC;
            """, row => new OfficialTask(row.GetInt64(0), row.GetString(1), row.GetString(2), row.GetString(3),
                row.IsDBNull(4) ? null : row.GetString(4), DateTimeOffset.Parse(row.GetString(5))));
    }

    public IReadOnlyList<OfficialTaskEvent> Events(long? taskId = null)
    {
        using var connection = Database.Open();
        if (taskId is {} id)
        {
            return connection.List("""
                SELECT id,task_id,state,simulated_reference,time FROM official_task_events
                WHERE task_id=$p0 ORDER BY id DESC;
                """, ReadEvent, id);
        }

        return connection.List("""
            SELECT id,task_id,state,simulated_reference,time FROM official_task_events
            ORDER BY id DESC LIMIT 100;
            """, ReadEvent);
    }

    public IReadOnlyList<UnreconciledItem> DetectUnreconciledItems()
    {
        var missing = new List<UnreconciledItem>();
        using var connection = Database.Open();

        if (TableExists(connection, "sales"))
        {
            var sales = connection.List("""
                SELECT s.reference FROM sales s
                WHERE s.void_day IS NULL
                  AND NOT EXISTS (
                      SELECT 1 FROM official_tasks t
                      WHERE t.kind='ITS-SATIS' AND t.local_reference=s.reference
                  )
                ORDER BY s.id DESC;
                """, row => row.GetString(0));
            foreach (var saleRef in sales)
                missing.Add(new UnreconciledItem("Satış", saleRef, "ITS-SATIS", "İTS · Satış"));
        }

        if (TableExists(connection, "prescriptions"))
        {
            var closedPrescriptions = connection.List("""
                SELECT p.reference,p.channel FROM prescriptions p
                WHERE p.state='Kapalı'
                  AND NOT EXISTS (
                      SELECT 1 FROM official_tasks t
                      WHERE t.kind IN ('MEDULA-RECETE','RECETEM') AND t.local_reference=p.reference
                  )
                ORDER BY p.day DESC,p.reference;
                """, row => (Reference: row.GetString(0), Channel: row.GetString(1)));

            foreach (var (presRef, channel) in closedPrescriptions)
            {
                var kind = channel == "Reçetem" ? "RECETEM" : "MEDULA-RECETE";
                var label = channel == "Reçetem" ? "Reçetem · İzlemeye tabi reçete" : "MEDULA · Reçete kontrolü";
                missing.Add(new UnreconciledItem("Kapalı Reçete", presRef, kind, label));
            }
        }

        return missing;
    }

    public int AutoQueueMissing()
    {
        var items = DetectUnreconciledItems();
        if (items.Count == 0)
            throw new RuleException("Kuyruğa alınmamış eksik satış veya kapalı reçete bildirimi bulunmuyor.");

        var queued = 0;
        using var connection = Database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        var now = Database.Now.ToString("O");
        foreach (var item in items)
        {
            using var cmd = connection.Command("""
                INSERT INTO official_tasks (kind,local_reference,state,updated)
                VALUES ($p0,$p1,'Bekliyor',$p2) ON CONFLICT(kind,local_reference) DO NOTHING RETURNING id;
                """, transaction, item.SuggestedKind, item.LocalReference, now);
            if (cmd.ExecuteScalar() is long taskId)
            {
                Record(connection, transaction, taskId, "Bekliyor", null);
                queued++;
            }
        }
        transaction.Commit();
        return queued;
    }

    private static bool TableExists(SqliteConnection connection, string tableName)
    {
        using var cmd = connection.Command(
            "SELECT 1 FROM sqlite_master WHERE type='table' AND name=$p0;", null, tableName);
        return cmd.ExecuteScalar() is not null;
    }

    private static OfficialTaskEvent ReadEvent(SqliteDataReader row) => new(
        row.GetInt64(0),
        row.GetInt64(1),
        row.GetString(2),
        row.IsDBNull(3) ? null : row.GetString(3),
        DateTimeOffset.Parse(row.GetString(4)));

    private void Record(SqliteConnection connection, SqliteTransaction transaction, long id,
        string state, string? reference) =>
        connection.Execute("""
            INSERT INTO official_task_events (task_id,state,simulated_reference,time) VALUES ($p0,$p1,$p2,$p3);
            """, transaction, id, state, reference, Database.Now.ToString("O"));
}
