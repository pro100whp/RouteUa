using System.Globalization;
using System.Text.Json;
using RouteUa.Application.Planning;
using RouteUa.Application.Services;

namespace RouteUa.Infrastructure.Integrations;

// Розбір файлу outage-data-ua (github.com/uapowerguardkit/outage-data-ua, ліцензія MIT) — запасне джерело графіка групи.
// Формат (вивчено за github.com/ALERTua/ha-svitlo-yeah, GPL-3.0; код власний):
//   fact.update  — коли ДТЕК оновив графік, київський час «dd.MM.yyyy HH:mm»;
//   fact.data    — { "<unix-час київської півночі>": { "GPV23.1": { "1": "no", ..., "24": "yes" } } } — фактичний графік на дні;
//   preset.data  — { "GPV23.1": { "1".."7" (пн..нд): { години } } } — тижневий шаблон.
// Години «1».."24" — це 00–01 … 23–24 (буває й «0».."23"). Значення: yes — світло є; no — немає; first / second — немає
// перші / другі 30 хв; maybe, mfirst, msecond — «можливо немає» (для планування вважаємо, що немає: так безпечніше для ліфта).
public static class OutageDataUaParser
{
    // Файл вважаємо свіжим, якщо ДТЕК оновлював графік не більше ніж 2 доби тому (як у ha-svitlo-yeah).
    public static readonly TimeSpan MaxAge = TimeSpan.FromDays(2);

    private static readonly string[] UpdateFormats = ["dd.MM.yyyy HH:mm", "HH:mm dd.MM.yyyy"];

    public static JsonDocument? Parse(string json)
    {
        try { return JsonDocument.Parse(json); }
        catch (JsonException) { return null; }
    }

    // fact.update → UTC. Немає або інший формат → null.
    public static DateTime? UpdatedAtUtc(JsonElement root)
    {
        if (!root.TryGetProperty("fact", out var fact) || fact.ValueKind != JsonValueKind.Object
            || !fact.TryGetProperty("update", out var update) || update.ValueKind != JsonValueKind.String
            || !DateTime.TryParseExact(update.GetString(), UpdateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var kyiv))
            return null;
        return KyivClock.ToUtc(DateOnly.FromDateTime(kyiv), TimeOnly.FromDateTime(kyiv));
    }

    // Фактичний графік групи на дату. null — у fact немає цієї дати чи групи.
    public static List<TimeRange>? FactRanges(JsonElement root, string group, DateOnly date)
    {
        if (!root.TryGetProperty("fact", out var fact) || fact.ValueKind != JsonValueKind.Object
            || !fact.TryGetProperty("data", out var days) || days.ValueKind != JsonValueKind.Object)
            return null;   // "data": [] — ДТЕК зараз нічого не публікує

        foreach (var day in days.EnumerateObject())
        {
            if (!long.TryParse(day.Name, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
                || DateOnly.FromDateTime(KyivClock.FromUtc(DateTimeOffset.FromUnixTimeSeconds(seconds).UtcDateTime)) != date)
                continue;
            return day.Value.ValueKind == JsonValueKind.Object && day.Value.TryGetProperty("GPV" + group, out var hours)
                ? HoursToRanges(hours)
                : null;
        }
        return null;
    }

    // Тижневий шаблон групи на день тижня дати. null — шаблону для групи немає.
    public static List<TimeRange>? PresetRanges(JsonElement root, string group, DateOnly date)
    {
        var weekday = date.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)date.DayOfWeek;   // 1 — понеділок
        return root.TryGetProperty("preset", out var preset) && preset.ValueKind == JsonValueKind.Object
               && preset.TryGetProperty("data", out var groups) && groups.ValueKind == JsonValueKind.Object
               && groups.TryGetProperty("GPV" + group, out var week) && week.ValueKind == JsonValueKind.Object
               && week.TryGetProperty(weekday.ToString(CultureInfo.InvariantCulture), out var hours)
            ? HoursToRanges(hours)
            : null;
    }

    // { "1": "no", "2": "first", ... } → проміжки без світла з точністю до півгодини.
    public static List<TimeRange>? HoursToRanges(JsonElement hours)
    {
        if (hours.ValueKind != JsonValueKind.Object) return null;
        var zeroBased = hours.TryGetProperty("0", out _);
        var halves = new List<(int From, int To)>();
        for (var hour = 0; hour < 24; hour++)
        {
            var key = (zeroBased ? hour : hour + 1).ToString(CultureInfo.InvariantCulture);
            var status = hours.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : "yes";
            var start = hour * 60;
            switch (status)
            {
                case "no" or "maybe": halves.Add((start, start + 60)); break;
                case "first" or "mfirst": halves.Add((start, start + 30)); break;
                case "second" or "msecond": halves.Add((start + 30, start + 60)); break;
            }
        }
        return YasnoResponseParser.ToRanges(halves);
    }
}
