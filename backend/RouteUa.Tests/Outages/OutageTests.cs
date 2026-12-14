using RouteUa.Application.Dtos.Outages;
using RouteUa.Application.Exceptions;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Outages;
using RouteUa.Application.Planning;
using RouteUa.Application.Services;
using RouteUa.Application.Services.Outages;
using RouteUa.Domain.Entities;
using RouteUa.Infrastructure.Integrations;
using RouteUa.Tests.TestHelpers;

namespace RouteUa.Tests.Outages;

// Розбір відповідей порталу ДТЕК (формат — як у github.com/aavdberg/ha-dtek).
public class DtekResponseParserTests
{
    // Саме таку сторінку портал dtek-kem.com.ua віддає автоматичним запитам (перевірка Incapsula).
    private const string IncapsulaPage =
        "<html>\n<head>\n<META NAME=\"robots\" CONTENT=\"noindex,nofollow\">\n<script src=\"/_Incapsula_Resource?SWJIYLWA=5074a744\">\n</script>\n<body>\n</body></html>";

    [Fact]
    public void IsBotChallenge_IncapsulaPage() => Assert.True(DtekResponseParser.IsBotChallenge(IncapsulaPage));

    [Fact]
    public void RealPage_HasCsrfToken_NotChallenge()
    {
        const string html = "<html><head><meta name=\"csrf-token\" content=\"abc123\"><script src=\"/_Incapsula_Resource?x=1\"></script></head></html>";

        Assert.False(DtekResponseParser.IsBotChallenge(html));
        Assert.Equal("abc123", DtekResponseParser.CsrfToken(html));
    }

    [Theory]
    [InlineData("вулиця Анни Ахматової", "вул. Анни Ахматової")]
    [InlineData("проспект Голосіївський", "просп. Голосіївський")]
    [InlineData("Харківське шосе", "Харківське шосе")]
    public void StreetName_UsesPortalAbbreviations(string street, string expected) =>
        Assert.Equal(expected, DtekResponseParser.StreetName(street));

    private const string HomeNumJson = """
        {"result": true, "data": {
          "13": {"sub_type": "Стабілізаційне відключення", "start_date": "08:00 07.12.2026", "end_date": "12:30 07.12.2026", "type": "2", "sub_type_reason": ["GPV2.1"]},
          "15А": {"sub_type": "", "start_date": "22:00 06.12.2026", "end_date": "03:00 08.12.2026", "type": "1"},
          "17": {"sub_type": "", "start_date": "", "end_date": "", "type": ""}
        }}
        """;

    [Fact]
    public void ParseHouseOutages_OutageOfHouse()
    {
        var ranges = DtekResponseParser.ParseHouseOutages(HomeNumJson, "13", new DateOnly(2026, 12, 7));

        Assert.Equal(["08:00–12:30"], ranges!.Select(r => r.ToString()));
    }

    [Fact]
    public void ParseHouseOutages_MultiDayOutage_ClippedToDate() =>
        Assert.Equal(["00:00–23:59"], DtekResponseParser.ParseHouseOutages(HomeNumJson, "15 а", new DateOnly(2026, 12, 7))!.Select(r => r.ToString()));

    [Fact]
    public void ParseHouseOutages_NoOutageOrUnknownHouse()
    {
        Assert.Empty(DtekResponseParser.ParseHouseOutages(HomeNumJson, "17", new DateOnly(2026, 12, 7))!);
        Assert.Empty(DtekResponseParser.ParseHouseOutages(HomeNumJson, "13", new DateOnly(2026, 12, 9))!);   // інший день
        Assert.Null(DtekResponseParser.ParseHouseOutages(HomeNumJson, "99", new DateOnly(2026, 12, 7)));
    }
}

public class DemoOutageScheduleTests
{
    [Fact]
    public void For_IsDeterministicAndWithinDay()
    {
        var date = new DateOnly(2026, 12, 7);
        for (var addressId = 1; addressId <= 50; addressId++)
        {
            var ranges = DemoOutageSchedule.For(addressId, date);
            Assert.Equal(ranges, DemoOutageSchedule.For(addressId, date));
            Assert.All(ranges, r => Assert.True(r.From >= new TimeOnly(6, 0) && r.To <= new TimeOnly(22, 0) && r.From < r.To));
            Assert.True(ranges.Count <= 2);
        }
    }
}

// Сервіс графіків: кеш на 3 год, запасний варіант при збої провайдера, ручне введення.
public class OutageScheduleServiceTests
{
    private readonly TestDbContext _db = TestData.CreateDb();
    private readonly DateOnly _date = KyivClock.Today.AddDays(1);   // у TestData замовлення бізнесу А — на завтра, адреса 1

    private OutageScheduleService Service(IOutageProvider provider) =>
        new(_db, new FakeCurrentUser { BusinessId = TestData.BusinessA }, provider);

