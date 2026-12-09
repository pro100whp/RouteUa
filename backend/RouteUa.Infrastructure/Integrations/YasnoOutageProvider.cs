using System.Collections.Concurrent;
using System.Text.Json;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Planning;

namespace RouteUa.Infrastructure.Integrations;

// Графіки відключень Києва з публічного API YASNO (app.yasno.ua, ДТЕК Київські електромережі: regionId = 25, dsoId = 902).
//
// Джерело протоколу: open-source інтеграція Home Assistant «Svitlo Yeah» — github.com/ALERTua/ha-svitlo-yeah
// (ліцензія GPL-3.0; вивчено файли custom_components/svitlo_yeah/api/yasno.py, api/dtek/json.py, const.py, коміт 012520f, 07.12.2026).
// Звідти взято лише опис протоколу (адреси запитів, параметри, формат відповідей); код — власна реалізація на C#,
// залежностей від того репозиторію немає.
//
// Як працює:
//   1) GET .../addresses/v2/streets?regionId&dsoId&query — пошук вулиці (до 20 збігів, підрядок, без урахування регістру);
//   2) GET .../addresses/v2/houses?regionId&dsoId&streetId&query — пошук будинку на вулиці;
//   3) GET .../addresses/v2/group?regionId&dsoId&streetId&houseId → {"group":23,"subgroup":1} — черга «23.1»;
//      невідома адреса — 404 {"code":"EntryNotFound"};
//   4) GET .../regions/25/dsos/902/planned-outages — графіки всіх черг на сьогодні й завтра (одна відповідь на всі адреси, кешуємо 10 хв).
// Запасне джерело графіка черги — файл outage-data-ua (fact — фактичний графік, preset — тижневий шаблон), див. OutageDataUaParser.
//
// Захист від ботів (403 / 429 / 503 чи HTML замість JSON) НЕ обходимо: 15 хв YASNO не чіпаємо й переходимо до запасного джерела.
public class YasnoOutageProvider(HttpClient httpClient, OutageFeedCache cache, YasnoOptions options) : IOutageProvider, IOutageGroupProvider
{
    public const string AddressesUrl = "https://app.yasno.ua/api/blackout-service/public/shutdowns/addresses/v2/";
    public const string PlannedOutagesUrl = "https://app.yasno.ua/api/blackout-service/public/shutdowns/regions/25/dsos/902/planned-outages";
    private const string RegionQuery = "regionId=25&dsoId=902";
    private static readonly TimeSpan FeedTtl = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan BlockedPause = TimeSpan.FromMinutes(15);

    public string Source => "Yasno";

    public async Task<List<TimeRange>?> GetOutages(OutageAddress address, DateOnly date, CancellationToken cancellationToken) =>
        (await GetGroupOutages(await FindGroup(address, cancellationToken), date, cancellationToken)).Ranges;

    // Вулиця → будинок → черга.
    public async Task<string> FindGroup(OutageAddress address, CancellationToken cancellationToken)
    {
        if (!IsKyiv(address.City))
            throw new OutageProviderException($"YASNO (ДТЕК Київські електромережі) обслуговує лише Київ, а адреса — «{address.City}»", addressNotFound: true);

        // Запит за найдовшим словом; якщо відповідь обрізана (20 збігів) і вулиці в ній немає — за наступним словом (до 3 спроб).
        List<YasnoItem> streets = [];
        YasnoAddressMatcher.StreetMatch match = new(null, false);
        foreach (var query in YasnoAddressMatcher.StreetQueries(address.Street).Take(3))
        {
            streets = await Search($"streets?{RegionQuery}&query={Uri.EscapeDataString(query)}", cancellationToken);
            match = YasnoAddressMatcher.MatchStreet(streets, address.Street);
            if (match.Street != null || match.Ambiguous || streets.Count < YasnoResponseParser.MatchesCap) break;
        }
        if (match.Ambiguous)
            throw new OutageProviderException($"YASNO знайшов кілька вулиць, схожих на «{address.Street}»", addressNotFound: true);
        if (match.Street is not { } street)
            throw streets.Count >= YasnoResponseParser.MatchesCap
                ? new OutageProviderException($"YASNO дав забагато збігів для вулиці «{address.Street}» — не вдалося вибрати одну")
                : new OutageProviderException($"YASNO не знайшов вулицю «{address.Street}»", addressNotFound: true);

        var house = await FindHouse(street, address.House, cancellationToken)
                    ?? throw new OutageProviderException($"YASNO не знайшов будинок {address.House} на вулиці «{street.Value}»", addressNotFound: true);

        var (status, body) = await Get(AddressesUrl + $"group?{RegionQuery}&streetId={street.Id}&houseId={house.Id}", cancellationToken);
        if (status == 404 && YasnoResponseParser.IsEntryNotFound(body))
            throw new OutageProviderException($"YASNO не знає черги для будинку «{street.Value}, {house.Value}»", addressNotFound: true);
        if (status != 200) throw new OutageProviderException($"YASNO відповів помилкою {status} на запит черги");
        return YasnoResponseParser.Group(body) ?? throw new OutageProviderException("YASNO повернув чергу в незнайомому форматі");
    }

