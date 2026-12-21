using System.Globalization;
using System.Text;

namespace Eczane.Core;

public sealed record StockLevel(string Gtin, string Name, int Minimum, long Saleable, long Quarantined)
{
    public bool BelowMinimum => Saleable < Minimum;
    public long OrderSuggestion => Math.Max(0, Minimum - Saleable);
}

public interface IReportExporter
{
    string FormatName { get; }
    string FileExtension { get; }
    byte[] Export(IReadOnlyList<StockLevel> levels, IReadOnlyList<StockItem> fefo);
}

public sealed class CsvReportExporter : IReportExporter
{
    public string FormatName => "CSV Tablo (Excel Uyumlu)";
    public string FileExtension => ".csv";

    public byte[] Export(IReadOnlyList<StockLevel> levels, IReadOnlyList<StockItem> fefo)
    {
        var csv = new StringBuilder();
        csv.AppendLine("GTIN;Ürün;Asgari stok;Satılabilir;Karantina;Sipariş önerisi");
        foreach (var row in levels)
        {
            csv.Append(Quote(row.Gtin)).Append(';').Append(Quote(row.Name)).Append(';')
                .Append(row.Minimum.ToString(CultureInfo.InvariantCulture)).Append(';')
                .Append(row.Saleable.ToString(CultureInfo.InvariantCulture)).Append(';')
                .Append(row.Quarantined.ToString(CultureInfo.InvariantCulture)).Append(';')
                .AppendLine(row.OrderSuggestion.ToString(CultureInfo.InvariantCulture));
        }
        return [..Encoding.UTF8.GetPreamble(), ..Encoding.UTF8.GetBytes(csv.ToString())];
    }

    private static string Quote(string value)
    {
        var trimmed = value.TrimStart();
        if (trimmed.Length > 0 && "=+-@".Contains(trimmed[0]))
            value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}

public sealed class TextSummaryReportExporter : IReportExporter
{
    public string FormatName => "Yönetici Özeti Metin Raporu";
    public string FileExtension => ".txt";

    public byte[] Export(IReadOnlyList<StockLevel> levels, IReadOnlyList<StockItem> fefo)
    {
        var builder = new StringBuilder();
        builder.AppendLine("ECZANE YÖNETİMİ — STOK VE FEFO YÖNETİCİ ÖZET RAPORU");
        builder.AppendLine(new string('=', 56));
        builder.AppendLine($"Toplam Ürün Kartı       : {levels.Count}");
        builder.AppendLine($"Asgari Stok Altı Ürün   : {levels.Count(item => item.BelowMinimum)}");
        builder.AppendLine($"Karantinadaki Kutu/Adet : {levels.Sum(item => item.Quarantined)}");
        builder.AppendLine();
        builder.AppendLine("1) SİPARİŞ ÖNERİSİ OLAN KRİTİK ÜRÜNLER");
        builder.AppendLine(new string('-', 56));
        foreach (var item in levels.Where(row => row.BelowMinimum))
            builder.AppendLine($"- {item.Name} ({item.Gtin}) | Rafta: {item.Saleable} | Asgari: {item.Minimum} | Öneri: +{item.OrderSuggestion}");
        if (!levels.Any(row => row.BelowMinimum))
            builder.AppendLine("- Asgari stok altında ürün bulunmuyor.");

        builder.AppendLine();
        builder.AppendLine("2) İLK ÇIKACAK (FEFO) RAF STOKLARI");
        builder.AppendLine(new string('-', 56));
        foreach (var box in fefo.Take(15))
            builder.AppendLine($"- Stok #{box.Id} | {box.Name} | Parti: {box.Lot ?? "-"} | SKT: {box.Expiry:dd.MM.yyyy} | Adet: {box.Quantity}");

        return Encoding.UTF8.GetBytes(builder.ToString());
    }
}

public class Reports(Database database) : ModuleServiceBase(database)
{
    private readonly CsvReportExporter csvExporter = new();

    public IReadOnlyList<IReportExporter> Exporters { get; } =
        [new CsvReportExporter(), new TextSummaryReportExporter()];

    public override string ModuleTitle => "Raporlar ve FEFO";

    public override int CountRecords() => Levels().Count;

    public override string BuildSummary()
    {
        var levels = Levels();
        return $"{ModuleTitle}: {levels.Count(row => row.BelowMinimum)} kritik stok, {Fefo().Count} FEFO kutusu";
    }

    public IReadOnlyList<StockLevel> Levels()
    {
        using var connection = Database.Open();
        return connection.List("""
            SELECT p.gtin,p.name,p.minimum,
                COALESCE(SUM(CASE WHEN s.status='Raf' AND (s.expiry IS NULL OR s.expiry >= $p0)
                    THEN s.quantity ELSE 0 END),0),
                COALESCE(SUM(CASE WHEN s.status='Karantina' THEN s.quantity ELSE 0 END),0)
            FROM products p LEFT JOIN stock s ON p.gtin=s.gtin
            GROUP BY p.gtin ORDER BY p.name;
            """, row => new StockLevel(row.GetString(0), row.GetString(1), row.GetInt32(2),
                row.GetInt64(3), row.GetInt64(4)), Validate.Date(Database.Today));
    }

    public IReadOnlyList<StockItem> Fefo()
    {
        using var connection = Database.Open();
        return connection.List(Inventory.SelectStock + """
             WHERE stock.status='Raf' AND stock.quantity>0 AND stock.expiry >= $p0
             ORDER BY stock.expiry,stock.id;
            """, Inventory.ReadStock, Validate.Date(Database.Today));
    }

    public byte[] Csv() => csvExporter.Export(Levels(), Fefo());

    public byte[] ExportWith(IReportExporter exporter) => exporter.Export(Levels(), Fefo());
}
