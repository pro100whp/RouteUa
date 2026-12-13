namespace RouteUa.Application.Dtos.Notifications;

// Посилання на бота для картки клієнта. QrDataUrl — PNG у форматі data:image/png;base64,…
// BotConfigured = false — демо-режим (немає TELEGRAM_BOT_TOKEN): сповіщення лише пишуться в журнал.
public record TelegramLinkDto(string Url, string QrDataUrl, bool IsLinked, bool BotConfigured);

// Журнал сповіщень за день: канал, скільки зупинок відправлених планів дня сповіщено, скільки клієнтів прив'язано до бота.
public record NotificationLogDto(
    DateOnly Date,
    string Channel,
    bool BotConfigured,
    int StopsTotal,
    int StopsNotified,
    int LinkedCustomers,
    List<NotificationLogRowDto> Rows);

public record NotificationLogRowDto(int Id, DateTime SentAt, int OrderId, DateOnly DeliveryDate, string CustomerName, string Channel, string Text);
