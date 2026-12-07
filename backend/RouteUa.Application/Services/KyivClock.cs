namespace RouteUa.Application.Services;

// «Сьогодні» за київським часом (сервер може працювати в UTC, наприклад у Docker).
public static class KyivClock
{
    private static readonly TimeZoneInfo KyivTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Kyiv");

    public static DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, KyivTimeZone));

    // Київський час (наприклад, «06.12 00:00») → UTC, у якому зберігаються часи подій у БД.
    public static DateTime ToUtc(DateOnly date, TimeOnly time) =>
        TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(time, DateTimeKind.Unspecified), KyivTimeZone);

    // UTC з БД → київський час (для текстів і для ШІ).
    public static DateTime FromUtc(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), KyivTimeZone);
}
