using System.Security.Cryptography;

namespace RouteUa.Domain.Rules;

// Випадкові коди, які не можна вгадати: токен сторінки клієнта /t/{токен} і код прив'язки до Telegram-бота.
public static class RandomCodes
{
    // 32 шістнадцяткові символи (128 біт) — як DEFAULT для Orders.TrackingToken у schema.sql.
    public static string TrackingToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();

    // 16 символів — вміщується в параметр start посилання t.me/<бот>?start=<код> (до 64 символів).
    public static string TelegramLinkCode() => Convert.ToHexString(RandomNumberGenerator.GetBytes(8)).ToLowerInvariant();
}
