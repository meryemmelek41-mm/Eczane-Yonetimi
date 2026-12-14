using Microsoft.Data.Sqlite;

namespace Eczane.Core;

public sealed record SaleRequest(long StockId, int Quantity);
public sealed record Sale(long Id, string Reference, string Payment, decimal Total, string State, DateOnly Day);
public sealed record SaleLine(long StockId, int Quantity, decimal UnitPrice);
public sealed record ShortageDemand(long Id, string Reference, string Gtin, string ProductName, int Quantity,
    decimal EstimatedAmount, string Note, string Status, DateOnly Day);

public class Sales(Database database, Inventory inventory) : ModuleServiceBase(database), ICodeDeletable
{
    public static IReadOnlyList<string> Payments { get; } = Array.AsReadOnly(new[] { "Nakit", "Kart" });

    public override string ModuleTitle => "Satış ve İade";

    public override int CountRecords() => History().Count;

    public override string BuildSummary()
    {
        var completed = History().Where(sale => sale.State == "Tamamlandı").ToList();
        var waitingShortages = Shortages().Count(item => item.Status == "Bekliyor");
        return $"{ModuleTitle}: {completed.Count} aktif satış ({completed.Sum(s => s.Total):N2} TL), {waitingShortages} yok-ilaç talebi";
    }

    public const string Schema = """
        CREATE TABLE IF NOT EXISTS sales (
            id INTEGER PRIMARY KEY,
            reference TEXT NOT NULL UNIQUE,
            payment TEXT NOT NULL CHECK(payment IN ('Nakit','Kart')),
            total INTEGER NOT NULL CHECK(total >= 0),
            day TEXT NOT NULL,
            void_day TEXT,
            void_reference TEXT UNIQUE
        );
        CREATE TABLE IF NOT EXISTS sale_lines (
            sale_id INTEGER NOT NULL REFERENCES sales(id),
            stock_id INTEGER NOT NULL REFERENCES stock(id),
            quantity INTEGER NOT NULL CHECK(quantity > 0),
            price INTEGER NOT NULL CHECK(price >= 0),
            PRIMARY KEY(sale_id,stock_id)
        );
        CREATE TABLE IF NOT EXISTS shortages (
            id INTEGER PRIMARY KEY,
            reference TEXT NOT NULL UNIQUE,
            gtin TEXT NOT NULL REFERENCES products(gtin),
            quantity INTEGER NOT NULL CHECK(quantity > 0),
            note TEXT NOT NULL,
            status TEXT NOT NULL CHECK(status IN ('Bekliyor','Karşılandı')),
            day TEXT NOT NULL
        );
        """;

    public void Checkout(string? reference, string? payment, IReadOnlyList<SaleRequest> lines)
    {
        var code = Validate.Reference(reference, "Satış referansı");
        if (payment is null || !Payments.Contains(payment))
            throw new RuleException("Ödeme türünü seç.");
        if (lines.Count is < 1 or > 100 || lines.Select(line => line.StockId).Distinct().Count() != lines.Count)
            throw new RuleException("Sepet 1–100 benzersiz stok satırı içermeli.");

        using var connection = Database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        using var insert = connection.Command("""
            INSERT INTO sales (reference,payment,total,day) VALUES ($p0,$p1,0,$p2)
            ON CONFLICT(reference) DO NOTHING RETURNING id;
            """, transaction, code, payment, Validate.Date(Database.Today));
        if (insert.ExecuteScalar() is not long saleId)
            throw new RuleException("Bu satış referansı daha önce kullanıldı.");

        long total = 0;
        foreach (var request in lines)
        {
            var stock = inventory.Find(connection, transaction, request.StockId);
            if (stock.Status != "Raf" || stock.Expiry < Database.Today
                || request.Quantity < 1 || request.Quantity > stock.Quantity)
                throw new RuleException($"Stok {request.StockId} bu çıkış için uygun değil.");
            inventory.RequireNoRecall(connection, transaction, stock.Gtin, stock.Lot);
            using var priceQuery = connection.Command("SELECT price FROM products WHERE gtin=$p0;", transaction, stock.Gtin);
            var price = (long)priceQuery.ExecuteScalar()!;
            total += price * request.Quantity;
            var remaining = stock.Quantity - request.Quantity;
            connection.Execute("UPDATE stock SET quantity=$p0,status=$p1 WHERE id=$p2;", transaction,
                remaining, remaining == 0 ? "Kapalı" : "Raf", stock.Id);
            connection.Execute("INSERT INTO sale_lines VALUES ($p0,$p1,$p2,$p3);", transaction,
                saleId, stock.Id, request.Quantity, price);
            inventory.Record(connection, transaction, stock.Id, "Satış", -request.Quantity, code);
        }

        connection.Execute("UPDATE sales SET total=$p0 WHERE id=$p1;", transaction, total, saleId);
        transaction.Commit();
    }

    public void Return(long saleId, string? reference)
    {
        var code = Validate.Reference(reference, "İade referansı");
        using var connection = Database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);

