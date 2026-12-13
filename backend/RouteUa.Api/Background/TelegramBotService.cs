using RouteUa.Application.Interfaces;
using RouteUa.Application.Services.Notifications;

namespace RouteUa.Api.Background;

// Слухає повідомлення Telegram-боту (long polling getUpdates): «/start <код>» прив'язує клієнта, «/stop» — відписує.
// Працює лише з TELEGRAM_BOT_TOKEN у .env. Webhook не потрібен — підходить і для localhost.
public class TelegramBotService(IServiceScopeFactory scopeFactory, ILogger<TelegramBotService> logger) : BackgroundService
{
    private static readonly TimeSpan ErrorPause = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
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
}
