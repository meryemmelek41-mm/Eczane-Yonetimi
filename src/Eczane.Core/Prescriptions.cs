namespace Eczane.Core;

public sealed record Prescription(string Reference, string Channel, string State, int Lines, DateOnly Day);
public sealed record PrescriptionLine(string Reference, string Gtin, string Product, int Quantity);
public sealed record PrescriptionLineDetail(string Reference, string Gtin, string Product, int Quantity,
    long AvailableOnShelf, decimal LineTotal, string StockReadiness);

public class Prescriptions(Database database) : ModuleServiceBase(database), ICodeDeletable
{
    public static IReadOnlyList<string> Channels { get; } = Array.AsReadOnly(new[] { "MEDULA", "Reçetem", "Matbu demo" });

    public override string ModuleTitle => "Reçete İş Akışı";

    public override int CountRecords() => History().Count;

    public override string BuildSummary()
    {
        var list = History();
        var active = list.Count(item => item.State is "Taslak" or "İncelendi");
        var closed = list.Count(item => item.State == "Kapalı");
        return $"{ModuleTitle}: {active} açık/incelemede, {closed} kapalı reçete";
    }

    public const string Schema = """
        CREATE TABLE IF NOT EXISTS prescriptions (
            reference TEXT PRIMARY KEY,
            channel TEXT NOT NULL,
            state TEXT NOT NULL CHECK(state IN ('Taslak','İncelendi','Kapalı','İptal')),
            day TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS prescription_lines (
            reference TEXT NOT NULL REFERENCES prescriptions(reference),
            gtin TEXT NOT NULL REFERENCES products(gtin),
            quantity INTEGER NOT NULL CHECK(quantity > 0),
            PRIMARY KEY(reference,gtin)
        );
        """;

    public void Create(string? input, string? channel)
    {
        var reference = DemoReference(input);
        if (channel is null || !Channels.Contains(channel))
            throw new RuleException("Bir reçete kanalı seç.");
        using var connection = Database.Open();
        if (connection.Execute("""
            INSERT INTO prescriptions VALUES ($p0,$p1,'Taslak',$p2) ON CONFLICT(reference) DO NOTHING;
            """, null, reference, channel, Validate.Date(Database.Today)) == 0)
            throw new RuleException("Bu demo reçete referansı zaten var.");
    }

    public void AddLine(string? input, string? barcode, int quantity)
    {
        var reference = DemoReference(input);
        var gtin = Gtin.Normalize(barcode);
        if (quantity is < 1 or > 100)
            throw new RuleException("Demo kutu adedi 1–100 arasında olmalı.");

        using var connection = Database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        using var product = connection.Command("SELECT 1 FROM products WHERE gtin=$p0;", transaction, gtin);
        if (product.ExecuteScalar() is null)
            throw new RuleException("Ürün kartı bulunamadı.");
        if (connection.Execute("""
            INSERT INTO prescription_lines (reference,gtin,quantity)
            SELECT reference,$p1,$p2 FROM prescriptions WHERE reference=$p0 AND state='Taslak'
            ON CONFLICT(reference,gtin) DO UPDATE SET quantity=excluded.quantity;
            """, transaction, reference, gtin, quantity) == 0)
            throw new RuleException("Satır eklemek için açık taslak gerekli.");
        transaction.Commit();
    }

    public void RemoveLine(string? input, string? barcode)
    {
        var reference = DemoReference(input);
        var gtin = Gtin.Normalize(barcode);
        using var connection = Database.Open();
        using var stateCmd = connection.Command(
            "SELECT state FROM prescriptions WHERE reference=$p0;", null, reference);
        var state = stateCmd.ExecuteScalar() as string
            ?? throw new RuleException("Reçete bulunamadı.");
        if (state != "Taslak")
            throw new RuleException("Yalnızca taslak durumundaki reçeteden ilaç satırı silinebilir.");

        if (connection.Execute(
            "DELETE FROM prescription_lines WHERE reference=$p0 AND gtin=$p1;", null, reference, gtin) == 0)
            throw new RuleException("Silinecek reçete satırı bulunamadı.");
    }

    public void Delete(string? code)
    {
        var reference = DemoReference(code);
        using var connection = Database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        using var stateCmd = connection.Command(
            "SELECT state FROM prescriptions WHERE reference=$p0;", transaction, reference);
        var state = stateCmd.ExecuteScalar() as string
            ?? throw new RuleException("Silinecek reçete taslağı bulunamadı.");
        if (state != "Taslak")
            throw new RuleException("Yalnızca taslak durumundaki reçete silinebilir; incelenen reçeteler için İptal kullanın.");

        connection.Execute("DELETE FROM prescription_lines WHERE reference=$p0;", transaction, reference);
        connection.Execute("DELETE FROM prescriptions WHERE reference=$p0 AND state='Taslak';", transaction, reference);
        transaction.Commit();
    }

