using System.Net;
using System.Text;
using System.Text.Json;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Planning;
using RouteUa.Application.Services;
using RouteUa.Application.Services.Outages;
using RouteUa.Infrastructure.Integrations;
using RouteUa.Tests.TestHelpers;

namespace RouteUa.Tests.Outages;

// Справжні відповіді, збережені 09.12.2026 (Outages/Samples): YASNO для публічної адреси «вул. Хрещатик, 36»
// і файл outage-data-ua, обрізаний до черг 1.1 і 23.1.
internal static class Samples
{
    public static string Read(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Outages", "Samples", name));

    public static readonly DateOnly Day = new(2026, 12, 9);   // «today» у збережених відповідях

    public static string[] Texts(IEnumerable<TimeRange>? ranges) => ranges!.Select(r => r.ToString()).ToArray();
}

public class YasnoResponseParserTests
{
    [Fact]
    public void Items_StreetsAndHouses()
    {
        Assert.Equal([new YasnoItem(906, "вул. Хрещатик")], YasnoResponseParser.Items(Samples.Read("yasno-streets.json")));
        Assert.Equal([new YasnoItem(42028, "36"), new YasnoItem(42029, "36А")], YasnoResponseParser.Items(Samples.Read("yasno-houses.json")));
    }

    [Theory]
    [InlineData("{\"code\":\"EntryNotFound\"}")]
    [InlineData("[{\"id\":\"906\",\"value\":\"вул. Хрещатик\"}]")]   // id — рядок
    [InlineData("<html>Access denied</html>")]
    public void Items_OtherShape_Null(string body) => Assert.Null(YasnoResponseParser.Items(body));

    [Fact]
    public void Group_And_EntryNotFound()
    {
        Assert.Equal("23.1", YasnoResponseParser.Group(Samples.Read("yasno-group.json")));
        Assert.True(YasnoResponseParser.IsEntryNotFound(Samples.Read("yasno-not-found.json")));
        Assert.False(YasnoResponseParser.IsEntryNotFound(Samples.Read("yasno-group.json")));
        Assert.Null(YasnoResponseParser.Group("{\"group\":\"23\",\"subgroup\":1}"));
    }

    [Fact]
    public void GroupDay_ScheduleApplies_DefiniteSlots()
    {
        var json = Samples.Read("yasno-planned-outages.json");

        var day = YasnoResponseParser.GroupDay(json, "23.1", Samples.Day)!;

        Assert.True(day.IsUsable);
        Assert.Equal(["00:00–01:30", "07:00–12:30", "17:00–22:30"], Samples.Texts(day.Ranges));
        // Кінець доби (1440 хв) — 23:59.
        Assert.Equal(["00:00–03:30", "09:00–15:30", "19:00–23:59"], Samples.Texts(YasnoResponseParser.GroupDay(json, "1.1", Samples.Day)!.Ranges));
    }

    [Fact]
    public void GroupDay_WaitingOrMissing()
    {
        var json = Samples.Read("yasno-planned-outages.json");

        var tomorrow = YasnoResponseParser.GroupDay(json, "23.1", Samples.Day.AddDays(1))!;
        Assert.Equal(YasnoGroupDay.WaitingForSchedule, tomorrow.Status);
        Assert.False(tomorrow.IsUsable);
        Assert.Null(YasnoResponseParser.GroupDay(json, "23.1", Samples.Day.AddDays(2)));   // такої дати немає
        Assert.Null(YasnoResponseParser.GroupDay(json, "99.1", Samples.Day));             // такої черги немає
        Assert.Null(YasnoResponseParser.GroupDay("<html></html>", "23.1", Samples.Day));
    }

