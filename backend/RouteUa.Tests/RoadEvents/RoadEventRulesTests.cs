using RouteUa.Application.RoadEvents;
using RouteUa.Domain.Constants;
using RouteUa.Infrastructure.Integrations;

namespace RouteUa.Tests.RoadEvents;

// Розбір HTML сторінки https://t.me/s/<канал> (структура — як у справжньої веб-версії Telegram).
public class TelegramHtmlParserTests
{
    private const string Html = """
        <html><body><section class="tgme_channel_history">
        <div class="tgme_widget_message_wrap"><div class="tgme_widget_message js-widget_message" data-post="kyivpasstrans/22880">
          <div class="tgme_widget_message_text js-message_text" dir="auto"><b>Перекрито рух</b> на мосту Патона<br/><br/>Об'їзд через <a href="https://t.me/x">Дарницький міст</a>.</div>
          <div class="tgme_widget_message_reactions"><span class="tgme_reaction">❤ 14</span></div>
          <div class="tgme_widget_message_info"><span class="tgme_widget_message_meta"><a class="tgme_widget_message_date" href="https://t.me/kyivpasstrans/22880"><time datetime="2026-12-05T14:46:29+00:00" class="time">16:46</time></a></span></div>
        </div></div>
        <div class="tgme_widget_message_wrap"><div class="tgme_widget_message js-widget_message" data-post="kyivpasstrans/22881">
          <div class="tgme_widget_message_photo_wrap"></div>
          <div class="tgme_widget_message_info"><a class="tgme_widget_message_date" href="https://t.me/kyivpasstrans/22881"><time datetime="2026-12-06T05:40:48+00:00">07:40</time></a></div>
        </div></div>
        <div class="tgme_widget_message_wrap"><div class="tgme_widget_message js-widget_message" data-post="kyivpasstrans/22882">
          <div class="tgme_widget_message_text js-message_text">Затор на Північному мосту</div>
          <div class="tgme_widget_message_info"><a class="tgme_widget_message_date" href="https://t.me/kyivpasstrans/22882"><time datetime="2026-12-06T08:00:00+02:00">08:00</time></a></div>
        </div></div>
        </section></body></html>
        """;

    [Fact]
    public void Parse_ReadsIdTextTimeAndUrl()
    {
        var messages = TelegramHtmlParser.Parse(Html);

        Assert.Equal([22880L, 22882L], messages.Select(m => m.MessageId));   // пост лише з фото пропущено
        var first = messages[0];
        Assert.Equal("Перекрито рух на мосту Патона\n\nОб'їзд через Дарницький міст.", first.Text);
        Assert.Equal(new DateTime(2026, 12, 5, 14, 46, 29, DateTimeKind.Utc), first.PostedAtUtc);
        Assert.Equal("https://t.me/kyivpasstrans/22880", first.Url);
        Assert.Equal(new DateTime(2026, 12, 6, 6, 0, 0, DateTimeKind.Utc), messages[1].PostedAtUtc);   // +02:00 → UTC
    }

    [Fact]
    public void Parse_PageWithoutPosts_IsEmpty()
    {
        Assert.Empty(TelegramHtmlParser.Parse("<html><body><div class=\"tgme_page\">Канал</div></body></html>"));
    }
}

// Фільтр ключових слів для новинних каналів.
public class TelegramKeywordsTests
{
    [Theory]
    [InlineData("ДТП на Дарницькому мосту")]
    [InlineData("Біля Лівобережної перекрито рух")]
    [InlineData("Величезні ПРОБКИ на Оболоні")]
    [InlineData("На Набережному шосе рух ускладнено")]
    [InlineData("Аварія на проспекті Бандери")]
    public void Matches_RoadNews(string text) => Assert.True(TelegramKeywords.Matches(text));

    [Theory]
    [InlineData("Київська область — оголошена повітряна тривога")]
    [InlineData("На Оболоні затримали чоловіка")]
    public void Skips_OtherNews(string text) => Assert.False(TelegramKeywords.Matches(text));
}

// Відповідь ШІ: строгий JSON за схемою розділу 5.6.
public class RoadEventExtractionTests
{
    [Fact]
    public void Parse_ValidEvent()
    {
        var result = RoadEventExtraction.Parse("""
            {"relevant": true, "type": "accident", "location": "Дарницький міст", "direction": "на правий берег",
             "severity": "medium", "until": "2026-12-10T18:00", "advice": "об'їзд мостом Патона", "confidence": 0.86}
            """);

        var e = Assert.IsType<ExtractedRoadEvent>(result.Event);
        Assert.Null(result.Error);
        Assert.Equal(("accident", "Дарницький міст", "на правий берег", RoadEventSeverities.Medium), (e.TypeCode, e.Location, e.Direction, e.Severity));
        Assert.Equal(new DateTime(2026, 12, 10, 18, 0, 0), e.UntilLocal);
        Assert.Equal(0.86m, e.Confidence);
    }