    // Будинок шукаємо за повним номером, а якщо не знайшли — за числом на початку («15-А» → «15»): YASNO шукає підрядок.
    private async Task<YasnoItem?> FindHouse(YasnoItem street, string house, CancellationToken cancellationToken)
    {
        var query = YasnoAddressMatcher.HouseQuery(house);
        var found = YasnoAddressMatcher.MatchHouse(await SearchHouses(street.Id, query, cancellationToken), house);
        var number = new string(query.TakeWhile(char.IsDigit).ToArray());
        if (found == null && number.Length > 0 && number != query)
            found = YasnoAddressMatcher.MatchHouse(await SearchHouses(street.Id, number, cancellationToken), house);
        return found;
    }

    private Task<List<YasnoItem>> SearchHouses(int streetId, string query, CancellationToken cancellationToken) =>
        Search($"houses?{RegionQuery}&streetId={streetId}&query={Uri.EscapeDataString(query)}", cancellationToken);

    private async Task<List<YasnoItem>> Search(string pathAndQuery, CancellationToken cancellationToken)
    {
        var (status, body) = await Get(AddressesUrl + pathAndQuery, cancellationToken);
        if (status == 404 && YasnoResponseParser.IsEntryNotFound(body)) return [];
        if (status != 200) throw new OutageProviderException($"YASNO відповів помилкою {status} на пошук адреси");
        return YasnoResponseParser.Items(body) ?? throw new OutageProviderException("YASNO повернув результати пошуку в незнайомому форматі");
    }

    // Графік черги на дату: YASNO → outage-data-ua (fact) → outage-data-ua (preset, тижневий шаблон).
    public async Task<GroupOutages> GetGroupOutages(string group, DateOnly date, CancellationToken cancellationToken)
    {
        var reasons = new List<string>();
        try
        {
            var body = await cache.GetOrFetch(PlannedOutagesUrl, FeedTtl, async () =>
            {
                var (status, text) = await Get(PlannedOutagesUrl, cancellationToken);
                return status == 200 ? text : throw new OutageProviderException($"YASNO відповів помилкою {status} на запит графіка");
            });
            var day = YasnoResponseParser.GroupDay(body, group, date);
            if (day is { IsUsable: true }) return new GroupOutages(day.Ranges, "Yasno");
            reasons.Add(day == null
                ? $"YASNO не має графіка черги {group} на {date:dd.MM}"
                : $"YASNO ще не затвердив графік на {date:dd.MM}");
        }
        catch (OutageProviderException exception)
        {
            reasons.Add(exception.Message);
        }

        List<TimeRange>? preset = null;
        foreach (var url in options.OutageDataUaUrls)
        {
            var name = $"outage-data-ua ({RepoOwner(url)})";
            try
            {
                var body = await cache.GetOrFetch(url, FeedTtl, async () =>
                {
                    var (status, text) = await Get(url, cancellationToken);
                    return status == 200 ? text : throw new OutageProviderException($"{name}: файл недоступний (HTTP {status})");
                });
                using var document = OutageDataUaParser.Parse(body);
                if (document?.RootElement is not { ValueKind: JsonValueKind.Object } root)
                {
                    reasons.Add($"{name}: файл у незнайомому форматі");
                    continue;
                }
                if (OutageDataUaParser.UpdatedAtUtc(root) is not { } updatedAt || DateTime.UtcNow - updatedAt > OutageDataUaParser.MaxAge)
                {
                    reasons.Add($"{name}: дані застарілі або без дати оновлення");
                    continue;
                }
                if (OutageDataUaParser.FactRanges(root, group, date) is { } fact)
                    return new GroupOutages(fact, "OutageDataUa", $"{string.Join("; ", reasons)} — графік узято з outage-data-ua");
                preset ??= OutageDataUaParser.PresetRanges(root, group, date);
                if (preset == null) reasons.Add($"{name}: немає графіка черги {group} на {date:dd.MM}");
            }
            catch (OutageProviderException exception)
            {
                reasons.Add(exception.Message);
            }
        }

        if (preset != null)
            return new GroupOutages(preset, "OutageDataUaPreset",
                $"{string.Join("; ", reasons)} — узято тижневий шаблон outage-data-ua (орієнтовно, може не збігатися з фактичним графіком)", Tentative: true);
        throw new OutageProviderException(string.Join("; ", reasons));
    }

