namespace RouteUa.Application.Services.Notifications;

public static class NotificationTexts
{
    public const string HistoryPrefix = "сповіщено: ";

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

    public static string Dispatched(string businessName, DateOnly planDate, DateOnly today, TimeOnly from, TimeOnly to, string trackingUrl)
    {
        var day = planDate == today ? "Сьогодні" : planDate == today.AddDays(1) ? "Завтра" : $"{planDate:dd.MM}";
        return $"{businessName}: {day} доставка у вікні {from:HH\\:mm}–{to:HH\\:mm}. Стежити за замовленням: {trackingUrl}";
    }

    public static string Soon(string businessName, string courierName, int minutes, string trackingUrl) =>
        $"{businessName}: кур'єр {courierName} буде у вас приблизно через ~{minutes} хв. Стежити: {trackingUrl}";

    public static int MinutesToNext(DateTime? previousArrival, int previousServiceMinutes, DateTime? nextArrival)
    {
        var minutes = previousArrival is { } p && nextArrival is { } n
            ? (n - p.AddMinutes(previousServiceMinutes)).TotalMinutes
            : 15;
        return (int)Math.Max(5, Math.Ceiling(minutes / 5) * 5);
    }

    private static TimeOnly Time(double minutes) => TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(minutes));
}
