namespace Eczane.Core;

public sealed record Product(string Gtin, string Name, string Form, int Minimum, decimal Price, bool Serialised);

public sealed class Catalog(Database database)
{
    public const string Schema = """
        CREATE TABLE IF NOT EXISTS products (
            gtin TEXT PRIMARY KEY,
            name TEXT NOT NULL,
            form TEXT NOT NULL,
            minimum INTEGER NOT NULL CHECK(minimum >= 0),
            price INTEGER NOT NULL CHECK(price >= 0),
            serialised INTEGER NOT NULL CHECK(serialised IN (0, 1))
        );
        """;

    public IReadOnlyList<Product> Products()
    {
        using var connection = database.Open();
        return connection.List("SELECT gtin, name, form, minimum, price, serialised FROM products ORDER BY name;",
            row => new Product(row.GetString(0), row.GetString(1), row.GetString(2), row.GetInt32(3),
                row.GetInt64(4) / 100m, row.GetBoolean(5)));
    }

    public void Save(string? barcode, string? name, string? form, int minimum, decimal price, bool serialised)
    {
        var gtin = Gtin.Normalize(barcode);
        if (minimum is < 0 or > 100_000)
            throw new RuleException("Asgari stok 0 ile 100.000 arasında olmalı.");

        using var connection = database.Open();
        var affected = connection.Execute("""
            INSERT INTO products VALUES ($p0, $p1, $p2, $p3, $p4, $p5)
            ON CONFLICT(gtin) DO UPDATE SET name=excluded.name, form=excluded.form,
                minimum=excluded.minimum, price=excluded.price
            WHERE products.serialised=excluded.serialised;
            """, null, gtin, Validate.Text(name, 120, "Ürün adı"), Validate.Text(form, 80, "Form veya kategori"),
            minimum, Money.Kuruş(price), serialised ? 1 : 0);
        if (affected == 0)
            throw new RuleException("Bir ürün kaydedildikten sonra takip türü değiştirilemez.");
    }
}
