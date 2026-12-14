namespace Eczane.Core;

public sealed record Recall(string Gtin, string Lot, string Reference, string State);
public sealed record Temperature(string Location, decimal Measured, decimal Minimum, decimal Maximum, string State,
    DateTimeOffset Time);

public sealed record ExpiryRiskItem(long StockId, string Gtin, string Name, string? Lot, DateOnly Expiry,
    int DaysLeft, int Quantity, decimal UnitPrice, decimal AtRiskAmount, string Status,
    string RiskLevel, string SuggestedAction);

public sealed record ColdChainSummary(string Location, int TotalReadings, int BreachCount,
    decimal MaxDeviation, decimal LastMeasured, string RiskStatus);

public class Quality(Database database, Inventory inventory) : ModuleServiceBase(database)
{
    public override string ModuleTitle => "SKT ve Soğuk Zincir";

    public override int CountRecords() => ExpiryAlerts().Count + Temperatures().Count;

    public override string BuildSummary()
    {
        var risks = ExpiryRiskAnalysis();
        var totalRisk = risks.Sum(item => item.AtRiskAmount);
        var breaches = Temperatures().Count(item => item.State == "Sapma");
        return $"{ModuleTitle}: {risks.Count} yakın SKT ({totalRisk:N2} TL risk), {breaches} ısı sapması";
    }

    public const string Schema = """
        CREATE TABLE IF NOT EXISTS recalls (
            gtin TEXT NOT NULL REFERENCES products(gtin),
            lot TEXT NOT NULL,
            reference TEXT NOT NULL,
            active INTEGER NOT NULL CHECK(active IN (0,1)),
            PRIMARY KEY(gtin,lot)
        );
        CREATE TABLE IF NOT EXISTS temperatures (
            id INTEGER PRIMARY KEY,
            location TEXT NOT NULL,
            reading INTEGER NOT NULL,
            minimum INTEGER NOT NULL,
            maximum INTEGER NOT NULL,
            time TEXT NOT NULL
        );
        """;

    public void Quarantine(long stockId, string? reason, bool release)
    {
        var note = Validate.Text(reason, 100, "İşlem gerekçesi");
        using var connection = Database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        var stock = inventory.Find(connection, transaction, stockId);
        if (stock.Status != (release ? "Karantina" : "Raf") || stock.Quantity <= 0)
            throw new RuleException("Stok durumu bu işleme uygun değil.");
        if (release && stock.Expiry < Database.Today)
            throw new RuleException("SKT geçmiş ürün karantinadan rafa alınamaz.");
        if (release)
            inventory.RequireNoRecall(connection, transaction, stock.Gtin, stock.Lot);
        var state = release ? "Raf" : "Karantina";
        connection.Execute("UPDATE stock SET status=$p0 WHERE id=$p1;", transaction, state, stockId);
        inventory.Record(connection, transaction, stockId, release ? "Rafa dönüş" : "Karantina", 0, note);
        transaction.Commit();
    }

    public void SetRecall(string? barcode, string? lot, string? reference, bool active)
    {
        var gtin = Gtin.Normalize(barcode);
        var batch = Validate.Text(lot, 20, "Parti");
        var note = Validate.Reference(reference, "Geri çekme referansı");
        using var connection = Database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        using var product = connection.Command("SELECT 1 FROM products WHERE gtin=$p0;", transaction, gtin);
        if (product.ExecuteScalar() is null)
            throw new RuleException("Ürün kataloğunda bu GTIN bulunamadı.");

        if (active)
        {
            connection.Execute("""
                INSERT INTO recalls VALUES ($p0,$p1,$p2,1)
                ON CONFLICT(gtin,lot) DO UPDATE SET active=1,reference=excluded.reference;
                """, transaction, gtin, batch, note);
            using var command = connection.Command("""
                UPDATE stock SET status='Karantina' WHERE gtin=$p0 AND lot=$p1 AND status='Raf' AND quantity>0
                RETURNING id;
                """, transaction, gtin, batch);
            var affected = new List<long>();
            using (var reader = command.ExecuteReader())
                while (reader.Read())
                    affected.Add(reader.GetInt64(0));
            foreach (var id in affected)
                inventory.Record(connection, transaction, id, "Parti geri çekme", 0, note);
        }
        else if (connection.Execute("""
            UPDATE recalls SET active=0,reference=$p2 WHERE gtin=$p0 AND lot=$p1 AND active=1;
            """, transaction, gtin, batch, note) == 0)
        {
            throw new RuleException("Aktif geri çekme bulunamadı.");
        }

        transaction.Commit();
    }

    public void DeleteClosedRecall(string? barcode, string? lot)
    {
        var gtin = Gtin.Normalize(barcode);
        var batch = Validate.Text(lot, 20, "Parti");
        using var connection = Database.Open();
        using var activeCheck = connection.Command(
            "SELECT active FROM recalls WHERE gtin=$p0 AND lot=$p1;", null, gtin, batch);
        var state = activeCheck.ExecuteScalar();
        if (state is null)
            throw new RuleException("Silinecek geri çekme kaydı bulunamadı.");
        if (state is 1L)
            throw new RuleException("Aktif geri çekme kaydı silinemez; önce geri çekmeyi kapatın.");
        connection.Execute("DELETE FROM recalls WHERE gtin=$p0 AND lot=$p1 AND active=0;", null, gtin, batch);
    }

