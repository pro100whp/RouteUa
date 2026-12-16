using RouteUa.Application.Services;
using RouteUa.Application.Services.Outages;

namespace RouteUa.Api.Background;

public class OutageRefreshService(IServiceScopeFactory scopeFactory, ILogger<OutageRefreshService> logger) : BackgroundService
{
    private static readonly TimeSpan StartDelay = TimeSpan.FromSeconds(40);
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
        }
    }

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