    public void Transition(string? input, string state)
    {
        var reference = DemoReference(input);
        var condition = state switch
        {
            "İncelendi" => "state='Taslak' AND EXISTS (SELECT 1 FROM prescription_lines WHERE reference=$p0)",
            "Kapalı" => "state='İncelendi'",
            "İptal" => "state IN ('Taslak','İncelendi')",
            _ => throw new RuleException("Reçete durumu geçersiz.")
        };
        using var connection = Database.Open();
        if (connection.Execute($"UPDATE prescriptions SET state=$p1 WHERE reference=$p0 AND {condition};",
            null, reference, state) == 0)
            throw new RuleException("Bu reçete için geçiş yapılamadı.");
    }

    public IReadOnlyList<Prescription> History()
    {
        using var connection = Database.Open();
        return connection.List("""
            SELECT p.reference,p.channel,p.state,COUNT(l.gtin),p.day
            FROM prescriptions p LEFT JOIN prescription_lines l ON l.reference=p.reference
            GROUP BY p.reference ORDER BY p.day DESC,p.reference;
            """, row => new Prescription(row.GetString(0), row.GetString(1), row.GetString(2), row.GetInt32(3),
                Validate.ReadDate(row.GetString(4))));
    }

    public IReadOnlyList<PrescriptionLine> Lines(string? input)
    {
        using var connection = Database.Open();
        return connection.List("""
            SELECT l.reference,l.gtin,p.name,l.quantity FROM prescription_lines l
            JOIN products p ON p.gtin=l.gtin WHERE l.reference=$p0 ORDER BY p.name;
            """, row => new PrescriptionLine(row.GetString(0), row.GetString(1), row.GetString(2), row.GetInt32(3)),
            DemoReference(input));
    }

    public IReadOnlyList<PrescriptionLineDetail> EvaluateLines(string? input)
    {
        var reference = DemoReference(input);
        var today = Validate.Date(Database.Today);
        using var connection = Database.Open();
        return connection.List("""
            SELECT l.reference,l.gtin,p.name,l.quantity,p.price,
                COALESCE((SELECT SUM(s.quantity) FROM stock s
                          WHERE s.gtin=l.gtin AND s.status='Raf'
                            AND (s.expiry IS NULL OR s.expiry >= $p1)), 0)
            FROM prescription_lines l
            JOIN products p ON p.gtin=l.gtin
            WHERE l.reference=$p0
            ORDER BY p.name;
            """, row =>
        {
            var qty = row.GetInt32(3);
            var unitPrice = row.GetInt64(4) / 100m;
            var available = row.GetInt64(5);
            var readiness = available >= qty
                ? "Raf Stoğu Yeterli"
                : $"Eksik Stok ({qty - available} adet açık)";
            return new PrescriptionLineDetail(
                row.GetString(0),
                row.GetString(1),
                row.GetString(2),
                qty,
                available,
                qty * unitPrice,
                readiness);
        }, reference, today);
    }

    public string BuildPharmacistReviewNote(string? input)
    {
        var details = EvaluateLines(input);
        if (details.Count == 0)
            return "Reçetede henüz ilaç satırı yok.";

        var shortages = details.Count(line => line.AvailableOnShelf < line.Quantity);
        var totalAmount = details.Sum(line => line.LineTotal);
        var polypharmacy = details.Count >= 3 || details.Sum(line => line.Quantity) >= 5
            ? "Polifarmasi (çoklu ilaç) uyarısı: Hastaya doz/saklama bilgilendirmesi yapın."
            : "Standart reçete kalemi.";

        return shortages > 0
            ? $"Toplam: {totalAmount:N2} TL | {shortages} kalemde raf stoğu yetersiz! | {polypharmacy}"
            : $"Toplam: {totalAmount:N2} TL | Tüm kalemler rafta hazır. | {polypharmacy}";
    }

    private static string DemoReference(string? input)
    {
        var value = Validate.Reference(input, "Sentetik reçete referansı").ToUpperInvariant();
        if (!value.StartsWith("DEMO-", StringComparison.Ordinal) || value.Length <= 5)
            throw new RuleException("Sentetik reçete referansı DEMO- ile başlamalı.");
        return value;
    }
}
