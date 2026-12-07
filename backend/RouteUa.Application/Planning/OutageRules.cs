namespace RouteUa.Application.Planning;

// Жорстке правило світла (розділ 5.4): зупинку «потрібен ліфт» ставимо ЛИШЕ в час, коли за графіком є світло,
// причому кур'єр має закінчити візит щонайменше за 15 хв до початку відключення (ліфт може зупинитись раніше,
// а застрягти з 40 кг води між поверхами — гірше, ніж приїхати іншим разом).
public static class OutageRules
{
    public const double PowerMarginMinutes = 15;
    private const double MinSuggestedWindowMinutes = 30;   // коротші «вікна зі світлом» на завтра не пропонуємо

    // Чи заблокований ліфт для візиту [from; to): відключення перетинається з візитом або починається менш ніж за 15 хв після нього.
    public static bool LiftBlocked(IReadOnlyList<TimeRange> outages, double fromMinute, double toMinute) =>
        outages.Any(o => o.Overlaps(fromMinute, toMinute + PowerMarginMinutes));

    // Проміжки зі світлом у межах [dayFrom; dayTo), у яких можна працювати з ліфтом:
    // від кінця відключення до (початок наступного − 15 хв).
    public static List<TimeRange> LightWindows(IReadOnlyList<TimeRange> outages, TimeOnly dayFrom, TimeOnly dayTo)
    {
        var result = new List<TimeRange>();
        var cursor = Minutes(dayFrom);
        var end = Minutes(dayTo);
        foreach (var outage in outages.OrderBy(o => o.From))
        {
            var blockedFrom = Minutes(outage.From) - PowerMarginMinutes;
            if (blockedFrom > cursor) AddWindow(result, cursor, Math.Min(blockedFrom, end));
            cursor = Math.Max(cursor, Minutes(outage.To));
        }
        AddWindow(result, cursor, end);
        return result;
    }

    // Пропозиція на завтра для зупинки «потрібен ліфт»: перше вікно зі світлом (у межах вікна клієнта і робочого дня).
    // null — графік на завтра невідомий; порожній рядок — графік відомий, але вікна зі світлом немає.
    public static string? SuggestTomorrow(PlanningStop stop, TimeOnly workFrom, TimeOnly workTo)
    {
        if (stop.TomorrowOutages == null) return null;
        var from = stop.WindowFrom is { } wf && wf > workFrom ? wf : workFrom;
        var to = stop.WindowTo is { } wt && wt < workTo ? wt : workTo;
        if (from >= to) return "";

        var window = LightWindows(stop.TomorrowOutages, from, to)
            .FirstOrDefault(w => Minutes(w.To) - Minutes(w.From) >= MinSuggestedWindowMinutes);
        return window?.ToString() ?? "";
    }

    private static void AddWindow(List<TimeRange> result, double from, double to)
    {
        if (to - from < 1) return;
        result.Add(new TimeRange(TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(from)), TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(Math.Min(to, 24 * 60 - 1)))));
    }

    private static double Minutes(TimeOnly time) => time.ToTimeSpan().TotalMinutes;
}
