namespace RouteUa.Application.Interfaces;

public record TelegramMessage(long MessageId, string Text, DateTime PostedAtUtc, string Url);

public interface ITelegramReader
{
    Task<IReadOnlyList<TelegramMessage>> ReadLatest(string channelUsername, CancellationToken cancellationToken);
}

public class TelegramReadException(string message) : Exception(message);
