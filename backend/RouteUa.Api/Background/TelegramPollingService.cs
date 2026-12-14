using RouteUa.Application.Exceptions;
using RouteUa.Application.Services.RoadEvents;

namespace RouteUa.Api.Background;

// Фонове читання Telegram-каналів раз на TELEGRAM_POLL_MINUTES хвилин (з .env, за замовчуванням 5).
// Кожен запуск — окремий scope (свій DbContext). Помилки лише логуються: API має працювати й без Telegram.
public class TelegramPollingService(IServiceScopeFactory scopeFactory, IConfiguration configuration, ILogger<TelegramPollingService> logger)
    : BackgroundService
{
    public const int DefaultPollMinutes = 5;
    private static readonly TimeSpan StartDelay = TimeSpan.FromSeconds(30);   // дати API спокійно стартувати

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var minutes = int.TryParse(configuration["TELEGRAM_POLL_MINUTES"], out var value) && value > 0 ? value : DefaultPollMinutes;
        logger.LogInformation("Читання Telegram-каналів: раз на {Minutes} хв", minutes);
        try
        {
            await Task.Delay(StartDelay, stoppingToken);
            using var timer = new PeriodicTimer(TimeSpan.FromMinutes(minutes));
            do
            {
                await PollOnce(stoppingToken);
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // зупинка застосунку
        }
    }

    private async Task PollOnce(CancellationToken stoppingToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var poll = await scope.ServiceProvider.GetRequiredService<TelegramIngestService>().PollAll(stoppingToken);
            // Відмова — саме зараз канали читає кнопка «Оновити зараз»: пропускаємо цей запуск.
            if (poll.Value is not { } result) return;
            if (result.NewPosts > 0 || result.Errors.Count > 0)
                logger.LogInformation("Telegram: нових постів {Posts}, подій {Events}, дублів {Duplicates}, відсіяно {Skipped}, помилок ШІ {Failed}; {Errors}",
                    result.NewPosts, result.EventsCreated, result.Duplicates, result.Skipped, result.Failed, string.Join("; ", result.Errors));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Фонове читання Telegram не вдалося");
        }
    }
}