    [Fact]
    public void GroupDay_Emergency_WholeDay_AndAdjacentSlotsMerged()
    {
        const string json = """
            {"3.1": {"today": {"slots": [], "date": "2026-12-09T00:00:00+02:00", "status": "EmergencyShutdowns"},
                     "tomorrow": {"slots": [{"start": 600, "end": 660, "type": "Definite"}, {"start": 660, "end": 720, "type": "Definite"},
                                            {"start": 720, "end": 800, "type": "NotPlanned"}, {"start": 900, "end": 900, "type": "Definite"}],
                                  "date": "2026-12-10T00:00:00+02:00", "status": "ScheduleApplies"},
                     "updatedOn": "2026-12-09T07:04:31+00:00"}}
            """;

        Assert.Equal(["00:00–23:59"], Samples.Texts(YasnoResponseParser.GroupDay(json, "3.1", Samples.Day)!.Ranges));
        Assert.Equal(["10:00–12:00"], Samples.Texts(YasnoResponseParser.GroupDay(json, "3.1", Samples.Day.AddDays(1))!.Ranges));
    }
}

// Назви вулиць YASNO — справжні, з відповідей пошуку для вулиць демо-даних (09.12.2026).
public class YasnoAddressMatcherTests
{
    [Theory]
    [InlineData("вулиця Богдана Хмельницького", "вул. Хмельницького Богдана", "вул. Хмельницького Богдана|вул. Богдана Хмельницького (Троєщина)")]
    [InlineData("проспект Берестейський", "просп. Берестейський", "просп. Берестейський|пров. Берестейський")]
    [InlineData("Кловський узвіз", "узвіз Кловський", "узвіз Кловський")]
    [InlineData("Харківське шосе", "шосе Харківське", "шосе Харківське")]
    [InlineData("Русанівська набережна", "наб. Русанівська", "наб. Русанівська")]
    [InlineData("Русанівський бульвар", "бул. Русанівський", "бул. Русанівський")]
    [InlineData("Дніпровська набережна", "наб. Дніпровська", "вул. Дніпровська|наб. Дніпровська")]
    [InlineData("вулиця Митрополита Андрея Шептицького", "вул. Шептицького Андрея Митрополита", "вул. Шептицького Андрея Митрополита")]
    [InlineData("вулиця Левка Лук'яненка", "вул. Лук’яненка Левка", "вул. Лук’яненка Левка")]
    [InlineData("вулиця Петра Сагайдачного", "вул. Сагайдачного", "вул. Сагайдачного")]          // YASNO без імені
    [InlineData("вулиця Хрещатик", "вул. Хрещатик", "вул. Хрещатик")]
    public void MatchStreet_FindsYasnoName(string ours, string expected, string yasno)
    {
        var items = yasno.Split('|').Select((value, i) => new YasnoItem(i + 1, value)).ToList();

        Assert.Equal(expected, YasnoAddressMatcher.MatchStreet(items, ours).Street?.Value);
    }

    [Fact]
    public void MatchStreet_NotFoundOrAmbiguous()
    {
        // Бульвару Лесі Українки в YASNO немає — схожі назви іншого типу не беремо.
        var lesi = YasnoAddressMatcher.MatchStreet([new(1, "вул.Лесі Українки,Петр.Борщаг"), new(2, "майдан Лесі Українки")], "бульвар Лесі Українки");
        Assert.Equal((null, false), (lesi.Street, lesi.Ambiguous));

        var twice = YasnoAddressMatcher.MatchStreet([new(1, "вул. Садова"), new(2, "вул. Садова")], "вулиця Садова");
        Assert.Equal((null, true), (twice.Street, twice.Ambiguous));
    }

    [Theory]
    [InlineData("вулиця Левка Лук'яненка", "лук’яненка")]   // з прямим апострофом YASNO не знаходить
    [InlineData("вулиця Велика Васильківська", "васильківська")]
    [InlineData("Харківське шосе", "харківське")]
    public void StreetQuery_LongestWord(string street, string expected) => Assert.Equal(expected, YasnoAddressMatcher.StreetQuery(street));

    [Theory]
    [InlineData("36", 42028)]
    [InlineData("36А", 42029)]
    [InlineData("36 а", 42029)]
    [InlineData("36-A", 42029)]   // латинська A
    public void MatchHouse_Normalized(string house, int expectedId) =>
        Assert.Equal(expectedId, YasnoAddressMatcher.MatchHouse(YasnoResponseParser.Items(Samples.Read("yasno-houses.json"))!, house)?.Id);

    [Fact]
    public void MatchHouse_Missing() => Assert.Null(YasnoAddressMatcher.MatchHouse([new(1, "36"), new(2, "36А")], "38"));
}

public class OutageDataUaParserTests
{
    private static JsonDocument Sample() => OutageDataUaParser.Parse(Samples.Read("outage-data-ua-kyiv.json"))!;

    [Fact]
    public void UpdatedAt_KyivTimeToUtc()
    {
        using var document = Sample();

        Assert.Equal(new DateTime(2026, 12, 8, 19, 14, 0), OutageDataUaParser.UpdatedAtUtc(document.RootElement));   // 21:14 за Києвом (UTC+2)
    }