    [Fact]
    public void Parse_NotRelevant() => Assert.False(RoadEventExtraction.Parse("""{"relevant": false}""").IsRelevant);

    [Fact]
    public void Parse_CodeFenceAndNullUntil()
    {
        var result = RoadEventExtraction.Parse("```json\n{\"relevant\":true,\"type\":\"jam\",\"location\":\"міст Патона\",\"severity\":\"low\",\"until\":null,\"confidence\":1}\n```");

        Assert.Null(result.Error);
        Assert.Null(result.Event!.UntilLocal);
    }

    [Theory]
    [InlineData("не json", "не JSON")]
    [InlineData("""{"type":"jam"}""", "relevant")]
    [InlineData("""{"relevant":true,"type":"flood","location":"x","severity":"low","confidence":0.5}""", "type")]
    [InlineData("""{"relevant":true,"type":"jam","location":"","severity":"low","confidence":0.5}""", "location")]
    [InlineData("""{"relevant":true,"type":"jam","location":"x","severity":"critical","confidence":0.5}""", "severity")]
    [InlineData("""{"relevant":true,"type":"jam","location":"x","severity":"low","confidence":1.7}""", "confidence")]
    [InlineData("""{"relevant":true,"type":"jam","location":"x","severity":"low","confidence":0.5,"until":"завтра"}""", "until")]
    public void Parse_InvalidSchema_ReturnsError(string reply, string expectedInError)
    {
        var result = RoadEventExtraction.Parse(reply);

        Assert.Null(result.Event);
        Assert.Contains(expectedInError, result.Error);
    }
}

// Прив'язка назви місця з поста до довідника мостів (назви й Aliases — як у schema.sql).
public class KeyLocationMatcherTests
{
    private static readonly List<KeyLocationRef> Bridges =
    [
        new(1, "Північний міст", "Bridge", "Московський міст;Північний"),
        new(2, "Подільсько-Воскресенський міст", "Bridge", "Подільський міст;Подільсько-Воскресенський"),
        new(3, "міст Метро", "Bridge", "Метро міст;мост Метро"),
        new(4, "міст Патона", "Bridge", "Патона;мост Патона"),
        new(5, "Дарницький міст", "Bridge", "Дарницький"),
        new(6, "Південний міст", "Bridge", "Південний"),
    ];

    [Theory]
    [InlineData("на Дарницькому мосту", 5)]
    [InlineData("міст Патона", 4)]
    [InlineData("мост Патона", 4)]
    [InlineData("Подільсько-Воскресенський міст", 2)]
    [InlineData("Подільському мосту", 2)]
    [InlineData("Північному мосту", 1)]
    [InlineData("Південному мості", 6)]
    [InlineData("Московський міст", 1)]
    public void Match_FindsBridge(string location, int expectedId) =>
        Assert.Equal(expectedId, KeyLocationMatcher.Match(location, Bridges)?.Id);

    [Theory]
    [InlineData("станція метро Лівобережна")]   // без слова «міст» — не міст Метро
    [InlineData("вулиця Хрещатик")]
    public void Match_NoBridge(string location) => Assert.Null(KeyLocationMatcher.Match(location, Bridges));
}

// Дублі: той самий об'єкт і тип у межах години.
public class RoadEventDuplicatesTests
{
    private static readonly DateTime Noon = new(2026, 12, 7, 10, 0, 0, DateTimeKind.Utc);

    private static RoadEventRef Existing(int? keyLocationId = 5, string type = "accident", int minutesFromNoon = 0,
        string status = RoadEventStatuses.New, string text = "Дарницький міст") =>
        new(7, keyLocationId, text, type, Noon.AddMinutes(minutesFromNoon), status);

    [Fact]
    public void Find_SameBridgeAndTypeWithinHour() =>
        Assert.Equal(7, RoadEventDuplicates.Find(5, "на Дарницькому мосту", "accident", Noon.AddMinutes(40), [Existing()])?.Id);

    [Fact]
    public void Find_MoreThanHourApart_NotDuplicate() =>
        Assert.Null(RoadEventDuplicates.Find(5, "Дарницький міст", "accident", Noon.AddMinutes(61), [Existing()]));

    [Fact]
    public void Find_OtherTypeOrBridge_NotDuplicate()
    {
        Assert.Null(RoadEventDuplicates.Find(5, "Дарницький міст", "jam", Noon, [Existing()]));
        Assert.Null(RoadEventDuplicates.Find(4, "міст Патона", "accident", Noon, [Existing()]));
    }

    [Fact]
    public void Find_RejectedEventIgnored() =>
        Assert.Null(RoadEventDuplicates.Find(5, "Дарницький міст", "accident", Noon, [Existing(status: RoadEventStatuses.Rejected)]));

    [Fact]
    public void Find_WithoutKeyLocation_ComparesText() =>
        Assert.NotNull(RoadEventDuplicates.Find(null, "вулиця Хрещатик", "repair", Noon,
            [Existing(keyLocationId: null, type: "repair", text: "Вулиця Хрещатик")]));
}
