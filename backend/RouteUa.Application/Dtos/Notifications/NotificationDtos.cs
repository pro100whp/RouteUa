namespace RouteUa.Application.Dtos.Notifications;

public record TelegramLinkDto(string Url, string QrDataUrl, bool IsLinked, bool BotConfigured);

public record NotificationLogDto(
    DateOnly Date,
    string Channel,
    bool BotConfigured,
    int StopsTotal,
    int StopsNotified,
    int LinkedCustomers,
    List<NotificationLogRowDto> Rows);

public record NotificationLogRowDto(int Id, DateTime SentAt, int OrderId, DateOnly DeliveryDate, string CustomerName, string Channel, string Text);
