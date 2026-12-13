using RouteUa.Application.Services;
using RouteUa.Application.Services.RecurringOrders;

namespace RouteUa.Api.Background;

// Щоранку створює замовлення на сьогодні з регулярних замовлень усіх бізнесів (Source = Recurring).
// Перевіряє раз на 30 хв: з RECURRING_ORDERS_HOUR (за замовчуванням 6:00 за Києвом) — генерує.
// Дублів не буде: генератор пропускає шаблони, з яких на цю дату замовлення вже є, тож повторні запуски безпечні
// (і якщо API запустили о 10:00 — замовлення на сьогодні все одно з'являться).
public class RecurringOrdersService(IServiceScopeFactory scopeFactory, IConfiguration configuration, ILogger<RecurringOrdersService> logger)
    : BackgroundService
{
    public const int DefaultHour = 6;
    private static readonly TimeSpan CheckEvery = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan StartDelay = TimeSpan.FromSeconds(20);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var hour = int.TryParse(configuration["RECURRING_ORDERS_HOUR"], out var value) && value is >= 0 and <= 23 ? value : DefaultHour;
        try
        {
            await Task.Delay(StartDelay, stoppingToken);
            using var timer = new PeriodicTimer(CheckEvery);
            do
            {
                if (KyivClock.Now.Hour >= hour)
                    await GenerateToday(stoppingToken);
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // зупинка застосунку
        }
    }

    private async Task GenerateToday(CancellationToken stoppingToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var result = await scope.ServiceProvider.GetRequiredService<RecurringOrderGenerator>()
                .Generate(KyivClock.Today, businessId: null, userId: null, stoppingToken);
            if (result.Created > 0)
                logger.LogInformation("Регулярні замовлення: створено {Created} на {Date:dd.MM.yyyy}", result.Created, result.Date);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Не вдалося створити регулярні замовлення");
        }
    }
}