    [Fact]
    public void FactRanges_SameAsYasnoForTheSameGroup()
    {
        using var document = Sample();

        Assert.Equal(["00:00–01:30", "07:00–12:30", "17:00–22:30"], Samples.Texts(OutageDataUaParser.FactRanges(document.RootElement, "23.1", Samples.Day)));
        Assert.Equal(["00:00–03:30", "09:00–15:30", "19:00–23:59"], Samples.Texts(OutageDataUaParser.FactRanges(document.RootElement, "1.1", Samples.Day)));
        Assert.Null(OutageDataUaParser.FactRanges(document.RootElement, "23.1", Samples.Day.AddDays(1)));
        Assert.Null(OutageDataUaParser.FactRanges(document.RootElement, "99.1", Samples.Day));
    }

    [Fact]
    public void PresetRanges_ByWeekday()
    {
        using var document = Sample();

        Assert.Empty(OutageDataUaParser.PresetRanges(document.RootElement, "23.1", Samples.Day)!);   // у шаблоні на середу — світло є весь день
        Assert.Null(OutageDataUaParser.PresetRanges(document.RootElement, "99.1", Samples.Day));
    }

    [Fact]
    public void HoursToRanges_HalfHoursAndMaybe()
    {
        using var oneBased = JsonDocument.Parse("""{"1":"second","2":"no","3":"first","10":"maybe","11":"msecond","24":"no"}""");
        using var zeroBased = JsonDocument.Parse("""{"0":"yes","8":"mfirst","9":"yes"}""");

        Assert.Equal(["00:30–02:30", "09:00–10:00", "10:30–11:00", "23:00–23:59"], Samples.Texts(OutageDataUaParser.HoursToRanges(oneBased.RootElement)));
        Assert.Equal(["08:00–08:30"], Samples.Texts(OutageDataUaParser.HoursToRanges(zeroBased.RootElement)));
    }
}

// Провайдер цілком, з підміненим HTTP: пошук адреси, ланцюжок YASNO → outage-data-ua, захист від ботів.
public class YasnoOutageProviderTests
{
    private const string OdaUrl = "https://raw.githubusercontent.com/test/outage-data-ua/main/data/kyiv.json";
    private static readonly OutageAddress Khreshchatyk = new(1, "Київ", "вулиця Хрещатик", "36");

    private static YasnoOutageProvider Provider(FakeHttp http) =>
        new(new HttpClient(http), new OutageFeedCache(), new YasnoOptions([OdaUrl]));

    [Fact]
    public async Task FindGroup_StreetHouseGroup()
    {
        var http = new FakeHttp()
            .On("/streets?", Samples.Read("yasno-streets.json"))
            .On("/houses?", Samples.Read("yasno-houses.json"))
            .On("/group?", Samples.Read("yasno-group.json"));

        Assert.Equal("23.1", await Provider(http).FindGroup(Khreshchatyk, CancellationToken.None));
        Assert.Contains(http.Requests, r => r.Contains("query=%D1%85%D1%80%D0%B5%D1%89%D0%B0%D1%82%D0%B8%D0%BA"));   // «хрещатик», UTF-8
        Assert.Contains(http.Requests, r => r.Contains("streetId=906&houseId=42028"));
    }

    [Fact]
    public async Task FindGroup_CutStreetList_TriesNextWord()
    {
        // На «миколи» — 20 вулиць без потрібної (відповідь обрізана), на «бажана» — потрібна.
        var many = "[" + string.Join(",", Enumerable.Range(1, 20).Select(i => $"{{\"id\":{i},\"value\":\"вул. Миколи Інша{i}\"}}")) + "]";
        var http = new FakeHttp()
            .On("query=%D0%BC%D0%B8%D0%BA%D0%BE%D0%BB%D0%B8", many)                                     // «миколи»
            .On("query=%D0%B1%D0%B0%D0%B6%D0%B0%D0%BD%D0%B0", "[{\"id\":500,\"value\":\"просп. Бажана Миколи\"}]")   // «бажана»
            .On("/houses?", "[{\"id\":7,\"value\":\"8\"}]")
            .On("/group?", "{\"group\":12,\"subgroup\":1}");

        Assert.Equal("12.1", await Provider(http).FindGroup(new OutageAddress(1, "Київ", "проспект Миколи Бажана", "8"), CancellationToken.None));
    }

