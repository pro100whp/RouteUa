namespace RouteUa.Application.Services.Notifications;

// Тексти сповіщень клієнтам і розрахунок часу в них (чисті функції — легко тестувати).
public static class NotificationTexts
{
    // Запис в історії статусів: «сповіщено: Telegram — текст». За цим префіксом будується журнал сповіщень.
    public const string HistoryPrefix = "сповіщено: ";

    // Вікно для клієнта: ETA ± 30 хв, округлене до 15 хв («14:00–15:00»), але в межах вікна, яке клієнт сам замовив.
    public static (TimeOnly From, TimeOnly To) DeliveryWindow(TimeOnly eta, TimeOnly? windowFrom, TimeOnly? windowTo)
    {
        var etaMinutes = eta.ToTimeSpan().TotalMinutes;
        var from = Math.Max(0, Math.Floor((etaMinutes - 30) / 15) * 15);
        var to = Math.Min(24 * 60 - 1, Math.Ceiling((etaMinutes + 30) / 15) * 15);
        var clampedFrom = windowFrom is { } wf ? Math.Max(from, wf.ToTimeSpan().TotalMinutes) : from;
        var clampedTo = windowTo is { } wt ? Math.Min(to, wt.ToTimeSpan().TotalMinutes) : to;
        if (clampedFrom < clampedTo) (from, to) = (clampedFrom, clampedTo);   // інакше вікна не перетинаються — лишаємо ETA ± 30
        return (Time(from), Time(to));
    }

    // «Сьогодні доставка у вікні 14:00–15:00» — коли план відправлено кур'єрам.
    public static string Dispatched(string businessName, DateOnly planDate, DateOnly today, TimeOnly from, TimeOnly to, string trackingUrl)
    {
        var day = planDate == today ? "Сьогодні" : planDate == today.AddDays(1) ? "Завтра" : $"{planDate:dd.MM}";
        return $"{businessName}: {day} доставка у вікні {from:HH\\:mm}–{to:HH\\:mm}. Стежити за замовленням: {trackingUrl}";
    }

    // «Кур'єр буде через ~15 хв» — коли кур'єр завершив попередню зупинку.
    public static string Soon(string businessName, string courierName, int minutes, string trackingUrl) =>
        $"{businessName}: кур'єр {courierName} буде у вас приблизно через ~{minutes} хв. Стежити: {trackingUrl}";

    // Скільки хвилин до наступної зупинки: переїзд за планом (від кінця попередньої до прибуття), округлений до 5 хв угору,
    // але не менше 5 хв.
    public static int MinutesToNext(DateTime? previousArrival, int previousServiceMinutes, DateTime? nextArrival)
    {
        var minutes = previousArrival is { } p && nextArrival is { } n
            ? (n - p.AddMinutes(previousServiceMinutes)).TotalMinutes
            : 15;
        return (int)Math.Max(5, Math.Ceiling(minutes / 5) * 5);
    }

    private static TimeOnly Time(double minutes) => TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(minutes));
}
