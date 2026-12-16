using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using RouteUa.Application.Interfaces;
using RouteUa.Domain.Entities;

namespace RouteUa.Infrastructure.Integrations;

// Telegram Bot API (https://api.telegram.org/bot<токен>/<метод>). Токен — TELEGRAM_BOT_TOKEN з .env (від @BotFather).
// Без токена IsConfigured = false і запитів немає. Таймаут — при реєстрації HttpClient (більший за long polling 25 с).
public class TelegramBotClient(HttpClient httpClient, IConfiguration configuration, ILogger<TelegramBotClient> logger) : ITelegramBot
{
    public const int LongPollSeconds = 25;
    public const string DemoUsername = "RouteUaDemoBot";

    private static string? _username;   // ім'я бота не змінюється — питаємо getMe один раз

    private string? Token => string.IsNullOrWhiteSpace(configuration["TELEGRAM_BOT_TOKEN"]) ? null : configuration["TELEGRAM_BOT_TOKEN"]!.Trim();

    public bool IsConfigured => Token != null;

    public async Task<string> GetUsername(CancellationToken cancellationToken)
    {
        var configured = configuration["TELEGRAM_BOT_USERNAME"]?.Trim().TrimStart('@');
        if (!string.IsNullOrEmpty(configured)) return configured;
        if (Token == null) return DemoUsername;
        if (_username != null) return _username;

        var me = await Call<BotUser>("getMe", null, cancellationToken);
        return _username = me?.Username ?? DemoUsername;
    }

    public async Task<List<TelegramBotMessage>> GetUpdates(long offset, CancellationToken cancellationToken)
    {
        if (Token == null) return [];
        var updates = await Call<List<Update>>("getUpdates",
            new { offset, timeout = LongPollSeconds, allowed_updates = new[] { "message" } }, cancellationToken) ?? [];
        // Оновлення без тексту (фото, стікер) теж треба «прочитати» — інакше Telegram надсилатиме їх знову.
        return updates.Select(u => new TelegramBotMessage(u.UpdateId, u.Message?.Chat.Id ?? 0, u.Message?.Text ?? ""))
            .ToList();
    }

    public async Task<bool> SendMessage(long chatId, string text, CancellationToken cancellationToken)
    {
        if (Token == null || chatId == 0) return false;
        try
        {
            await Call<JsonElement>("sendMessage", new { chat_id = chatId, text, link_preview_options = new { is_disabled = true } }, cancellationToken);
            return true;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or JsonException
                                          && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Telegram: не вдалося надіслати повідомлення в чат {ChatId}: {Error}", chatId, exception.Message);
            return false;
        }
    }

    // POST /bot<токен>/<метод> з JSON; відповідь Telegram — { ok, result, description }.
    // Скісна риска на початку обов'язкова: токен містить «:», і без неї «bot123:...» сприймається як схема URI (як «http:»).
    private async Task<T?> Call<T>(string method, object? body, CancellationToken cancellationToken)
    {
        using var response = await httpClient.PostAsJsonAsync($"/bot{Token}/{method}", body ?? new { }, cancellationToken);
        var answer = await response.Content.ReadFromJsonAsync<BotResponse<T>>(cancellationToken);
        if (answer is not { Ok: true })
            throw new HttpRequestException($"Telegram {method}: {answer?.Description ?? ((int)response.StatusCode).ToString()}");
        return answer.Result;
    }

    private record BotResponse<T>(
        [property: JsonPropertyName("ok")] bool Ok,
        [property: JsonPropertyName("result")] T? Result,
        [property: JsonPropertyName("description")] string? Description);

    private record BotUser([property: JsonPropertyName("username")] string? Username);

    private record Update(
        [property: JsonPropertyName("update_id")] long UpdateId,
        [property: JsonPropertyName("message")] Message? Message);

    private record Message(
        [property: JsonPropertyName("chat")] Chat Chat,
        [property: JsonPropertyName("text")] string? Text);

    private record Chat([property: JsonPropertyName("id")] long Id);
}

// Сповіщення через Telegram-бота: лише клієнтам, які прив'язали чат (Customers.TelegramChatId).
public class TelegramNotificationSender(ITelegramBot bot) : INotificationSender
{
    public string Channel => "Telegram";

    public bool CanSend(Customer customer) => customer.TelegramChatId != null;

    public Task<bool> Send(Customer customer, string text, CancellationToken cancellationToken) =>
        bot.SendMessage(customer.TelegramChatId ?? 0, text, cancellationToken);
}

// Демо-режим (немає TELEGRAM_BOT_TOKEN): нічого не надсилаємо, лише пишемо в лог і журнал сповіщень — для будь-якого клієнта.
public class DemoNotificationSender(ILogger<DemoNotificationSender> logger) : INotificationSender
{
    public string Channel => "Demo";

    public bool CanSend(Customer customer) => true;

    public Task<bool> Send(Customer customer, string text, CancellationToken cancellationToken)
    {
        logger.LogInformation("Сповіщення (демо) для {Customer}: {Text}", customer.FullName, text);
        return Task.FromResult(true);
    }
}
