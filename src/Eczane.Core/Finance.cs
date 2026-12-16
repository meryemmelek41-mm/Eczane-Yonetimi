using Microsoft.Data.Sqlite;

namespace Eczane.Core;

public sealed record CashSummary(decimal CashSales, decimal CardSales, decimal CashReturns, decimal CardReturns,
    decimal CashExpenses)
{
    public decimal NetCash => CashSales - CashReturns - CashExpenses;
    public decimal NetCard => CardSales - CardReturns;
    public decimal TotalNetRevenue => (CashSales - CashReturns) + (CardSales - CardReturns);
}

public sealed record Expense(string Reference, string Category, decimal Amount, DateOnly Day);

public sealed record CashCount(string Reference, DateOnly Day, decimal Opening, decimal Expected,
    decimal Counted)
{
    public decimal Difference => Counted - Expected;
    public string Status => Difference switch
    {
        0m => "Tam Mutabakat",
        < 0m => "Kasa Açığı!",
        _ => "Kasa Fazlası"
    };
}

public class Finance(Database database) : ModuleServiceBase(database), ICodeDeletable
{
    public override string ModuleTitle => "Kasa ve Giderler";

    public override int CountRecords() => Counts(Database.Today).Count + Expenses(Database.Today).Count;

    public override string BuildSummary()
    {
        var todaySummary = Summary(Database.Today);
        return $"{ModuleTitle}: Bugün net nakit {todaySummary.NetCash:N2} TL, net kart {todaySummary.NetCard:N2} TL";
    }

    public const string Schema = """
        CREATE TABLE IF NOT EXISTS expenses (
            reference TEXT PRIMARY KEY,
            category TEXT NOT NULL,
            amount INTEGER NOT NULL CHECK(amount > 0),
            day TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS cash_counts (
            reference TEXT PRIMARY KEY,
            day TEXT NOT NULL,
            opening INTEGER NOT NULL,
            expected INTEGER NOT NULL,
            counted INTEGER NOT NULL
        );
        """;

    public CashSummary Summary(DateOnly date)
    {
        using var connection = Database.Open();
        return Summary(connection, null, date);
    }

    private static CashSummary Summary(SqliteConnection connection, SqliteTransaction? transaction, DateOnly date)
    {
        using var command = connection.Command("""
            SELECT
                COALESCE((SELECT SUM(total) FROM sales WHERE day=$p0 AND payment='Nakit'),0),
                COALESCE((SELECT SUM(total) FROM sales WHERE day=$p0 AND payment='Kart'),0),
                COALESCE((SELECT SUM(total) FROM sales WHERE void_day=$p0 AND payment='Nakit'),0),
                COALESCE((SELECT SUM(total) FROM sales WHERE void_day=$p0 AND payment='Kart'),0),
                COALESCE((SELECT SUM(amount) FROM expenses WHERE day=$p0),0);
            """, transaction, Validate.Date(date));
        using var row = command.ExecuteReader();
        row.Read();
        return new CashSummary(row.GetInt64(0) / 100m, row.GetInt64(1) / 100m, row.GetInt64(2) / 100m,
            row.GetInt64(3) / 100m, row.GetInt64(4) / 100m);
    }

    public void RecordExpense(string? reference, string? category, decimal amount)
    {
        var kuruş = Money.Kuruş(amount);
        if (kuruş == 0)
            throw new RuleException("Gider tutarı sıfırdan büyük olmalı.");
        using var connection = Database.Open();
        if (connection.Execute("""
            INSERT INTO expenses VALUES ($p0,$p1,$p2,$p3) ON CONFLICT(reference) DO NOTHING;
            """, null, Validate.Reference(reference, "Gider referansı"), Validate.Text(category, 80, "Gider türü"),
            kuruş, Validate.Date(Database.Today)) == 0)
            throw new RuleException("Gider referansı daha önce kullanıldı.");
    }

    public void Delete(string? code)
    {
        var reference = Validate.Reference(code, "Gider referansı");
        using var connection = Database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        using var dayQuery = connection.Command("SELECT day FROM expenses WHERE reference=$p0;", transaction, reference);
        var expenseDay = dayQuery.ExecuteScalar() as string
            ?? throw new RuleException("Silinecek gider kaydı bulunamadı.");

        using var closedQuery = connection.Command(
            "SELECT 1 FROM cash_counts WHERE day=$p0 LIMIT 1;", transaction, expenseDay);
        if (closedQuery.ExecuteScalar() is not null)
            throw new RuleException("Kasa sayımı yapılmış güne ait gider kaydı silinemez.");

        connection.Execute("DELETE FROM expenses WHERE reference=$p0;", transaction, reference);
        transaction.Commit();
    }

    public void Reconcile(string? reference, DateOnly day, decimal opening, decimal counted)
    {
        if (day > Database.Today)
            throw new RuleException("Gelecekteki tarih için kasa sayımı yapılamaz.");
        var openAmount = Money.Kuruş(opening);
        var countedAmount = Money.Kuruş(counted);
        using var connection = Database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        var expected = opening + Summary(connection, transaction, day).NetCash;
        if (connection.Execute("""
            INSERT INTO cash_counts VALUES ($p0,$p1,$p2,$p3,$p4) ON CONFLICT(reference) DO NOTHING;
            """, transaction, Validate.Reference(reference, "Kasa sayım referansı"), Validate.Date(day),
            openAmount, (long)(expected * 100), countedAmount) == 0)
            throw new RuleException("Kasa sayım referansı daha önce kullanıldı.");
        transaction.Commit();
    }

    public IReadOnlyList<Expense> Expenses(DateOnly date)
    {
        using var connection = Database.Open();
        return connection.List("SELECT reference,category,amount,day FROM expenses WHERE day=$p0 ORDER BY rowid DESC;",
            row => new Expense(row.GetString(0), row.GetString(1), row.GetInt64(2) / 100m,
                Validate.ReadDate(row.GetString(3))), Validate.Date(date));
    }

    public IReadOnlyList<CashCount> Counts(DateOnly date)
    {
        using var connection = Database.Open();
        return connection.List("SELECT reference,day,opening,expected,counted FROM cash_counts WHERE day=$p0 ORDER BY rowid DESC;",
            row => new CashCount(row.GetString(0), Validate.ReadDate(row.GetString(1)), row.GetInt64(2) / 100m,
                row.GetInt64(3) / 100m, row.GetInt64(4) / 100m), Validate.Date(date));
    }
}
