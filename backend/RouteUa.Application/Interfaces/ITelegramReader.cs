namespace RouteUa.Application.Interfaces;

// Пост з публічного Telegram-каналу. PostedAtUtc — час публікації в UTC.
public record TelegramMessage(long MessageId, string Text, DateTime PostedAtUtc, string Url);

// Читання останніх постів каналу. Реалізація — TelegramWebReader (веб-версія https://t.me/s/<канал>, без акаунта).
public interface ITelegramReader
{
    // Пости зі сторінки каналу (Telegram віддає ~20 останніх). Пости без тексту (лише фото) пропускаються.
    // Канал недоступний / немає мережі → TelegramReadException з текстом українською.
    Task<IReadOnlyList<TelegramMessage>> ReadLatest(string channelUsername, CancellationToken cancellationToken);
}

public class TelegramReadException(string message) : Exception(message);