    [Fact]
    public async Task FindGroup_UnknownStreet_AddressNotFound()
    {
        var http = new FakeHttp().On("/streets?", "[]");

        var error = await Assert.ThrowsAsync<OutageProviderException>(() => Provider(http).FindGroup(Khreshchatyk, CancellationToken.None));

        Assert.True(error.AddressNotFound);
        Assert.Contains("не знайшов вулицю «вулиця Хрещатик»", error.Message);
    }

    [Fact]
    public async Task FindGroup_UnknownHouse_404EntryNotFound()
    {
        var http = new FakeHttp()
            .On("/streets?", Samples.Read("yasno-streets.json"))
            .On("/houses?", Samples.Read("yasno-not-found.json"), HttpStatusCode.NotFound);

        var error = await Assert.ThrowsAsync<OutageProviderException>(() =>
            Provider(http).FindGroup(Khreshchatyk with { House = "999" }, CancellationToken.None));

        Assert.True(error.AddressNotFound);
        Assert.Contains("будинок 999", error.Message);
    }

    [Fact]
    public async Task GroupOutages_FromYasno()
    {
        var date = KyivClock.Today;
        var http = new FakeHttp().On("/planned-outages", Planned(date, "ScheduleApplies"));

        var outages = await Provider(http).GetGroupOutages("23.1", date, CancellationToken.None);

        Assert.Equal(("Yasno", (string?)null), (outages.Source, outages.Note));
        Assert.Equal(["10:00–12:30"], Samples.Texts(outages.Ranges));
    }

    [Fact]
    public async Task GroupOutages_YasnoBotProtection_FallsBackToOutageDataUa_WithoutRetrying()
    {
        var date = KyivClock.Today;
        var http = new FakeHttp()
            .On("/planned-outages", "<html><script>challenge()</script></html>", HttpStatusCode.Forbidden, "text/html")
            .On(OdaUrl, OutageData(DateTime.UtcNow.AddHours(-1), date));
        var provider = Provider(http);

        var outages = await provider.GetGroupOutages("23.1", date, CancellationToken.None);

        Assert.Equal("OutageDataUa", outages.Source);
        Assert.Equal(["08:00–09:30"], Samples.Texts(outages.Ranges));
        Assert.Contains("захист від ботів", outages.Note);

        // Пошук адреси теж не йде в YASNO 15 хв — одразу «не оновлено», без нового запиту.
        var count = http.Requests.Count;
        var error = await Assert.ThrowsAsync<OutageProviderException>(() => provider.FindGroup(Khreshchatyk, CancellationToken.None));
        Assert.True(error.PortalBlocked);
        Assert.Equal(count, http.Requests.Count);
    }

    [Fact]
    public async Task GroupOutages_WaitingAndStaleFile_Fails()
    {
        var date = KyivClock.Today;
        var http = new FakeHttp()
            .On("/planned-outages", Planned(date, "WaitingForSchedule"))
            .On(OdaUrl, OutageData(DateTime.UtcNow.AddDays(-5), date));

        var error = await Assert.ThrowsAsync<OutageProviderException>(() => Provider(http).GetGroupOutages("23.1", date, CancellationToken.None));

        Assert.Contains("ще не затвердив", error.Message);
        Assert.Contains("застарілі", error.Message);
    }

    [Fact]
    public async Task GroupOutages_NoFactForDate_UsesPreset()
    {
        var date = KyivClock.Today.AddDays(3);
        var http = new FakeHttp()
            .On("/planned-outages", Planned(KyivClock.Today, "ScheduleApplies"))
            .On(OdaUrl, OutageData(DateTime.UtcNow.AddHours(-1), KyivClock.Today));

        var outages = await Provider(http).GetGroupOutages("23.1", date, CancellationToken.None);

        Assert.Equal("OutageDataUaPreset", outages.Source);
        Assert.True(outages.Tentative);
        Assert.Equal(["13:00–14:00"], Samples.Texts(outages.Ranges));
        Assert.Contains("тижневий шаблон", outages.Note);
    }

    private static string Planned(DateOnly date, string status) =>
        """{"23.1": {"today": {"slots": [{"start": 600, "end": 750, "type": "Definite"}], "date": """
        + $"\"{date:yyyy-MM-dd}T00:00:00+02:00\", \"status\": \"{status}\"" + "}}}";

