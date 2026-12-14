using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using RouteUa.Application.Dtos.RoadEvents;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Services.RoadEvents;
using RouteUa.Domain.Constants;
using RouteUa.Domain.Entities;
using RouteUa.Tests.TestHelpers;

namespace RouteUa.Tests.RoadEvents;

// Конвеєр «пост → фільтр → ШІ → подія» на БД у пам'яті з підробленими Telegram і ШІ.
public class TelegramIngestServiceTests
{
    private const int PasstransId = 1, NewsId = 2;
    private static readonly DateTime Morning = new(2026, 12, 7, 8, 0, 0, DateTimeKind.Utc);

    private readonly TestDbContext _db = new();
    private readonly FakeTelegramReader _reader = new();
    private readonly FakeAiClient _ai = new();

    public TelegramIngestServiceTests()
    {
        _db.RoadEventTypes.AddRange(new RoadEventType { Code = "accident", Name = "ДТП" }, new RoadEventType { Code = "jam", Name = "Затор" });
        _db.KeyLocations.Add(new KeyLocation { Id = 5, Name = "Дарницький міст", Kind = "Bridge", Latitude = 50.412m, Longitude = 30.589m, Aliases = "Дарницький" });
        _db.TelegramChannels.AddRange(
            new TelegramChannel { Id = PasstransId, Username = "kyivpasstrans", IsActive = true, UseKeywordFilter = false, LastMessageId = 100 },
            new TelegramChannel { Id = NewsId, Username = "kievreal1", IsActive = true, UseKeywordFilter = true, LastMessageId = 100 });
        _db.SaveChanges();
    }

    private TelegramIngestService Service() => new(_db, _reader, _ai, new NoGeocoder(), NullLogger<TelegramIngestService>.Instance);

    private const string AccidentJson =
        """{"relevant":true,"type":"accident","location":"Дарницький міст","severity":"medium","until":null,"confidence":0.9}""";

    [Fact]
    public async Task NewsChannel_PostWithoutKeywords_SkippedAndNotSentToAi()
    {
        _reader.Posts["kievreal1"] = [Message(101, "Оголошено повітряну тривогу")];

        var result = await Service().PollAll(CancellationToken.None).Ok();

        Assert.Equal(1, result.Skipped);
        Assert.Equal(0, _ai.Calls);
        Assert.Equal(TelegramPostStatuses.Skipped, (await _db.TelegramPosts.SingleAsync()).Status);
        Assert.Equal(101, (await _db.TelegramChannels.FindAsync(NewsId))!.LastMessageId);
    }

    [Fact]
    public async Task PasstransChannel_NoFilter_EventCreatedAndLinkedToBridge()
    {
        _reader.Posts["kyivpasstrans"] = [Message(101, "Обмеження руху тролейбусів біля Дарницького мосту через ДТП")];
        _ai.Reply = AccidentJson;

        var result = await Service().PollAll(CancellationToken.None).Ok();

        Assert.Equal(1, result.EventsCreated);
        var roadEvent = await _db.RoadEvents.Include(e => e.TelegramPost).SingleAsync();
        Assert.Equal((5, RoadEventStatuses.New, RoadEventSeverities.Medium), (roadEvent.KeyLocationId!.Value, roadEvent.Status, roadEvent.Severity));
        Assert.Equal(50.412m, roadEvent.Latitude);
        Assert.Equal("https://t.me/test/101", roadEvent.TelegramPost!.Url);
    }

    [Fact]
    public async Task SameBridgeAndTypeWithinHour_SecondPostIsDuplicate()
    {
        _reader.Posts["kyivpasstrans"] = [Message(101, "ДТП на Дарницькому мосту")];
        _reader.Posts["kievreal1"] = [Message(201, "ДТП на Дарницькому мосту, пробка", minutesLater: 30)];
        _ai.Reply = AccidentJson;

        var result = await Service().PollAll(CancellationToken.None).Ok();

        Assert.Equal((1, 1), (result.EventsCreated, result.Duplicates));
        Assert.Single(_db.RoadEvents);
        Assert.Contains("дубль події", result.Posts.Single(p => p.IsDuplicate).Note);
    }

    [Fact]
    public async Task WithoutAiKey_PostSavedAsFailed()
    {
        _reader.Posts["kyivpasstrans"] = [Message(101, "ДТП на Дарницькому мосту")];
        _ai.IsConfigured = false;

        var result = await Service().PollAll(CancellationToken.None).Ok();

        Assert.Equal(1, result.Failed);
        Assert.Contains("GROQ_API_KEY", (await _db.TelegramPosts.SingleAsync()).StatusNote);
        Assert.Empty(_db.RoadEvents);
    }

    [Fact]
    public async Task InvalidAiJson_PostFailedWithReason()
    {
        _reader.Posts["kyivpasstrans"] = [Message(101, "ДТП на Дарницькому мосту")];
        _ai.Reply = """{"relevant":true,"type":"meteor"}""";

        await Service().PollAll(CancellationToken.None).Ok();

        var post = await _db.TelegramPosts.SingleAsync();
        Assert.Equal(TelegramPostStatuses.Failed, post.Status);
        Assert.Contains("не за схемою", post.StatusNote);
    }

