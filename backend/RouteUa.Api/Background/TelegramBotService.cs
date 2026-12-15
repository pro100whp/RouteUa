using RouteUa.Application.Interfaces;
using RouteUa.Application.Services.Notifications;

namespace RouteUa.Api.Background;

// Слухає повідомлення Telegram-боту (long polling getUpdates): «/start <код>» прив'язує клієнта, «/stop» — відписує.
// Працює лише з TELEGRAM_BOT_TOKEN у .env. Webhook не потрібен — підходить і для localhost.
// Під час старту, якщо задано DEMO_TELEGRAM_CHAT_ID, прив'язує до цього чату демо-клієнта «Артем (демо)».
public class TelegramBotService(IServiceScopeFactory scopeFactory, IConfiguration configuration, ILogger<TelegramBotService> logger) : BackgroundService
{
    private static readonly TimeSpan ErrorPause = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await LinkDemoChat(stoppingToken);

        using (var scope = scopeFactory.CreateScope())
        {
            if (!scope.ServiceProvider.GetRequiredService<ITelegramBot>().IsConfigured)
            {
                logger.LogInformation("Telegram-бот сповіщень вимкнено: немає TELEGRAM_BOT_TOKEN (демо-режим, сповіщення лише в журналі)");
                return;
            }
        }

        long offset = 0;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                offset = await scope.ServiceProvider.GetRequiredService<TelegramBotUpdateHandler>().HandleUpdates(offset, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogWarning("Telegram-бот: {Error}. Повтор через {Seconds} с", exception.Message, ErrorPause.TotalSeconds);
                try { await Task.Delay(ErrorPause, stoppingToken); } catch (OperationCanceledException) { break; }
            }
        }
    }

    // DEMO_TELEGRAM_CHAT_ID з .env → Customers.TelegramChatId демо-клієнта. Помилка (наприклад, БД ще не готова) не зупиняє бота.
    private async Task LinkDemoChat(CancellationToken stoppingToken)
    {
        var value = configuration["DEMO_TELEGRAM_CHAT_ID"];
        if (string.IsNullOrWhiteSpace(value)) return;
        if (!long.TryParse(value.Trim(), out var chatId))
        {
            logger.LogWarning("DEMO_TELEGRAM_CHAT_ID має бути числом (chat id з відповіді бота на /start)");
            return;
        }

        try
        {
            using var scope = scopeFactory.CreateScope();
            var linked = await scope.ServiceProvider.GetRequiredService<DemoTelegramChat>().Link(chatId, stoppingToken);
            if (linked)
                logger.LogInformation("Демо-клієнта «Артем (демо)» прив'язано до чату з DEMO_TELEGRAM_CHAT_ID");
            else
                logger.LogWarning("Демо-клієнта з кодом {Code} немає в БД — перестворіть БД (database/reset-db.ps1)", DemoTelegramChat.LinkCode);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning("Не вдалося прив'язати демо-клієнта до Telegram: {Error}", exception.Message);
        }
    }
}
