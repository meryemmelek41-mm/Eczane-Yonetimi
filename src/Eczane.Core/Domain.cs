using System.Globalization;

namespace Eczane.Core;

public sealed class RuleException(string message) : Exception(message);

internal static class Validate
{
    public static string Text(string? value, int max, string label)
    {
        value = value?.Trim();
        if (string.IsNullOrEmpty(value) || value.Length > max || value.Any(char.IsControl))
            throw new RuleException($"{label} alanı 1–{max} karakter olmalı.");
        return value;
    }

    public static string Reference(string? value, string label)
    {
        var reference = Text(value, 40, label);
        if (!reference.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '/'))
            throw new RuleException($"{label} alanında yalnızca harf, rakam, tire, alt çizgi ve eğik çizgi kullan.");
        return reference;
    }

    public static string Date(DateOnly value) => value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static DateOnly ReadDate(string value) => DateOnly.ParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}

public static class Gtin
{
    public static string Normalize(string? input)
    {
        var value = input?.Trim() ?? "";
        if (value.Length is not (8 or 12 or 13 or 14) || !value.All(char.IsAsciiDigit))
            throw new RuleException("GTIN 8, 12, 13 veya 14 rakam içermeli.");

        var digits = value.PadLeft(14, '0');
        var sum = 0;
        for (var index = 0; index < 13; index++)
            sum += (digits[index] - '0') * (index % 2 == 0 ? 3 : 1);

        if ((10 - sum % 10) % 10 != digits[13] - '0' || digits.All(character => character == '0'))
            throw new RuleException("GTIN kontrol basamağı geçersiz.");
        return digits;
    }
}

public static class Money
{
    public static long Kuruş(decimal amount)
    {
        if (amount < 0 || amount > 100_000_000m || decimal.Round(amount, 2) != amount)
            throw new RuleException("Tutar 0–100.000.000 TL aralığında ve en fazla iki ondalık basamaklı olmalı.");
        return (long)(amount * 100);
    }
}