    [Fact]
    public async Task OnlyPostsAfterLastMessageId_FirstReadLimited()
    {
        var channel = (await _db.TelegramChannels.FindAsync(PasstransId))!;
        channel.LastMessageId = null;   // канал читаємо вперше
        await _db.SaveChangesAsync();
        _reader.Posts["kyivpasstrans"] = Enumerable.Range(1, 8).Select(i => Message(100 + i, $"пост {i}")).ToList();
        _reader.Posts["kievreal1"] = [Message(100, "старий пост ДТП")];   // уже прочитаний (LastMessageId = 100)
        _ai.Reply = """{"relevant":false}""";

        var result = await Service().PollAll(CancellationToken.None).Ok();

        Assert.Equal(TelegramIngestService.FirstReadMaxPosts, result.NewPosts);
        Assert.Equal([104L, 105L, 106L, 107L, 108L], _db.TelegramPosts.Select(p => p.MessageId).OrderBy(id => id));
    }

    [Fact]
    public async Task TestPost_GoesThroughSamePipeline()
    {
        _ai.Reply = AccidentJson;

        var skipped = await Service().ProcessTestPost(new TestPostDto { ChannelId = NewsId, Text = "Сьогодні сонячно" }, CancellationToken.None).Ok();
        var created = await Service().ProcessTestPost(new TestPostDto { ChannelId = NewsId, Text = "ДТП на Дарницькому мосту" }, CancellationToken.None).Ok();

        Assert.Equal(TelegramPostStatuses.Skipped, skipped.Status);
        Assert.NotNull(created.RoadEventId);
        Assert.True(created.MessageId < 0);
        Assert.Equal(100, (await _db.TelegramChannels.FindAsync(NewsId))!.LastMessageId);   // справжня позиція каналу не зсунулась
    }

    // Фоновий сервіс прочитав пости першим — «Оновити зараз» усе одно їх показує.
    [Fact]
    public async Task PollAll_ShowsPostsReadByBackgroundInLastMinutes()
    {
        _reader.Posts["kievreal1"] = [Message(101, "Оголошено повітряну тривогу"), Message(102, "Погода на завтра")];
        await Service().PollAll(CancellationToken.None).Ok();

        var result = await Service().PollAll(CancellationToken.None).Ok();

        Assert.Equal((0, 2), (result.NewPosts, result.Recent.Count));
    }

    // ШІ впевнений на 0,9: поріг 0,8 → подія одразу «Підтверджена»; поріг 0,95 → «Нова»; вимкнено → «Нова».
    [Theory]
    [InlineData(true, 0.8, RoadEventStatuses.Confirmed)]
    [InlineData(true, 0.95, RoadEventStatuses.New)]
    [InlineData(false, 0.5, RoadEventStatuses.New)]
    public async Task AutoConfirm_DependsOnSettingAndConfidence(bool enabled, double minConfidence, string expected)
    {
        _db.Businesses.Add(new Business
        {
            Name = "Чиста вода", DepotAddress = "склад", IsActive = true, AutoConfirmRoadEvents = enabled, AutoConfirmMinConfidence = (decimal)minConfidence,
        });
        await _db.SaveChangesAsync();
        _ai.Reply = AccidentJson;

        await Service().ProcessTestPost(new TestPostDto { ChannelId = NewsId, Text = "ДТП на Дарницькому мосту" }, CancellationToken.None).Ok();

        var roadEvent = await _db.RoadEvents.SingleAsync();
        Assert.Equal((expected, expected == RoadEventStatuses.Confirmed), (roadEvent.Status, roadEvent.AutoConfirmed));
    }

    // ШІ впевнений, але місця немає ні в довіднику, ні на карті — вирішує диспетчер.
    [Fact]
    public async Task AutoConfirm_WithoutKnownPlace_StaysNew()
    {
        _db.Businesses.Add(new Business { Name = "Чиста вода", DepotAddress = "склад", IsActive = true, AutoConfirmRoadEvents = true, AutoConfirmMinConfidence = 0.5m });
        await _db.SaveChangesAsync();
        _ai.Reply = AccidentJson.Replace("Дарницький міст", "біля старої пошти");

        await Service().ProcessTestPost(new TestPostDto { ChannelId = NewsId, Text = "ДТП біля старої пошти, міст вільний" }, CancellationToken.None).Ok();

        Assert.Equal(RoadEventStatuses.New, (await _db.RoadEvents.SingleAsync()).Status);
    }

    private static TelegramMessage Message(long id, string text, int minutesLater = 0) =>
        new(id, text, Morning.AddMinutes(minutesLater), $"https://t.me/test/{id}");

    private class FakeTelegramReader : ITelegramReader
    {
        public Dictionary<string, List<TelegramMessage>> Posts { get; } = [];

        public Task<IReadOnlyList<TelegramMessage>> ReadLatest(string channelUsername, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<TelegramMessage>>(Posts.GetValueOrDefault(channelUsername) ?? []);
    }

    private class FakeAiClient : IAiClient
    {
        public bool IsConfigured { get; set; } = true;
        public string Reply { get; set; } = """{"relevant":false}""";
        public int Calls { get; private set; }

        public Task<string> Complete(string systemPrompt, string userMessage, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(Reply);
        }
    }

    private class NoGeocoder : IGeocoder
    {
        public Task<GeocodeResult?> Geocode(string city, string street, string house, CancellationToken cancellationToken) => Task.FromResult<GeocodeResult?>(null);
        public Task<GeocodeResult?> GeocodePlace(string place, CancellationToken cancellationToken) => Task.FromResult<GeocodeResult?>(null);
    }
}
