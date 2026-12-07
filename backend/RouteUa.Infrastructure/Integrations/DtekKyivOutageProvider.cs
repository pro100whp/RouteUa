using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Planning;

namespace RouteUa.Infrastructure.Integrations;

// Графік відключень з публічного порталу «ДТЕК Київські електромережі» (https://www.dtek-kem.com.ua/ua/shutdowns).
// Протокол взято з open-source інтеграції Home Assistant github.com/aavdberg/ha-dtek:
//   1) GET /ua/shutdowns — сторінка з CSRF-токеном (meta csrf-token) і cookie сесії;
//   2) POST /ua/ajax, method=getHomeNum, місто + вулиця → словник будинків; у будинку start_date/end_date «HH:mm dd.MM.yyyy»
//      і type (1 — планові роботи, 2 — аварійне/стабілізаційне відключення).
// Якщо портал замість сторінки віддає перевірку Incapsula (захист від ботів) — НЕ обходимо її: повідомляємо «не оновлено»
// і 15 хв портал не чіпаємо (так само робить ha-dtek). Тоді працюють кеш / ручні / демо-графіки.
public class DtekKyivOutageProvider(HttpClient httpClient) : IOutageProvider
{
    public const string City = "м. Київ";
    private static readonly TimeSpan BlockedPause = TimeSpan.FromMinutes(15);
    private static DateTime _blockedUntil = DateTime.MinValue;

    public string Source => "Dtek";

    public async Task<List<TimeRange>?> GetOutages(OutageAddress address, DateOnly date, CancellationToken cancellationToken)
    {
        if (DateTime.UtcNow < _blockedUntil)
            throw new OutageProviderException(
                $"портал ДТЕК недавно заблокував запити — повтор не раніше ніж через {(_blockedUntil - DateTime.UtcNow).TotalMinutes:0} хв", portalBlocked: true);
        try
        {
            var csrf = await GetCsrfToken(cancellationToken);
            using var request = new HttpRequestMessage(HttpMethod.Post, "ua/ajax")
            {
                Content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["method"] = "getHomeNum",
                    ["data[0][name]"] = "city",
                    ["data[0][value]"] = City,
                    ["data[1][name]"] = "street",
                    ["data[1][value]"] = DtekResponseParser.StreetName(address.Street),
                }),
            };
            request.Headers.Add("X-CSRF-Token", csrf);
            request.Headers.Add("X-Requested-With", "XMLHttpRequest");
            request.Headers.Referrer = new Uri(httpClient.BaseAddress!, "ua/shutdowns");

            using var response = await httpClient.SendAsync(request, cancellationToken);
            if ((int)response.StatusCode is 403 or 429) Block($"портал ДТЕК відмовив (HTTP {(int)response.StatusCode}) — ймовірно, захист від ботів");
            if (!response.IsSuccessStatusCode) throw new OutageProviderException($"портал ДТЕК відповів помилкою {(int)response.StatusCode}");

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (DtekResponseParser.IsBotChallenge(body)) Block(BotChallengeMessage);
            return DtekResponseParser.ParseHouseOutages(body, address.House, date)
                   ?? throw new OutageProviderException($"ДТЕК не знайшов адресу «{address.Street}, {address.House}»");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new OutageProviderException("портал ДТЕК не відповів вчасно");
        }
        catch (HttpRequestException exception)
        {
            throw new OutageProviderException($"немає зв'язку з порталом ДТЕК ({exception.Message})");
        }
    }

    public const string BotChallengeMessage =
        "портал ДТЕК відповів сторінкою перевірки Incapsula (захист від ботів) замість даних — автоматичне читання недоступне";

    private async Task<string> GetCsrfToken(CancellationToken cancellationToken)
    {
        var html = await httpClient.GetStringAsync("ua/shutdowns", cancellationToken);
        if (DtekResponseParser.IsBotChallenge(html)) Block(BotChallengeMessage);
        return DtekResponseParser.CsrfToken(html) ?? throw new OutageProviderException("на сторінці ДТЕК немає CSRF-токена — формат порталу змінився");
    }

    private static void Block(string reason)
    {
        _blockedUntil = DateTime.UtcNow + BlockedPause;
        throw new OutageProviderException(reason, portalBlocked: true);
    }
}

// Розбір відповідей порталу ДТЕК — окремо від мережі, щоб перевіряти тестами.
public static partial class DtekResponseParser
{
    // Сторінка перевірки Incapsula: скрипт /_Incapsula_Resource і жодного CSRF-токена (справжня сторінка його має).
    public static bool IsBotChallenge(string html) =>
        html.Contains("_Incapsula_Resource", StringComparison.OrdinalIgnoreCase) && CsrfToken(html) == null;

    public static string? CsrfToken(string html) =>
        CsrfMeta().Match(html) is { Success: true } m ? (m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value) : null;

    // Наші назви («вулиця Анни Ахматової») → як на порталі («вул. Анни Ахматової»).
    public static string StreetName(string street)
    {
        foreach (var (full, shortName) in StreetPrefixes)
            if (street.StartsWith(full + " ", StringComparison.OrdinalIgnoreCase))
                return shortName + " " + street[(full.Length + 1)..];
        return street;
    }

    private static readonly (string Full, string Short)[] StreetPrefixes =
        [("вулиця", "вул."), ("проспект", "просп."), ("бульвар", "бульв."), ("провулок", "пров."), ("площа", "пл."), ("узвіз", "узвіз")];

    // Відключення будинку на дату з відповіді getHomeNum. null — будинку (чи вулиці) у відповіді немає.
    // Відключення, що триває кілька діб, обрізаємо до меж дати.
    public static List<TimeRange>? ParseHouseOutages(string json, string house, DateOnly date)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var houses = root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object ? data : root;

        var wanted = NormalizeHouse(house);
        foreach (var entry in houses.EnumerateObject())
        {
            if (entry.Value.ValueKind != JsonValueKind.Object || NormalizeHouse(entry.Name) != wanted) continue;
            var type = Text(entry.Value, "type");
            if (type is not ("1" or "2")) return [];   // невідомий тип — не вигадуємо відключення
            if (ParseTime(Text(entry.Value, "start_date")) is not { } start || ParseTime(Text(entry.Value, "end_date")) is not { } end || end <= start)
                return [];

            var dayStart = date.ToDateTime(TimeOnly.MinValue);
            var from = start > dayStart ? start : dayStart;
            var to = end < dayStart.AddDays(1) ? end : dayStart.AddDays(1).AddMinutes(-1);
            return from < to ? [new TimeRange(TimeOnly.FromDateTime(from), TimeOnly.FromDateTime(to))] : [];
        }
        return null;
    }

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) ? value.ToString() : null;

    private static DateTime? ParseTime(string? value) =>
        DateTime.TryParseExact(value?.Trim(), "HH:mm dd.MM.yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed : null;

    private static string NormalizeHouse(string house) => house.Replace(" ", "").Replace("-", "").ToLowerInvariant();

    [GeneratedRegex("""<meta\s+[^>]*name=["']csrf-token["'][^>]*content=["']([^"']+)["']|<meta\s+[^>]*content=["']([^"']+)["'][^>]*name=["']csrf-token["']""", RegexOptions.IgnoreCase)]
    private static partial Regex CsrfMeta();
}