    // Файл outage-data-ua: fact на одну дату (08:00–09:30), preset — 13:00–14:00 щодня.
    private static string OutageData(DateTime updatedUtc, DateOnly factDate)
    {
        var update = KyivClock.FromUtc(updatedUtc).ToString("dd.MM.yyyy HH:mm");
        var midnight = new DateTimeOffset(KyivClock.ToUtc(factDate, TimeOnly.MinValue), TimeSpan.Zero).ToUnixTimeSeconds();
        var week = string.Join(",", Enumerable.Range(1, 7).Select(d => $"\"{d}\": {{\"14\": \"no\"}}"));
        return "{\"fact\": {\"update\": \"" + update + "\", \"data\": {\"" + midnight + "\": {\"GPV23.1\": {\"9\": \"no\", \"10\": \"first\"}}}},"
               + " \"preset\": {\"data\": {\"GPV23.1\": {" + week + "}}}}";
    }

    private class FakeHttp : HttpMessageHandler
    {
        private readonly List<(string Part, string Body, HttpStatusCode Status, string MediaType)> _routes = [];
        public List<string> Requests { get; } = [];

        public FakeHttp On(string urlPart, string body, HttpStatusCode status = HttpStatusCode.OK, string mediaType = "application/json")
        {
            _routes.Add((urlPart, body, status, mediaType));
            return this;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri!.AbsoluteUri;
            Requests.Add(url);
            var route = _routes.FirstOrDefault(r => url.Contains(r.Part));
            return Task.FromResult(route.Body == null
                ? new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent("404: Not Found") }
                : new HttpResponseMessage(route.Status) { Content = new StringContent(route.Body, Encoding.UTF8, route.MediaType) });
        }
    }
}

// Сервіс з груповим провайдером: черга в Addresses (раз на тиждень), джерело, «не оновлено» для незнайденої адреси.
public class OutageScheduleServiceGroupTests
{
    private readonly TestDbContext _db = TestData.CreateDb();
    private readonly DateOnly _date = KyivClock.Today.AddDays(1);

    private OutageScheduleService Service(IOutageProvider provider) =>
        new(_db, new FakeCurrentUser { BusinessId = TestData.BusinessA }, provider);

    [Fact]
    public async Task Refresh_SavesGroupAndSchedule_GroupCheckedWeekly()
    {
        var provider = new FakeGroupProvider();

        var first = await Service(provider).Refresh(_date, CancellationToken.None).Ok();

        var address = Assert.Single(first.Day.Addresses);
        Assert.Equal(("23.1", "Yasno", (string?)null), (address.Group, address.Source, address.CheckError));
        Assert.Equal("Yasno", Assert.Single(address.Outages).Source);

        // Через 4 год графік питаємо знову, а чергу — ні (перевірена менш ніж тиждень тому).
        var entity = _db.Addresses.Single(a => a.Id == 1);
        entity.OutagesCheckedAt = DateTime.UtcNow.AddHours(-4);
        await Service(provider).Refresh(_date, CancellationToken.None).Ok();
        Assert.Equal((1, 2), (provider.FindCalls, provider.ScheduleCalls));

        // Через 8 днів — перевіряємо й чергу.
        entity.OutagesCheckedAt = DateTime.UtcNow.AddHours(-4);
        entity.OutageGroupCheckedAt = DateTime.UtcNow.AddDays(-8);
        await Service(provider).Refresh(_date, CancellationToken.None).Ok();
        Assert.Equal((2, 3), (provider.FindCalls, provider.ScheduleCalls));
    }

    [Fact]
    public async Task Refresh_AddressNotFound_NotUpdatedWithReason_GroupCleared()
    {
        _db.Addresses.Single(a => a.Id == 1).OutageGroup = "5.1";   // стара черга без дати перевірки
        await _db.SaveChangesAsync();
        var provider = new FakeGroupProvider { FindError = new OutageProviderException("YASNO не знайшов вулицю «вулиця Хрещатик»", addressNotFound: true) };

        var result = await Service(provider).Refresh(_date, CancellationToken.None).Ok();

        var address = Assert.Single(result.Day.Addresses);
        Assert.Equal(1, result.NotUpdated);
        Assert.Null(address.Group);
        Assert.Equal("не оновлено: YASNO не знайшов вулицю «вулиця Хрещатик»; показано демо-графік", address.CheckError);
        Assert.Equal(0, provider.ScheduleCalls);
    }

