namespace Eczane.Core;

public sealed record Barcode(string Gtin, string Serial, string Lot, DateOnly Expiry)
{
    // ASCII 29 is the group separator emitted by a configured GS1 scanner.
    private const char Separator = '\u001d';

    public static Barcode Parse(string? input)
    {
        var raw = input?.Trim() ?? "";
        if (raw.StartsWith("]d2", StringComparison.Ordinal)
            || raw.StartsWith("]C1", StringComparison.Ordinal)
            || raw.StartsWith("]Q3", StringComparison.Ordinal))
            raw = raw[3..];
        raw = raw.Replace("<GS>", Separator.ToString(), StringComparison.OrdinalIgnoreCase)
            .Replace("\u001e", "", StringComparison.Ordinal)
            .Replace("\r", "", StringComparison.Ordinal)
            .Replace("\n", "", StringComparison.Ordinal);
        if (raw.Length is < 22 or > 180)
            throw new RuleException("GS1 karekodunda (01), (21), (10) ve (17) alanları gerekli.");

        var fields = new Dictionary<string, string>();
        var humanReadable = raw.StartsWith('(');
        while (raw.Length > 0)
        {
            if (raw.Length < 3 || (humanReadable && (raw.Length < 5 || raw[0] != '(' || raw[3] != ')')))
                throw InvalidBarcode();
            var ai = humanReadable ? raw.Substring(1, 2) : raw[..2];
            raw = raw[(humanReadable ? 4 : 2)..];
            var fixedLength = ai switch { "01" => 14, "17" or "11" => 6, "10" or "21" => 0, _ => -1 };
            if (fixedLength < 0)
                throw InvalidBarcode();
            var boundary = humanReadable ? raw.IndexOf('(') : raw.IndexOf(Separator);
            var length = humanReadable || fixedLength == 0
                ? (boundary < 0 ? raw.Length : boundary)
                : fixedLength;
            if (length == 0 || length > raw.Length || (fixedLength > 0 && length != fixedLength)
                || (fixedLength == 0 && length > 20)
                || !fields.TryAdd(ai, raw[..length]))
                throw InvalidBarcode();
            raw = raw[length..];
            if (!humanReadable && raw.StartsWith(Separator))
                raw = raw[1..];
        }

        if (!fields.ContainsKey("01") || !fields.ContainsKey("17") || !fields.ContainsKey("10") || !fields.ContainsKey("21")
            || !fields["17"].All(char.IsAsciiDigit)
            || !fields["10"].All(IsIdentifierCharacter) || !fields["21"].All(IsIdentifierCharacter))
            throw new RuleException("Karekod tarih, seri ve parti alanlarını kontrol et. Seri ve parti yalnızca büyük ASCII harf ve rakam içermeli.");

        var date = fields["17"];
        var year = 2000 + int.Parse(date[..2]);
        var month = int.Parse(date.Substring(2, 2));
        var day = int.Parse(date[4..]);
        if (month is < 1 or > 12 || day < 1 || day > DateTime.DaysInMonth(year, month))
            throw new RuleException("Karekodun SKT alanında gerçek bir gün kullan. Biçim YYAAGG olmalı.");

        return new Barcode(global::Eczane.Core.Gtin.Normalize(fields["01"]), fields["21"], fields["10"],
            new DateOnly(year, month, day));
    }

    public static string? TryExtractGtin(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return null;
        try
        {
            return Parse(input).Gtin;
        }
        catch (RuleException)
        {
            var digits = new string(input.Where(char.IsAsciiDigit).ToArray());
            if (digits.Length is 8 or 12 or 13 or 14)
            {
                try { return global::Eczane.Core.Gtin.Normalize(digits); }
                catch (RuleException) { return null; }
            }
            return null;
        }
    }

    private static bool IsIdentifierCharacter(char value) =>
        char.IsAsciiDigit(value) || value is >= 'A' and <= 'Z';

    private static RuleException InvalidBarcode() =>
        new("Karekod biçimi geçersiz. Değişken alanlar arasında GS ayracı veya parantezli GS1 biçimi kullan.");
}