    [Fact]
    public async Task Refresh_Success_SavesDtekRangesAndCachesForThreeHours()
    {
        var provider = new FakeProvider { Ranges = [new TimeRange(new TimeOnly(10, 0), new TimeOnly(14, 0))] };

        var first = await Service(provider).Refresh(_date, CancellationToken.None).Ok();
        var second = await Service(provider).Refresh(_date, CancellationToken.None).Ok();

        Assert.Equal((1, 0), (first.Updated, first.FromCache));
        Assert.Equal((0, 1), (second.Updated, second.FromCache));
        Assert.Equal(1, provider.Calls);
        var address = Assert.Single(second.Day.Addresses);
        Assert.Equal("Dtek", Assert.Single(address.Outages).Source);
        Assert.Null(address.CheckError);
    }

    [Fact]
    public async Task Refresh_PortalBlocked_ScheduleUnknown()
    {
        var provider = new FakeProvider { Error = new OutageProviderException("захист Incapsula", portalBlocked: true) };

        var result = await Service(provider).Refresh(_date, CancellationToken.None).Ok();

        Assert.Equal(1, result.NotUpdated);
        var address = Assert.Single(result.Day.Addresses);
        Assert.StartsWith("не оновлено: захист Incapsula", address.CheckError);
        Assert.Empty(address.Outages);   // вигаданий графік не підставляємо
        var status = await Service(provider).GetStatus(_date, CancellationToken.None);
        Assert.Equal((1, 0, 1), (status.Total, status.Fresh, status.Unknown));
    }

    // Перевірка запам'ятовується на дату: сьогоднішня не заважає оновити завтрашній графік.
    [Fact]
    public async Task Refresh_ChecksEachDateSeparately()
    {
        _db.OutageChecks.Add(new OutageCheck { AddressId = 1, OutageDate = _date.AddDays(-1), CheckedAt = DateTime.UtcNow });
        await _db.SaveChangesAsync();
        var provider = new FakeProvider();

        await Service(provider).RefreshAllBusinesses(_date, CancellationToken.None);

        Assert.Equal(1, provider.Calls);
        var status = await Service(provider).GetStatus(_date, CancellationToken.None);
        Assert.Equal((1, 0, 0), (status.Fresh, status.Outdated, status.Unknown));   // відключень немає — і це відомо
    }

    // Перед «Сформувати»: графік до 6 год не чіпаємо, а джерело, яке щойно не відповіло, не перепитуємо.
    [Theory]
    [InlineData(5, null, 0)]
    [InlineData(7, null, 1)]
    [InlineData(0, "не оновлено", 0)]
    [InlineData(1, "не оновлено", 1)]
    public async Task Refresh_Auto_OnlyOutdated(int hoursAgo, string? error, int expectedCalls)
    {
        _db.OutageChecks.Add(new OutageCheck { AddressId = 1, OutageDate = _date, CheckedAt = DateTime.UtcNow.AddHours(-hoursAgo), Error = error });
        await _db.SaveChangesAsync();
        var provider = new FakeProvider();

        await Service(provider).Refresh(_date, CancellationToken.None, auto: true).Ok();

        Assert.Equal(expectedCalls, provider.Calls);
    }

    [Fact]
    public async Task Refresh_Failed_KeepsManualSchedule()
    {
        _db.OutageSchedules.Add(new OutageSchedule { AddressId = 1, OutageDate = _date, OffFrom = new TimeOnly(9, 0), OffTo = new TimeOnly(11, 0), Source = "Manual" });
        await _db.SaveChangesAsync();

        var result = await Service(new FakeProvider { Error = new OutageProviderException("немає зв'язку") }).Refresh(_date, CancellationToken.None).Ok();

        var address = Assert.Single(result.Day.Addresses);
        Assert.Equal("Manual", Assert.Single(address.Outages).Source);
        Assert.Contains("лишено останній відомий графік", address.CheckError);
    }

    [Fact]
    public async Task AddManual_ValidatesAndSaves()
    {
        var service = Service(new ManualOutageProvider());
        var dto = new ManualOutageDto { AddressId = 1, Date = _date, From = new TimeOnly(9, 0), To = new TimeOnly(11, 0) };

        var day = await service.AddManual(dto, CancellationToken.None).Ok();

        Assert.Equal("Manual", Assert.Single(Assert.Single(day.Addresses).Outages).Source);
        await service.AddManual(dto, CancellationToken.None).Refused(409);   // перетин
        await service.AddManual(new ManualOutageDto { AddressId = 1, Date = _date, From = new TimeOnly(12, 0), To = new TimeOnly(11, 0) }, CancellationToken.None).Refused(400);
        await service.Refresh(_date, CancellationToken.None).Refused(400);   // Manual — без автооновлення
    }

    private class FakeProvider : IOutageProvider
    {
        public List<TimeRange> Ranges { get; init; } = [];
        public OutageProviderException? Error { get; init; }
        public int Calls { get; private set; }
        public string Source => "Dtek";

        public Task<List<TimeRange>?> GetOutages(OutageAddress address, DateOnly date, CancellationToken cancellationToken)
        {
            Calls++;
            return Error != null ? throw Error : Task.FromResult<List<TimeRange>?>(Ranges);
        }
    }
}
