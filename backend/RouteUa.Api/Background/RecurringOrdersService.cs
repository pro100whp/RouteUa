using RouteUa.Application.Dtos.RecurringOrders;
using RouteUa.Application.Services;
using RouteUa.Application.Services.RecurringOrders;

namespace RouteUa.Api.Background;

// Сам створює замовлення з регулярних шаблонів усіх бізнесів:
//   о 18:00 — на завтра (щоб увечері вже можна було планувати), о 06:00 (RECURRING_ORDERS_HOUR) — на сьогодні, якщо чогось ще немає;
//   одразу після запуску API — на сьогодні й завтра: надолужує те, що пропустили, поки сервер був вимкнений.
// Дублів не буде: генератор пропускає шаблони, з яких на цю дату замовлення вже є.
public class RecurringOrdersService(IServiceScopeFactory scopeFactory, IConfiguration configuration, ILogger<RecurringOrdersService> logger)
    : BackgroundService
{
    public const int DefaultHour = 6;
    public const int TomorrowHour = 18;
    private static readonly TimeSpan CheckEvery = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan StartDelay = TimeSpan.FromSeconds(20);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var hour = int.TryParse(configuration["RECURRING_ORDERS_HOUR"], out var value) && value is >= 0 and <= 23 ? value : DefaultHour;
        try
        {
            await Task.Delay(StartDelay, stoppingToken);
            await Run(async generator => await generator.GenerateTodayAndTomorrow(null, null, stoppingToken));

            var lastCheck = KyivClock.Now;
            using var timer = new PeriodicTimer(CheckEvery);
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                var now = KyivClock.Now;
                if (Passed(lastCheck, now, hour))
                    await Run(async generator => [await generator.Generate(KyivClock.Today, null, null, stoppingToken, notBefore: TimeOnly.FromDateTime(now))]);
                if (Passed(lastCheck, now, TomorrowHour))
                    await Run(async generator => [await generator.Generate(KyivClock.Today.AddDays(1), null, null, stoppingToken)]);
                lastCheck = now;
            }
        }
        catch (OperationCanceledException)
        {
            // зупинка застосунку
        }
    }

    // Чи настала ця година між двома перевірками (комп'ютер міг спати — тоді наздоганяємо після пробудження).
    private static bool Passed(DateTime last, DateTime now, int hour)
    {
        var moment = now.Date.AddHours(hour);
        if (moment > now) moment = moment.AddDays(-1);
        return last < moment;
    }

    private async Task Run(Func<RecurringOrderGenerator, Task<List<RecurringGenerateResultDto>>> generate)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            foreach (var result in await generate(scope.ServiceProvider.GetRequiredService<RecurringOrderGenerator>()))
                if (result.Created > 0)
                    logger.LogInformation("Регулярні замовлення: створено {Created} на {Date:dd.MM.yyyy}", result.Created, result.Date);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Не вдалося створити регулярні замовлення");
        }
    }
}
