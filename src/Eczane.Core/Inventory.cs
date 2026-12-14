using Microsoft.Data.Sqlite;

namespace Eczane.Core;

public sealed record StockItem(long Id, string Gtin, string Name, string? Serial, string? Lot, DateOnly? Expiry,
    int Quantity, string Status);
public sealed record StockMovement(long Id, long StockId, string Type, int Quantity, string Reference,
    DateTimeOffset Time);

public class Inventory(Database database) : ModuleServiceBase(database)
{
    public int LastFulfilledShortages { get; private set; }

    public override string ModuleTitle => "Stok ve Karekod";

    public override int CountRecords() => Items().Count;

    public override string BuildSummary()
    {
        var list = Items();
        var shelfCount = list.Count(item => item.Status == "Raf");
        return $"{ModuleTitle}: {shelfCount} rafta / toplam {list.Count} stok kaydı";
    }
    public const string Schema = """
        CREATE TABLE IF NOT EXISTS stock (
            id INTEGER PRIMARY KEY,
            gtin TEXT NOT NULL REFERENCES products(gtin),
            serial TEXT,
            lot TEXT,
            expiry TEXT,
            quantity INTEGER NOT NULL CHECK(quantity >= 0),
            status TEXT NOT NULL CHECK(status IN ('Raf', 'Karantina', 'Kapalı')),
            UNIQUE(gtin, serial)
        );
        CREATE TABLE IF NOT EXISTS movements (
            id INTEGER PRIMARY KEY,
            stock_id INTEGER NOT NULL REFERENCES stock(id),
            type TEXT NOT NULL,
            quantity INTEGER NOT NULL,
            reference TEXT NOT NULL,
            time TEXT NOT NULL
        );
        """;

    public IReadOnlyList<StockItem> Items()
    {
        using var connection = Database.Open();
        return connection.List(SelectStock + " ORDER BY stock.id DESC;", ReadStock);
    }

    public IReadOnlyList<StockMovement> Movements()
    {
        using var connection = Database.Open();
        return connection.List("SELECT id,stock_id,type,quantity,reference,time FROM movements ORDER BY id DESC;",
            row => new StockMovement(row.GetInt64(0), row.GetInt64(1), row.GetString(2), row.GetInt32(3),
                row.GetString(4), DateTimeOffset.Parse(row.GetString(5))));
    }

    public long ReceiveBox(string? scan, string? reference)
    {
        var box = Barcode.Parse(scan);
        using var connection = Database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        var id = Receive(connection, transaction, box.Gtin, box.Serial, box.Lot, box.Expiry, 1,
            Validate.Reference(reference, "Giriş referansı"));
        transaction.Commit();
        return id;
    }

    internal long Receive(SqliteConnection connection, SqliteTransaction transaction, string gtin, string? serial,
        string? lot, DateOnly? expiry, int quantity, string reference)
    {
        using var product = connection.Command("SELECT serialised FROM products WHERE gtin=$p0;", transaction, gtin);
        if (product.ExecuteScalar() is not long track)
            throw new RuleException("Önce bu GTIN için bir ürün kartı oluştur.");
        if ((track == 1) != (serial is not null))
            throw new RuleException("Ürün kartının takip türü bu girişle uyuşmuyor.");
        if (expiry < Database.Today)
            throw new RuleException("Son kullanma tarihi geçmiş ürün rafa alınamaz.");
        if (quantity is < 1 or > 100_000 || (serial is not null && quantity != 1))
            throw new RuleException("Giriş adedi geçersiz.");

        RequireNoRecall(connection, transaction, gtin, lot);

        using var insert = connection.Command("""
            INSERT INTO stock (gtin,serial,lot,expiry,quantity,status)
            VALUES ($p0,$p1,$p2,$p3,$p4,'Raf') ON CONFLICT(gtin,serial) DO NOTHING RETURNING id;
            """, transaction, gtin, serial, lot, expiry is {} date ? Validate.Date(date) : null, quantity);
        if (insert.ExecuteScalar() is not long id)
            throw new RuleException("Bu GTIN ve seri numarası daha önce kaydedildi.");
        Record(connection, transaction, id, "Giriş", quantity, reference);
        LastFulfilledShortages = FulfillWaitingShortages(connection, transaction, gtin);
        return id;
    }

    private static int FulfillWaitingShortages(SqliteConnection connection, SqliteTransaction transaction, string gtin)
    {
        using var check = connection.Command(
            "SELECT 1 FROM sqlite_master WHERE type='table' AND name='shortages';", transaction);
        if (check.ExecuteScalar() is null)
            return 0;
        return connection.Execute(
            "UPDATE shortages SET status='Karşılandı' WHERE gtin=$p0 AND status='Bekliyor';",
            transaction, gtin);
    }

    internal void Record(SqliteConnection connection, SqliteTransaction transaction, long id,
        string type, int quantity, string reference) => connection.Execute("""
        INSERT INTO movements (stock_id,type,quantity,reference,time) VALUES ($p0,$p1,$p2,$p3,$p4);
        """, transaction, id, type, quantity, reference, Database.Now.ToString("O"));

    internal StockItem Find(SqliteConnection connection, SqliteTransaction transaction, long id)
    {
        using var command = connection.Command(SelectStock + " WHERE stock.id=$p0;", transaction, id);
        using var reader = command.ExecuteReader();
        if (!reader.Read())
            throw new RuleException("Stok kaydı bulunamadı.");
        return ReadStock(reader);
    }

    internal void RequireNoRecall(SqliteConnection connection, SqliteTransaction transaction,
        string gtin, string? lot)
    {
        if (lot is null)
            return;
        using var tableCheck = connection.Command(
            "SELECT 1 FROM sqlite_master WHERE type='table' AND name='recalls';", transaction);
        if (tableCheck.ExecuteScalar() is null)
            return;
        using var command = connection.Command("""
            SELECT 1 FROM recalls WHERE gtin=$p0 AND lot=$p1 AND active=1;
            """, transaction, gtin, lot);
        if (command.ExecuteScalar() is not null)
            throw new RuleException("Bu parti için aktif geri çekme kaydı var.");
    }

    internal const string SelectStock = """
        SELECT stock.id,stock.gtin,products.name,stock.serial,stock.lot,stock.expiry,stock.quantity,stock.status
        FROM stock JOIN products ON products.gtin=stock.gtin
        """;

    internal static StockItem ReadStock(SqliteDataReader row) => new(row.GetInt64(0), row.GetString(1),
        row.GetString(2), row.IsDBNull(3) ? null : row.GetString(3), row.IsDBNull(4) ? null : row.GetString(4),
        row.IsDBNull(5) ? null : Validate.ReadDate(row.GetString(5)), row.GetInt32(6), row.GetString(7));
}