        using var referenceQuery = connection.Command("SELECT 1 FROM sales WHERE void_reference=$p0;", transaction, code);
        if (referenceQuery.ExecuteScalar() is not null)
            throw new RuleException("Bu iade referansı daha önce kullanıldı.");
        if (connection.Execute("""
            UPDATE sales SET void_day=$p0,void_reference=$p1 WHERE id=$p2 AND void_day IS NULL;
            """, transaction, Validate.Date(Database.Today), code, saleId) == 0)
            throw new RuleException("Açık satış bulunamadı veya satış daha önce iade edildi.");

        foreach (var line in Lines(connection, transaction, saleId))
        {
            var stock = inventory.Find(connection, transaction, line.StockId);
            long target = stock.Id;
            if (stock.Serial is not null)
            {
                if (stock.Quantity != 0 || stock.Status != "Kapalı")
                    throw new RuleException("İade edilecek kutunun stok durumu uyuşmuyor.");
                connection.Execute("UPDATE stock SET quantity=1,status='Karantina' WHERE id=$p0;", transaction, target);
            }
            else
            {
                using var insert = connection.Command("""
                    INSERT INTO stock (gtin,lot,expiry,quantity,status) VALUES ($p0,$p1,$p2,$p3,'Karantina') RETURNING id;
                    """, transaction, stock.Gtin, stock.Lot,
                    stock.Expiry is {} expiry ? Validate.Date(expiry) : null, line.Quantity);
                target = (long)insert.ExecuteScalar()!;
            }
            inventory.Record(connection, transaction, target, "İade / karantina", line.Quantity, code);
        }

        transaction.Commit();
    }

    public void LogShortage(string? reference, string? barcode, int quantity, string? note)
    {
        var code = Validate.Reference(reference, "Talep referansı").ToUpperInvariant();
        var gtin = Gtin.Normalize(barcode);
        if (quantity is < 1 or > 1_000)
            throw new RuleException("Talep adedi 1–1.000 arasında olmalı.");
        var cleanNote = Validate.Text(note, 120, "Talep notu");

        using var connection = Database.Open();
        using var product = connection.Command("SELECT 1 FROM products WHERE gtin=$p0;", null, gtin);
        if (product.ExecuteScalar() is null)
            throw new RuleException("Önce bu GTIN için ürün kataloğunda kart oluştur.");

        var affected = connection.Execute("""
            INSERT INTO shortages (reference,gtin,quantity,note,status,day)
            VALUES ($p0,$p1,$p2,$p3,'Bekliyor',$p4)
            ON CONFLICT(reference) DO NOTHING;
            """, null, code, gtin, quantity, cleanNote, Validate.Date(Database.Today));
        if (affected == 0)
            throw new RuleException("Bu talep referansı daha önce kullanıldı.");
    }

    public void Delete(string? code)
    {
        var reference = Validate.Reference(code, "Talep referansı").ToUpperInvariant();
        using var connection = Database.Open();
        if (connection.Execute("DELETE FROM shortages WHERE reference=$p0;", null, reference) == 0)
            throw new RuleException("Silinecek yok-ilaç talep kaydı bulunamadı.");
    }

    public IReadOnlyList<ShortageDemand> Shortages()
    {
        using var connection = Database.Open();
        return connection.List("""
            SELECT sh.id,sh.reference,sh.gtin,p.name,sh.quantity,p.price,sh.note,sh.status,sh.day
            FROM shortages sh JOIN products p ON p.gtin=sh.gtin
            ORDER BY CASE sh.status WHEN 'Bekliyor' THEN 0 ELSE 1 END, sh.id DESC;
            """, row =>
        {
            var qty = row.GetInt32(4);
            var unitPrice = row.GetInt64(5) / 100m;
            return new ShortageDemand(
                row.GetInt64(0),
                row.GetString(1),
                row.GetString(2),
                row.GetString(3),
                qty,
                qty * unitPrice,
                row.GetString(6),
                row.GetString(7),
                Validate.ReadDate(row.GetString(8)));
        });
    }

    public decimal PendingShortageTotal() => Shortages()
        .Where(item => item.Status == "Bekliyor")
        .Sum(item => item.EstimatedAmount);

    public IReadOnlyList<Sale> History()
    {
        using var connection = Database.Open();
        return connection.List("""
            SELECT id,reference,payment,total,CASE WHEN void_day IS NULL THEN 'Tamamlandı' ELSE 'İade' END,day
            FROM sales ORDER BY id DESC;
            """, row => new Sale(row.GetInt64(0), row.GetString(1), row.GetString(2), row.GetInt64(3) / 100m,
                row.GetString(4), Validate.ReadDate(row.GetString(5))));
    }

    private static List<SaleLine> Lines(SqliteConnection connection, SqliteTransaction transaction, long saleId)
    {
        using var query = connection.Command("SELECT stock_id,quantity,price FROM sale_lines WHERE sale_id=$p0;",
            transaction, saleId);
        using var reader = query.ExecuteReader();
        var result = new List<SaleLine>();
        while (reader.Read())
            result.Add(new SaleLine(reader.GetInt64(0), reader.GetInt32(1), reader.GetInt64(2) / 100m));
        return result;
    }
}