    [Fact]
    public async Task Refresh_GroupCheckFailed_UsesSavedGroup_AndReportsFallback()
    {
        var entity = _db.Addresses.Single(a => a.Id == 1);
        entity.OutageGroup = "7.1";
        entity.OutageGroupCheckedAt = DateTime.UtcNow.AddDays(-30);
        await _db.SaveChangesAsync();
        var provider = new FakeGroupProvider
        {
            FindError = new OutageProviderException("YASNO не відповів вчасно"),
            Result = new GroupOutages([new TimeRange(new TimeOnly(8, 0), new TimeOnly(9, 0))], "OutageDataUa", "YASNO недоступний — графік узято з outage-data-ua"),
        };

        var result = await Service(provider).Refresh(_date, CancellationToken.None).Ok();

        var address = Assert.Single(result.Day.Addresses);
        Assert.Equal(("7.1", "OutageDataUa", (string?)null), (address.Group, address.Source, address.CheckError));
        Assert.Equal("7.1", provider.LastGroup);
        Assert.Contains(result.Messages, m => m.Contains("взято збережену") && m.Contains("outage-data-ua"));
    }

    [Fact]
    public async Task Refresh_TentativeSchedule_SavedButNotUpdated()
    {
        var provider = new FakeGroupProvider { Result = new GroupOutages([], "OutageDataUaPreset", "YASNO ще не затвердив графік — узято тижневий шаблон", Tentative: true) };

        var result = await Service(provider).Refresh(_date, CancellationToken.None).Ok();

        var address = Assert.Single(result.Day.Addresses);
        Assert.Equal((0, 1), (result.Updated, result.NotUpdated));
        Assert.Equal("не оновлено: YASNO ще не затвердив графік — узято тижневий шаблон", address.CheckError);
        Assert.Empty(address.Outages);   // шаблон каже «світло є» — демо не підставляємо, але адреса з попередженням

        // Наступне оновлення перепитує (кеш 3 год не діє для «не оновлено»).
        await Service(provider).Refresh(_date, CancellationToken.None).Ok();
        Assert.Equal(2, provider.ScheduleCalls);
    }

    [Fact]
    public async Task Refresh_ReplacesOtherAutomaticSources_KeepsManual()
    {
        _db.OutageSchedules.AddRange(
            new() { AddressId = 1, OutageDate = _date, OffFrom = new TimeOnly(10, 0), OffTo = new TimeOnly(12, 0), Source = "Dtek" },
            new() { AddressId = 1, OutageDate = _date, OffFrom = new TimeOnly(18, 0), OffTo = new TimeOnly(19, 0), Source = "Manual" });
        await _db.SaveChangesAsync();
        var provider = new FakeGroupProvider
        {
            Result = new GroupOutages([new TimeRange(new TimeOnly(10, 0), new TimeOnly(11, 0)), new TimeRange(new TimeOnly(18, 0), new TimeOnly(20, 0))], "Yasno"),
        };

        var result = await Service(provider).Refresh(_date, CancellationToken.None).Ok();

        // Dtek замінено, ручний лишився; YASNO-проміжок з тим самим початком, що й ручний, не дублюється.
        Assert.Equal(["10:00 Yasno", "18:00 Manual"], Assert.Single(result.Day.Addresses).Outages.Select(o => $"{o.From:HH\\:mm} {o.Source}"));
    }

    private class FakeGroupProvider : IOutageProvider, IOutageGroupProvider
    {
        public OutageProviderException? FindError { get; init; }
        public GroupOutages Result { get; init; } = new([new TimeRange(new TimeOnly(10, 0), new TimeOnly(12, 0))], "Yasno");
        public int FindCalls { get; private set; }
        public int ScheduleCalls { get; private set; }
        public string? LastGroup { get; private set; }
        public string Source => "Yasno";

        public Task<List<TimeRange>?> GetOutages(OutageAddress address, DateOnly date, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Сервіс має питати груповий провайдер через FindGroup / GetGroupOutages");

        public Task<string> FindGroup(OutageAddress address, CancellationToken cancellationToken)
        {
            FindCalls++;
            return FindError != null ? throw FindError : Task.FromResult("23.1");
        }

        public Task<GroupOutages> GetGroupOutages(string group, DateOnly date, CancellationToken cancellationToken)
        {
            ScheduleCalls++;
            LastGroup = group;
            return Task.FromResult(Result);
        }
    }
}