    // GET з розпізнаванням захисту від ботів. Повертає код і тіло (404 теж — у YASNO він значущий).
    private async Task<(int Status, string Body)> Get(string url, CancellationToken cancellationToken)
    {
        var isYasno = url.StartsWith("https://app.yasno.ua/", StringComparison.Ordinal);
        var what = isYasno ? "YASNO" : $"outage-data-ua ({RepoOwner(url)})";
        if (isYasno && DateTime.UtcNow < cache.YasnoBlockedUntil)
            throw new OutageProviderException(
                $"YASNO недавно не пустив запити — повтор не раніше ніж через {(cache.YasnoBlockedUntil - DateTime.UtcNow).TotalMinutes:0} хв", portalBlocked: true);
        try
        {
            using var response = await httpClient.GetAsync(url, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            var status = (int)response.StatusCode;
            var isHtml = (response.Content.Headers.ContentType?.MediaType ?? "").Contains("html", StringComparison.OrdinalIgnoreCase)
                         || body.TrimStart().StartsWith('<');
            if (status is 403 or 429 or 503 || isHtml)
            {
                if (isYasno) cache.YasnoBlockedUntil = DateTime.UtcNow + BlockedPause;
                throw new OutageProviderException(
                    $"{what} не пускає автоматичні запити (HTTP {status}{(isHtml ? ", сторінка замість даних" : "")}) — ймовірно, захист від ботів",
                    portalBlocked: true);
            }
            return (status, body);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new OutageProviderException($"{what} не відповів вчасно");
        }
        catch (HttpRequestException exception)
        {
            throw new OutageProviderException($"немає зв'язку з {what} ({exception.Message})");
        }
    }

    private static bool IsKyiv(string city) =>
        city.Trim().ToLowerInvariant().Replace("м.", "").Trim() is "київ" or "kyiv";

    // https://raw.githubusercontent.com/<власник>/outage-data-ua/... → <власник>
    private static string RepoOwner(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Segments.Length > 1 ? uri.Segments[1].TrimEnd('/') : url;
}

// Адреси файлів outage-data-ua — OUTAGE_DATA_UA_URLS у .env (через кому), пробуються по черзі.
public record YasnoOptions(IReadOnlyList<string> OutageDataUaUrls)
{
    // Репозиторій переїхав: Baskerville42/outage-data-ua зараз віддає 404 (перевірено 09.12.2026), живий — uapowerguardkit.
    public static readonly string[] DefaultOutageDataUaUrls =
    [
        "https://raw.githubusercontent.com/uapowerguardkit/outage-data-ua/main/data/kyiv.json",
        "https://raw.githubusercontent.com/Baskerville42/outage-data-ua/main/data/kyiv.json",
    ];
}

// Спільний кеш відповідей (графік YASNO один на всі адреси) і пауза після блокування. Singleton.
public class OutageFeedCache
{
    private readonly ConcurrentDictionary<string, (DateTime Until, string Body)> _bodies = new();

    public DateTime YasnoBlockedUntil { get; set; } = DateTime.MinValue;

    public async Task<string> GetOrFetch(string key, TimeSpan ttl, Func<Task<string>> fetch)
    {
        if (_bodies.TryGetValue(key, out var cached) && cached.Until > DateTime.UtcNow) return cached.Body;
        var body = await fetch();
        _bodies[key] = (DateTime.UtcNow + ttl, body);
        return body;
    }
}
