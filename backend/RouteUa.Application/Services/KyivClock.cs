namespace RouteUa.Application.Services;

// «Сьогодні» за київським часом (сервер може працювати в UTC, наприклад у Docker).
public static class KyivClock
{
    private static readonly TimeZoneInfo KyivTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Kyiv");

    public static DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, KyivTimeZone));
}
