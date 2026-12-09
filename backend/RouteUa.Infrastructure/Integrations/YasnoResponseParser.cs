using System.Text;
using System.Text.Json;
using RouteUa.Application.Planning;

namespace RouteUa.Infrastructure.Integrations;

// Розбір відповідей YASNO і зіставлення наших назв вулиць/будинків з назвами YASNO — окремо від мережі, щоб перевіряти тестами.
// Формат відповідей вивчено за github.com/ALERTua/ha-svitlo-yeah (GPL-3.0); код — власна реалізація, див. YasnoOutageProvider.

// Пункт пошуку адреси: [{"id":906,"value":"вул. Хрещатик"}].
public record YasnoItem(int Id, string Value);

// День графіка групи: статус YASNO і проміжки «немає світла».
public record YasnoGroupDay(string Status, List<TimeRange> Ranges)
{
    public const string ScheduleApplies = "ScheduleApplies";        // графік діє
    public const string EmergencyShutdowns = "EmergencyShutdowns";  // аварійні відключення — графік не діє, світла може не бути весь день
    public const string WaitingForSchedule = "WaitingForSchedule";  // графік ще не затверджено

    // Чи можна брати день як графік: діє, або аварійні (тоді весь день без світла — так безпечніше для «потрібен ліфт»).
    public bool IsUsable => Status is ScheduleApplies or EmergencyShutdowns;
}

public static class YasnoResponseParser
{
    // YASNO повертає не більше 20 збігів на один пошук.
    public const int MatchesCap = 20;
    private static readonly TimeOnly EndOfDay = new(23, 59);

    // Відповідь пошуку (cities / streets / houses). Інша форма (не список, немає id чи value) → null.
    public static List<YasnoItem>? Items(string json)
    {
        using var document = Parse(json);
        if (document?.RootElement is not { ValueKind: JsonValueKind.Array } root) return null;
        var items = new List<YasnoItem>();
        foreach (var item in root.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object
                || !item.TryGetProperty("id", out var id) || id.ValueKind != JsonValueKind.Number || !id.TryGetInt32(out var idValue)
                || !item.TryGetProperty("value", out var value) || value.ValueKind != JsonValueKind.String)
                return null;
            items.Add(new YasnoItem(idValue, value.GetString()!));
        }
        return items;
    }

    // 404 з {"code":"EntryNotFound"} — YASNO точно не знає такого id чи адреси. Інший 404 нічого певного не каже.
    public static bool IsEntryNotFound(string json)
    {
        using var document = Parse(json);
        return document?.RootElement is { ValueKind: JsonValueKind.Object } root
               && root.TryGetProperty("code", out var code) && code.ValueKind == JsonValueKind.String && code.GetString() == "EntryNotFound";
    }

    // {"group":23,"subgroup":1} → «23.1». Інша форма → null.
    public static string? Group(string json)
    {
        using var document = Parse(json);
        if (document?.RootElement is not { ValueKind: JsonValueKind.Object } root) return null;
        return root.TryGetProperty("group", out var group) && group.ValueKind == JsonValueKind.Number && group.TryGetInt32(out var g)
               && root.TryGetProperty("subgroup", out var subgroup) && subgroup.ValueKind == JsonValueKind.Number && subgroup.TryGetInt32(out var s)
            ? $"{g}.{s}"
            : null;
    }

    // planned-outages: {"23.1": {"today": {"slots": [...], "date": "2026-12-09T00:00:00+02:00", "status": "..."}, "tomorrow": {...}, "updatedOn": "..."}}.
    // Слоти — хвилини від початку київської доби; відключення — type = "Definite". null — групи або дати у відповіді немає.
    public static YasnoGroupDay? GroupDay(string json, string group, DateOnly date)
    {
        using var document = Parse(json);
        if (document?.RootElement is not { ValueKind: JsonValueKind.Object } root
            || !root.TryGetProperty(group, out var groupData) || groupData.ValueKind != JsonValueKind.Object)
            return null;

        foreach (var day in groupData.EnumerateObject())
        {
            if (day.Value.ValueKind != JsonValueKind.Object || !day.Value.TryGetProperty("date", out var dateValue)
                || dateValue.ValueKind != JsonValueKind.String || !DateTimeOffset.TryParse(dateValue.GetString(), out var dayStart)
                || DateOnly.FromDateTime(dayStart.DateTime) != date)   // дата з київським зсувом: її локальна частина — київська доба
                continue;

            var status = day.Value.TryGetProperty("status", out var s) && s.ValueKind == JsonValueKind.String ? s.GetString()! : "";
            if (status == YasnoGroupDay.EmergencyShutdowns) return new YasnoGroupDay(status, [new TimeRange(TimeOnly.MinValue, EndOfDay)]);

            var minutes = new List<(int From, int To)>();
            if (day.Value.TryGetProperty("slots", out var slots) && slots.ValueKind == JsonValueKind.Array)
                foreach (var slot in slots.EnumerateArray())
                {
                    if (slot.ValueKind != JsonValueKind.Object || Text(slot, "type") != "Definite"
                        || Minute(slot, "start") is not { } from || Minute(slot, "end") is not { } to || from >= to)
                        continue;
                    minutes.Add((from, to));
                }
            return new YasnoGroupDay(status, ToRanges(minutes));
        }
        return null;
    }

    // Проміжки в хвилинах доби → TimeRange: сусідні й перекриті зливаємо, кінець доби (1440) — 23:59.
    public static List<TimeRange> ToRanges(IEnumerable<(int From, int To)> minutes)
    {
        var merged = new List<(int From, int To)>();
        foreach (var (from, to) in minutes.OrderBy(m => m.From))
        {
            if (merged.Count > 0 && from <= merged[^1].To) merged[^1] = (merged[^1].From, Math.Max(merged[^1].To, to));
            else merged.Add((from, to));
        }
        return merged.Select(m => new TimeRange(Time(m.From), m.To >= 24 * 60 ? EndOfDay : Time(m.To))).ToList();
    }

    private static TimeOnly Time(int minute) => new(minute / 60, minute % 60);

    private static int? Minute(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var m) && m is >= 0 and <= 24 * 60
            ? m : null;

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static JsonDocument? Parse(string json)
    {
        try { return JsonDocument.Parse(json); }
        catch (JsonException) { return null; }
    }
}

