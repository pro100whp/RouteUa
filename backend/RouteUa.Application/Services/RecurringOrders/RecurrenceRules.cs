namespace RouteUa.Application.Services.RecurringOrders;

// Періодичність регулярного замовлення (RecurringOrders.Frequency — CHECK у schema.sql).
public static class RecurrenceFrequencies
{
    public const string Weekly = "Weekly";            // щотижня в той самий день тижня, що й дата початку
    public const string EveryNDays = "EveryNDays";    // кожні N днів від дати початку
    public const string WeekDays = "WeekDays";        // у вибрані дні тижня

    public static readonly string[] All = [Weekly, EveryNDays, WeekDays];
}

// Чи припадає доставка на дату — чиста функція без БД (тестується окремо).
// Дні тижня — як у ISO: 1 — понеділок … 7 — неділя.
public static class RecurrenceRules
{
    private static readonly string[] DayNames = ["пн", "вт", "ср", "чт", "пт", "сб", "нд"];

    public static bool IsDue(string frequency, DateOnly startDate, int? intervalDays, IReadOnlyCollection<int> weekDays, DateOnly date)
    {
        if (date < startDate) return false;
        return frequency switch
        {
            RecurrenceFrequencies.Weekly => date.DayOfWeek == startDate.DayOfWeek,
            RecurrenceFrequencies.EveryNDays => intervalDays is > 0 && (date.DayNumber - startDate.DayNumber) % intervalDays.Value == 0,
            RecurrenceFrequencies.WeekDays => weekDays.Contains(IsoDay(date)),
            _ => false,
        };
    }

    // Найближча дата доставки, починаючи з from (включно); null — за рік не знайшлося.
    public static DateOnly? NextDate(string frequency, DateOnly startDate, int? intervalDays, IReadOnlyCollection<int> weekDays, DateOnly from)
    {
        var day = from < startDate ? startDate : from;
        for (var i = 0; i < 366; i++, day = day.AddDays(1))
            if (IsDue(frequency, startDate, intervalDays, weekDays, day)) return day;
        return null;
    }

    public static int IsoDay(DateOnly date) => date.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)date.DayOfWeek;

    // «1,3,5» → [1, 3, 5]; сміття і повтори відкидаємо.
    public static List<int> ParseWeekDays(string? text) =>
        (text ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(part => int.TryParse(part, out var day) ? day : 0)
            .Where(day => day is >= 1 and <= 7)
            .Distinct().Order().ToList();

    public static string FormatWeekDays(IEnumerable<int> days) => string.Join(",", days.Distinct().Order());

    // Текст для таблиці: «щотижня (ср)», «кожні 10 днів», «пн, ср, пт».
    public static string Describe(string frequency, DateOnly startDate, int? intervalDays, IReadOnlyCollection<int> weekDays) => frequency switch
    {
        RecurrenceFrequencies.Weekly => $"щотижня ({DayNames[IsoDay(startDate) - 1]})",
        RecurrenceFrequencies.EveryNDays => intervalDays == 1 ? "щодня" : $"кожні {intervalDays} дн.",
        RecurrenceFrequencies.WeekDays => string.Join(", ", weekDays.Select(d => DayNames[d - 1])),
        _ => frequency,
    };
}
