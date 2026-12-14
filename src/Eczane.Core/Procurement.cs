namespace Eczane.Core;

public sealed record Supplier(string Code, string Name);
public sealed record ReceivingLine(long Id, string Supplier, string Document, long StockId, int Quantity,
    decimal UnitCost);
public sealed record CountLine(long Id, long StockId, int Expected, int Counted, int Difference, string Reference);

public class Procurement(Database database, Inventory inventory) : ModuleServiceBase(database), ICodeDeletable
{
    public int LastFulfilledShortages => inventory.LastFulfilledShortages;

    public override string ModuleTitle => "Tedarik ve Sayım";

    public override int CountRecords() => Receipts().Count;

    public override string BuildSummary() =>
        $"{ModuleTitle}: {Suppliers().Count} tedarikçi, {Receipts().Count} mal kabul, {Counts().Count} sayım";
    public const string Schema = """
        CREATE TABLE IF NOT EXISTS suppliers (code TEXT PRIMARY KEY, name TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS receiving (
            id INTEGER PRIMARY KEY,
            supplier TEXT NOT NULL REFERENCES suppliers(code),
            document TEXT NOT NULL,
            line TEXT NOT NULL,
            stock_id INTEGER NOT NULL REFERENCES stock(id),
            quantity INTEGER NOT NULL,
            unit_cost INTEGER NOT NULL CHECK(unit_cost >= 0),
            UNIQUE(supplier, document, line)
        );
        CREATE TABLE IF NOT EXISTS stock_counts (
            id INTEGER PRIMARY KEY,
            stock_id INTEGER NOT NULL REFERENCES stock(id),
            expected INTEGER NOT NULL,
            counted INTEGER NOT NULL,
            reference TEXT NOT NULL,
            UNIQUE(stock_id, reference)
        );
        """;

    public void SaveSupplier(string? code, string? name)
    {
        using var connection = Database.Open();
        connection.Execute("""
            INSERT INTO suppliers VALUES ($p0,$p1) ON CONFLICT(code) DO UPDATE SET name=excluded.name;
            """, null, Validate.Reference(code, "Tedarikçi kodu").ToUpperInvariant(),
            Validate.Text(name, 120, "Tedarikçi adı"));
    }

    public void Delete(string? code)
    {
        var normalized = Validate.Reference(code, "Tedarikçi kodu").ToUpperInvariant();
        using var connection = Database.Open();
        using var used = connection.Command("SELECT 1 FROM receiving WHERE supplier=$p0 LIMIT 1;", null, normalized);
        if (used.ExecuteScalar() is not null)
            throw new RuleException("Mal kabul kaydı bulunan tedarikçi silinemez.");
        if (connection.Execute("DELETE FROM suppliers WHERE code=$p0;", null, normalized) == 0)
            throw new RuleException("Silinecek tedarikçi bulunamadı.");
    }

    public void Accept(string? supplier, string? document, string? line, string? identifier, int quantity,
        decimal cost, bool serialised)
    {
        var code = Validate.Reference(supplier, "Tedarikçi kodu").ToUpperInvariant();
        var reference = Validate.Reference(document, "Belge no.");
        var lineNumber = Validate.Reference(line, "Belge satırı");
        var unitCost = Money.Kuruş(cost);
        var box = serialised ? Barcode.Parse(identifier) : null;
        using var connection = Database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        using var lookup = connection.Command("SELECT 1 FROM suppliers WHERE code=$p0;", transaction, code);
        if (lookup.ExecuteScalar() is null)
            throw new RuleException("Tedarikçiyi önce kaydet.");
        using var prior = connection.Command("""
            SELECT 1 FROM receiving WHERE supplier=$p0 AND document=$p1 AND line=$p2;
            """, transaction, code, reference, lineNumber);
        if (prior.ExecuteScalar() is not null)
            throw new RuleException("Bu tedarikçi belge satırı daha önce işlendi.");

        var id = inventory.Receive(connection, transaction, box?.Gtin ?? Gtin.Normalize(identifier),
            box?.Serial, box?.Lot, box?.Expiry, quantity, reference);
        connection.Execute("""
            INSERT INTO receiving (supplier,document,line,stock_id,quantity,unit_cost)
            VALUES ($p0,$p1,$p2,$p3,$p4,$p5);
            """, transaction, code, reference, lineNumber, id, quantity, unitCost);
        transaction.Commit();
    }

    public void Count(long stockId, int counted, string? reference)
    {
        var code = Validate.Reference(reference, "Sayım referansı");
        using var connection = Database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        var stock = inventory.Find(connection, transaction, stockId);
        if (counted < 0 || counted > 100_000 || (stock.Serial is not null && counted > 1))
            throw new RuleException("Sayılan adet bu stok kaydı için geçersiz.");
        var affected = connection.Execute("""
            INSERT INTO stock_counts (stock_id,expected,counted,reference) VALUES ($p0,$p1,$p2,$p3)
            ON CONFLICT(stock_id,reference) DO NOTHING;
            """, transaction, stockId, stock.Quantity, counted, code);
        if (affected == 0)
            throw new RuleException("Bu sayım ve stok kaydı daha önce işlendi.");
        transaction.Commit();
    }

    public IReadOnlyList<Supplier> Suppliers()
    {
        using var connection = Database.Open();
        return connection.List("SELECT code,name FROM suppliers ORDER BY code;",
            row => new Supplier(row.GetString(0), row.GetString(1)));
    }

    public IReadOnlyList<ReceivingLine> Receipts()
    {
        using var connection = Database.Open();
        return connection.List("SELECT id,supplier,document,stock_id,quantity,unit_cost FROM receiving ORDER BY id DESC;",
            row => new ReceivingLine(row.GetInt64(0), row.GetString(1), row.GetString(2), row.GetInt64(3),
                row.GetInt32(4), row.GetInt64(5) / 100m));
    }

    public IReadOnlyList<CountLine> Counts()
    {
        using var connection = Database.Open();
        return connection.List("SELECT id,stock_id,expected,counted,counted-expected,reference FROM stock_counts ORDER BY id DESC;",
            row => new CountLine(row.GetInt64(0), row.GetInt64(1), row.GetInt32(2), row.GetInt32(3),
                row.GetInt32(4), row.GetString(5)));
    }
}