// Наші назви вулиць («вулиця Анни Ахматової», «Кловський узвіз») і назви YASNO («вул. Ахматової Анни», «узвіз Кловський»)
// пишуться по-різному: YASNO ставить тип першим, скорочує його і часто міняє порядок слів. Тому порівнюємо тип і множину слів.
public static class YasnoAddressMatcher
{
    public record StreetName(string? Kind, string[] Words);

    public record StreetMatch(YasnoItem? Street, bool Ambiguous);

    // Тип вулиці → усі його написання (наше повне й скорочення YASNO).
    private static readonly (string Kind, string[] Forms)[] Kinds =
    [
        ("вул", ["вулиця", "вул."]),
        ("просп", ["проспект", "просп.", "пр-т", "пр."]),
        ("бул", ["бульвар", "бульв.", "бул.", "б-р"]),
        ("пров", ["провулок", "пров."]),
        ("пл", ["площа", "пл."]),
        ("наб", ["набережна", "наб."]),
        ("узвіз", ["узвіз"]),
        ("шосе", ["шосе"]),
        ("майдан", ["майдан"]),
        ("проїзд", ["проїзд"]),
        ("тупик", ["тупик"]),
        ("алея", ["алея"]),
        ("дорога", ["дорога"]),
        ("шлях", ["шлях"]),
    ];

    // Латинські літери, схожі на кириличні (YASNO не знаходить «36A» з латинською A).
    private const string Latin = "ABCEHIKMOPTXYaceiopxy", Cyrillic = "АВСЕНІКМОРТХУасеіорху";

