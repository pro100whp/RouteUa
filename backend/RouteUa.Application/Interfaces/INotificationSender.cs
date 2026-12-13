using RouteUa.Domain.Entities;

namespace RouteUa.Application.Interfaces;

// Канал сповіщень клієнтам. Зараз — Telegram-бот (або Demo, якщо токена немає);
// SMS чи Viber згодом — ще одна реалізація цього інтерфейсу, решта коду не зміниться.
public interface INotificationSender
{
    // Назва каналу для журналу й історії: «сповіщено: Telegram».
    string Channel { get; }

    // Чи можна написати цьому клієнту (для Telegram — клієнт має бути прив'язаний до бота).
    bool CanSend(Customer customer);

    // Надіслати текст. false — не вдалося (мережа, клієнт заблокував бота); виняток не кидає.
    Task<bool> Send(Customer customer, string text, CancellationToken cancellationToken);
}

// Telegram-бот бізнесу: ім'я для посилань t.me/<бот>?start=<код>, вхідні повідомлення і відповідь клієнту.
public interface ITelegramBot
{
    // false — у .env немає TELEGRAM_BOT_TOKEN (демо-режим: повідомлення лише пишуться в журнал).
    bool IsConfigured { get; }

    // Ім'я бота без «@» (у демо-режимі — TELEGRAM_BOT_USERNAME або умовне ім'я).
    Task<string> GetUsername(CancellationToken cancellationToken);

    // Нові повідомлення боту (long polling). offset — номер першого ще не обробленого оновлення.
    Task<List<TelegramBotMessage>> GetUpdates(long offset, CancellationToken cancellationToken);

    Task<bool> SendMessage(long chatId, string text, CancellationToken cancellationToken);
}

// Повідомлення, яке клієнт написав боту (наприклад, «/start a1b2c3…» після переходу за посиланням).
public record TelegramBotMessage(long UpdateId, long ChatId, string Text);

// QR-код (PNG) — для посилання на бота в картці клієнта.
public interface IQrCodeGenerator
{
    byte[] Png(string text);
}
