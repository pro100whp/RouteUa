using RouteUa.Domain.Entities;

namespace RouteUa.Application.Interfaces;

public interface INotificationSender
{
    string Channel { get; }

    bool CanSend(Customer customer);

    // Надіслати текст. false — не вдалося (мережа, клієнт заблокував бота); виняток не кидає.
    Task<bool> Send(Customer customer, string text, CancellationToken cancellationToken);
}

public interface ITelegramBot
{
    bool IsConfigured { get; }

    Task<string> GetUsername(CancellationToken cancellationToken);

    Task<List<TelegramBotMessage>> GetUpdates(long offset, CancellationToken cancellationToken);

    Task<bool> SendMessage(long chatId, string text, CancellationToken cancellationToken);
}

public record TelegramBotMessage(long UpdateId, long ChatId, string Text);

public interface IQrCodeGenerator
{
    byte[] Png(string text);
}