    public static StreetName ParseStreet(string street)
    {
        // «вул.Лесі Українки,Петр.Борщаг» → окремі слова; дужки й коми — роздільники.
        var text = Normalize(street).Replace(".", ". ");
        var tokens = text.Split([' ', ',', '(', ')'], StringSplitOptions.RemoveEmptyEntries).ToList();
        string? kind = null;
        if (tokens.Count > 1 && KindOf(tokens[0]) is { } first) { kind = first; tokens.RemoveAt(0); }
        else if (tokens.Count > 1 && KindOf(tokens[^1]) is { } last) { kind = last; tokens.RemoveAt(tokens.Count - 1); }
        return new StreetName(kind, tokens.ToArray());
    }

    // Що шукати в YASNO: найдовше слово назви (YASNO шукає підрядок; тип вулиці в запиті заважає).
    // Апостроф — типографський (’): з прямим YASNO не знаходить «Лук'яненка».
    public static string StreetQuery(string street) => StreetQueries(street)[0];

    // Усі запити по черзі — від найдовшого слова: якщо на одне слово YASNO дав обрізаний список (20 збігів,
    // напр. «Миколи»), пробуємо інше («Бажана»).
    public static List<string> StreetQueries(string street)
    {
        var words = ParseStreet(street).Words;
        var ordered = words.Length == 0 ? [Normalize(street)] : words.Distinct().OrderByDescending(w => w.Length).ToList();
        return ordered.Select(w => w.Replace('\'', '’')).ToList();
    }

    // Одна вулиця з результатів пошуку: спершу та сама множина слів (і той самий тип, якщо він відомий з обох боків);
    // інакше — одна вулиця, де слова одного боку містяться в іншому («вул. Сагайдачного» ↔ «вулиця Петра Сагайдачного»).
    public static StreetMatch MatchStreet(IReadOnlyList<YasnoItem> items, string street)
    {
        var ours = ParseStreet(street);
        if (ours.Words.Length == 0) return new StreetMatch(null, false);
        var candidates = items.Select(item => (Item: item, Name: ParseStreet(item.Value)))
            .Where(c => c.Name.Words.Length > 0 && (ours.Kind == null || c.Name.Kind == null || ours.Kind == c.Name.Kind))
            .ToList();

        var exact = candidates.Where(c => c.Name.Words.ToHashSet().SetEquals(ours.Words)).ToList();
        if (exact.Count > 0) return exact.Count == 1 ? new StreetMatch(exact[0].Item, false) : new StreetMatch(null, true);

        var partial = candidates.Where(c => c.Name.Words.All(ours.Words.Contains) || ours.Words.All(c.Name.Words.Contains)).ToList();
        return partial.Count switch
        {
            1 => new StreetMatch(partial[0].Item, false),
            0 => new StreetMatch(null, false),
            _ => new StreetMatch(null, true),
        };
    }

    // Номер будинку для пошуку: кирилиця замість схожої латиниці, без пробілів («15 a» → «15а»).
    public static string HouseQuery(string house) => NormalizeHouse(house);

    public static YasnoItem? MatchHouse(IEnumerable<YasnoItem> items, string house)
    {
        var wanted = NormalizeHouse(house);
        var matches = items.Where(i => NormalizeHouse(i.Value) == wanted).Take(2).ToList();
        return matches.Count == 1 ? matches[0] : null;
    }

    // «12-А», «12 а», «12A» → «12а».
    public static string NormalizeHouse(string house) => Normalize(house).Replace(" ", "").Replace("-", "");

    // Кирилиця замість схожої латиниці, один вид апострофа, нижній регістр, один пробіл між словами.
    public static string Normalize(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var ch in text)
        {
            var latin = Latin.IndexOf(ch);
            builder.Append(latin >= 0 ? Cyrillic[latin] : ch is '’' or 'ʼ' or '`' or '‘' ? '\'' : ch);
        }
        return string.Join(' ', builder.ToString().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    private static string? KindOf(string token) =>
        Kinds.FirstOrDefault(k => k.Forms.Contains(token)).Kind;
}
