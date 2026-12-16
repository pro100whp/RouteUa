namespace RouteUa.Domain.Rules;

// Щоб «067 123 45 67» і «+38 (067) 123-45-67» були одним клієнтом (телефон унікальний у межах бізнесу).
public static class PhoneNormalizer
{
    public static string? Normalize(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) return null;

        var digits = new string(phone.Where(char.IsDigit).ToArray());
        if (digits.Length == 10 && digits.StartsWith('0')) digits = "38" + digits;
        if (digits.Length == 11 && digits.StartsWith("80")) digits = "3" + digits;

        return digits.Length == 12 && digits.StartsWith("380") ? "+" + digits : null;
    }
}
