namespace RouteUa.Domain.Rules;

// Приводить український номер телефону до вигляду +380XXXXXXXXX.
// Потрібно, щоб «067 123 45 67», «0671234567» і «+38 (067) 123-45-67» були одним клієнтом
// (телефон унікальний у межах бізнесу).
public static class PhoneNormalizer
{
    // Повертає номер у форматі +380XXXXXXXXX або null, якщо це не схоже на український номер.
    public static string? Normalize(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) return null;

        var digits = new string(phone.Where(char.IsDigit).ToArray());
        if (digits.Length == 10 && digits.StartsWith('0')) digits = "38" + digits;  // 0671234567
        if (digits.Length == 11 && digits.StartsWith("80")) digits = "3" + digits;   // 80671234567

        return digits.Length == 12 && digits.StartsWith("380") ? "+" + digits : null;
    }
}
