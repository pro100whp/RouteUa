using RouteUa.Application.Services;
using RouteUa.Application.Services.Outages;

namespace RouteUa.Api.Background;

// Сам оновлює графіки світла для будинків із замовлень на сьогодні й завтра: о 05:30 і далі кожні 3 год (08:30, 11:30, …),
// а також одразу після запуску API. Свіжі адреси (до 3 год) сервіс пропускає, тож зайвих запитів до YASNO немає.
public class OutageRefreshService(IServiceScopeFactory scopeFactory, ILogger<OutageRefreshService> logger) : BackgroundService
{
    private static readonly TimeSpan StartDelay = TimeSpan.FromSeconds(40);   // спершу — регулярні замовлення (їхні адреси теж потрібні)
    private static readonly TimeSpan Every = TimeSpan.FromHours(3);
    private static readonly TimeSpan FirstRun = new(5, 30, 0);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(StartDelay, stoppingToken);
            while (true)
            {
                await Refresh(KyivClock.Today, stoppingToken);
                await Refresh(KyivClock.Today.AddDays(1), stoppingToken);
                await Task.Delay(UntilNextRun(KyivClock.Now.TimeOfDay), stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
            // зупинка застосунку
        }
    }

    // Скільки чекати до наступного запуску за сіткою 05:30 + 3 год (02:30 — теж у сітці).
    public static TimeSpan UntilNextRun(TimeSpan timeOfDay)
    {
        var sinceRun = TimeSpan.FromTicks((timeOfDay - FirstRun + TimeSpan.FromDays(1)).Ticks % Every.Ticks);
        return Every - sinceRun;
    }

    private async Task Refresh(DateOnly date, CancellationToken stoppingToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var result = await scope.ServiceProvider.GetRequiredService<OutageScheduleService>().RefreshAllBusinesses(date, stoppingToken);
            if (result.Updated + result.NotUpdated > 0)
                logger.LogInformation("Графіки світла на {Date:dd.MM}: оновлено {Updated}, не оновлено {NotUpdated}; {Messages}",
                    date, result.Updated, result.NotUpdated, string.Join("; ", result.Messages));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Не вдалося оновити графіки світла");
        }
    }
}