    public IReadOnlyList<Recall> Recalls()
    {
        using var connection = Database.Open();
        return connection.List("""
            SELECT gtin,lot,reference,CASE active WHEN 1 THEN 'Aktif' ELSE 'Kapalı' END FROM recalls ORDER BY gtin,lot;
            """, row => new Recall(row.GetString(0), row.GetString(1), row.GetString(2), row.GetString(3)));
    }

    public void LogTemperature(string? location, decimal reading, decimal min, decimal max)
    {
        if (min >= max)
            throw new RuleException("Alt sınır, üst sınırdan küçük olmalı.");
        using var connection = Database.Open();
        connection.Execute("""
            INSERT INTO temperatures (location,reading,minimum,maximum,time) VALUES ($p0,$p1,$p2,$p3,$p4);
            """, null, Validate.Text(location, 80, "Konum"), Tenths(reading), Tenths(min), Tenths(max),
            Database.Now.ToString("O"));
    }

    public IReadOnlyList<Temperature> Temperatures()
    {
        using var connection = Database.Open();
        return connection.List("""
            SELECT location,reading,minimum,maximum,
            CASE WHEN reading BETWEEN minimum AND maximum THEN 'Aralıkta' ELSE 'Sapma' END,time
            FROM temperatures ORDER BY id DESC;
            """, row => new Temperature(row.GetString(0), row.GetInt32(1) / 10m, row.GetInt32(2) / 10m,
                row.GetInt32(3) / 10m, row.GetString(4), DateTimeOffset.Parse(row.GetString(5))));
    }

    public IReadOnlyList<ColdChainSummary> ColdChainSummaries()
    {
        var logs = Temperatures();
        return logs
            .GroupBy(entry => entry.Location)
            .Select(group =>
            {
                var total = group.Count();
                var breaches = group.Where(entry => entry.State == "Sapma").ToList();
                var maxDev = breaches.Count == 0
                    ? 0m
                    : breaches.Max(entry => entry.Measured < entry.Minimum
                        ? entry.Minimum - entry.Measured
                        : entry.Measured - entry.Maximum);
                var lastMeasured = group.First().Measured;
                var riskStatus = breaches.Count switch
                {
                    0 => "Güvenli (İhlal Yok)",
                    1 when maxDev <= 2.0m => "Tekil Sapma (İzle)",
                    _ => "Kümülatif Soğuk Zincir Riski!"
                };
                return new ColdChainSummary(group.Key, total, breaches.Count, maxDev, lastMeasured, riskStatus);
            })
            .OrderByDescending(summary => summary.BreachCount)
            .ThenBy(summary => summary.Location)
            .ToList();
    }

    public IReadOnlyList<StockItem> ExpiryAlerts() => inventory.Items()
        .Where(item => item.Quantity > 0 && item.Expiry <= Database.Today.AddDays(60))
        .OrderBy(item => item.Expiry).ToList();

    public IReadOnlyList<ExpiryRiskItem> ExpiryRiskAnalysis()
    {
        var today = Database.Today;
        var limit = Validate.Date(today.AddDays(60));
        using var connection = Database.Open();
        var raw = connection.List("""
            SELECT s.id,s.gtin,p.name,s.lot,s.expiry,s.quantity,p.price,s.status
            FROM stock s JOIN products p ON p.gtin=s.gtin
            WHERE s.quantity > 0 AND s.expiry IS NOT NULL AND s.expiry <= $p0
            ORDER BY s.expiry,s.id;
            """, row =>
        {
            var expiry = Validate.ReadDate(row.GetString(4));
            var daysLeft = expiry.DayNumber - today.DayNumber;
            var quantity = row.GetInt32(5);
            var unitPrice = row.GetInt64(6) / 100m;
            var atRisk = unitPrice * quantity;
            var (riskLevel, action) = ClassifyExpiryRisk(daysLeft, atRisk);
            return new ExpiryRiskItem(
                row.GetInt64(0),
                row.GetString(1),
                row.GetString(2),
                row.IsDBNull(3) ? null : row.GetString(3),
                expiry,
                daysLeft,
                quantity,
                unitPrice,
                atRisk,
                row.GetString(7),
                riskLevel,
                action);
        }, limit);

        return raw
            .OrderBy(item => item.DaysLeft < 0 ? 0 : 1)
            .ThenByDescending(item => item.AtRiskAmount)
            .ThenBy(item => item.DaysLeft)
            .ToList();
    }

    public decimal TotalAtRiskAmount() => ExpiryRiskAnalysis().Sum(item => item.AtRiskAmount);

    private static (string RiskLevel, string Action) ClassifyExpiryRisk(int daysLeft, decimal atRiskAmount)
    {
        if (daysLeft < 0)
            return ("SKT Geçmiş (İmha/İade)", "Derhal karantinaya ayır, satıştan çek");
        if (daysLeft <= 15 || (daysLeft <= 30 && atRiskAmount >= 500m))
            return ("Kritik Finansal Risk", "Depo iade/takas veya acil FEFO çıkışı");
        if (daysLeft <= 30 || atRiskAmount >= 250m)
            return ("Yüksek Risk", "Ön rafa (FEFO) al / takas planla");
        return ("İzleme (60 Gün)", "FEFO sırasıyla önceliklendir");
    }

    private static int Tenths(decimal value)
    {
        if (value < -100m || value > 100m || decimal.Round(value, 1) != value)
            throw new RuleException("Sıcaklık -100 ile 100 °C arasında ve en fazla bir ondalık basamaklı olmalı.");
        return (int)(value * 10);
    }
}
