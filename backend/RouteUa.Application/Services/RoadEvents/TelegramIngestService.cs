using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RouteUa.Application.Dtos.RoadEvents;
using RouteUa.Application.Common;
using RouteUa.Application.Exceptions;
using RouteUa.Application.Interfaces;
using RouteUa.Application.RoadEvents;
using RouteUa.Domain.Constants;
using RouteUa.Domain.Entities;

namespace RouteUa.Application.Services.RoadEvents;

// Конвеєр Telegram → дорожні події (розділ 5.6):
// нові пости каналу → фільтр ключових слів (лише для новинних каналів) → ШІ витягує подію за схемою →
// прив'язка місця (довідник мостів → Nominatim → без координат) → перевірка дублів → подія зі статусом «Нова»
// (або одразу «Підтверджена», якщо ввімкнено автопідтвердження, ШІ впевнений і місце розпізнано).
// Той самий конвеєр запускають: фонове читання (TelegramPollingService), кнопка «Оновити зараз» і «Тестовий пост».
public class TelegramIngestService(IAppDbContext db, ITelegramReader reader, IAiClient ai, IGeocoder geocoder, ILogger<TelegramIngestService> logger)
{
    // Перше читання каналу (LastMessageId = NULL): лише кілька останніх постів, щоб не відправляти в ШІ всю стрічку.
    public const int FirstReadMaxPosts = 5;

    private static readonly TimeSpan RecentWindow = TimeSpan.FromMinutes(10);

    // Фонове читання і кнопка можуть збігтися в часі — читаємо канали по черзі.
    private static readonly SemaphoreSlim OneRunAtATime = new(1, 1);

    public async Task<Result<TelegramPollResultDto>> PollAll(CancellationToken cancellationToken)
    {
        if (!await OneRunAtATime.WaitAsync(0, cancellationToken))
            return Refusal.Conflict("Канали саме читаються — спробуйте за хвилину.");
        try
        {
            var startedAt = DateTime.UtcNow;
            var channels = await db.TelegramChannels.Where(c => c.IsActive).OrderBy(c => c.Id).ToListAsync(cancellationToken);
            var posts = new List<PostProcessingDto>();
            var errors = new List<string>();
            foreach (var channel in channels)
            {
                var error = await PollChannel(channel, posts, cancellationToken);
                if (error != null) errors.Add($"@{channel.Username}: {error}");
            }
            if (!ai.IsConfigured && posts.Any(p => p.Status == TelegramPostStatuses.Failed))
                logger.LogWarning("GROQ_API_KEY не задано — пости з Telegram збережено без обробки ШІ");

            return new TelegramPollResultDto(channels.Count, posts.Count,
                posts.Count(p => p.Status == TelegramPostStatuses.Skipped),
                posts.Count(p => p.RoadEventId != null && !p.IsDuplicate),
                posts.Count(p => p.IsDuplicate),
                posts.Count(p => p.Status == TelegramPostStatuses.Irrelevant),
                posts.Count(p => p.Status == TelegramPostStatuses.Failed),
                errors, posts, await RecentPosts(startedAt, cancellationToken));
        }
        finally
        {
            OneRunAtATime.Release();
        }
    }

    // Пости, прочитані фоновим сервісом незадовго до цього запуску (тестові — з від'ємним MessageId — не рахуємо).
    private async Task<List<PostProcessingDto>> RecentPosts(DateTime before, CancellationToken cancellationToken)
    {
        var since = before - RecentWindow;
        var rows = await db.TelegramPosts
            .Where(p => p.MessageId > 0 && p.ProcessedAt >= since && p.ProcessedAt < before)
            .OrderByDescending(p => p.ProcessedAt)
            .Select(p => new
            {
                p.TelegramChannel.Username, p.MessageId, p.Url, p.Status, p.StatusNote, EventId = p.RoadEvents.Select(e => (int?)e.Id).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);
        return rows.Select(p => new PostProcessingDto(p.Username, p.MessageId, p.Url, p.Status, p.StatusNote, p.EventId,
            p.Status == TelegramPostStatuses.Relevant && p.EventId == null)).ToList();
    }

    // Читає один канал. Повертає текст помилки або null.
    private async Task<string?> PollChannel(TelegramChannel channel, List<PostProcessingDto> results, CancellationToken cancellationToken)
    {
        IReadOnlyList<TelegramMessage> messages;
        try
        {
            messages = await reader.ReadLatest(channel.Username, cancellationToken);
            channel.LastError = null;
        }
        catch (TelegramReadException exception)
        {
            logger.LogWarning("Не вдалося прочитати @{Channel}: {Error}", channel.Username, exception.Message);
            channel.LastError = exception.Message.Length > 300 ? exception.Message[..300] : exception.Message;
            channel.LastCheckedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            return exception.Message;
        }
        channel.LastCheckedAt = DateTime.UtcNow;

        var fresh = messages.Where(m => m.MessageId > (channel.LastMessageId ?? 0)).OrderBy(m => m.MessageId).ToList();
        if (channel.LastMessageId == null) fresh = fresh.TakeLast(FirstReadMaxPosts).ToList();

        // Пости, які вже є в БД (наприклад, LastMessageId не встигли зберегти), не дублюємо.
        var ids = fresh.Select(m => m.MessageId).ToList();
        var known = await db.TelegramPosts.Where(p => p.TelegramChannelId == channel.Id && ids.Contains(p.MessageId))
            .Select(p => p.MessageId).ToListAsync(cancellationToken);

        foreach (var message in fresh.Where(m => !known.Contains(m.MessageId)))
        {
            var post = new TelegramPost
            {
                TelegramChannel = channel,
                MessageId = message.MessageId,
                Text = message.Text,
                PostedAt = message.PostedAtUtc,
                Url = message.Url,
                Status = TelegramPostStatuses.New,
            };
            db.TelegramPosts.Add(post);
            results.Add(await Process(post, channel, cancellationToken));
            channel.LastMessageId = message.MessageId;
            await db.SaveChangesAsync(cancellationToken);   // після кожного поста — щоб наступний бачив щойно створені події (дублі)
        }
        await db.SaveChangesAsync(cancellationToken);
        return null;
    }

    // «Тестовий пост»: текст проходить той самий конвеєр, що й пости вибраного каналу (зокрема фільтр ключових слів).
    // MessageId від'ємний — щоб не перетнутися зі справжніми постами і не зсунути LastMessageId.
    public async Task<Result<PostProcessingDto>> ProcessTestPost(TestPostDto dto, CancellationToken cancellationToken)
    {
        var channel = await db.TelegramChannels.FirstOrDefaultAsync(c => c.Id == dto.ChannelId, cancellationToken)
                      ?? throw new NotFoundException("Канал не знайдено.");
        var text = dto.Text.Trim();
        if (text.Length == 0) return Refusal.BadRequest("Введіть текст поста.");

        var post = new TelegramPost
        {
            TelegramChannel = channel,
            MessageId = -DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            Text = text,
            PostedAt = DateTime.UtcNow,
            Url = TestPostUrl,
            Status = TelegramPostStatuses.New,
        };
        db.TelegramPosts.Add(post);
        var result = await Process(post, channel, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return result;
    }

    public const string TestPostUrl = "тестовий пост";

    // Обробка одного поста: ставить йому статус і, якщо це нова подія, додає RoadEvent.
    private async Task<PostProcessingDto> Process(TelegramPost post, TelegramChannel channel, CancellationToken cancellationToken)
    {
        post.ProcessedAt = DateTime.UtcNow;
        if (channel.UseKeywordFilter && !TelegramKeywords.Matches(post.Text))
            return Done(post, TelegramPostStatuses.Skipped, "немає ключових слів — у ШІ не відправляли");

        if (!ai.IsConfigured)
            return Done(post, TelegramPostStatuses.Failed, "ШІ не налаштовано: немає GROQ_API_KEY у .env");

        string reply;
        try
        {
            reply = await ai.Complete(RoadEventExtraction.SystemPrompt,
                RoadEventExtraction.UserMessage(post.Text, KyivClock.FromUtc(post.PostedAt)), cancellationToken);
        }
        catch (AiUnavailableException exception)
        {
            logger.LogWarning("ШІ недоступний для поста {Url}: {Error}", post.Url, exception.Message);
            return Done(post, TelegramPostStatuses.Failed, exception.Message);
        }

        var extraction = RoadEventExtraction.Parse(reply);
        if (extraction.Error != null)
        {
            logger.LogWarning("ШІ відповів не за схемою ({Error}): {Reply}", extraction.Error, reply.Length > 500 ? reply[..500] : reply);
            return Done(post, TelegramPostStatuses.Failed, $"ШІ відповів не за схемою: {extraction.Error}");
        }
        if (extraction.Event is not { } extracted)
            return Done(post, TelegramPostStatuses.Irrelevant, "ШІ: не дорожня подія в Києві");

        return await SaveEvent(post, extracted, cancellationToken);
    }

    private async Task<PostProcessingDto> SaveEvent(TelegramPost post, ExtractedRoadEvent extracted, CancellationToken cancellationToken)
    {
        var keyLocations = await db.KeyLocations
            .Select(k => new { k.Id, k.Name, k.Kind, k.Aliases, k.Latitude, k.Longitude })
            .ToListAsync(cancellationToken);
        var match = KeyLocationMatcher.Match(extracted.Location,
            keyLocations.Select(k => new KeyLocationRef(k.Id, k.Name, k.Kind, k.Aliases)));
        var keyLocation = match == null ? null : keyLocations.First(k => k.Id == match.Id);

        // Дубль: той самий об'єкт і тип у межах години.
        var from = post.PostedAt - RoadEventDuplicates.Window;
        var to = post.PostedAt + RoadEventDuplicates.Window;
        var nearby = await db.RoadEvents.Where(e => e.StartsAt >= from && e.StartsAt <= to)
            .Select(e => new RoadEventRef(e.Id, e.KeyLocationId, e.LocationText, e.RoadEventType.Code, e.StartsAt, e.Status))
            .ToListAsync(cancellationToken);
        if (RoadEventDuplicates.Find(keyLocation?.Id, extracted.Location, extracted.TypeCode, post.PostedAt, nearby) is { } duplicate)
            return Done(post, TelegramPostStatuses.Relevant, $"дубль події №{duplicate.Id} — нову не створено", duplicate.Id, isDuplicate: true);

        // Координати: з довідника, інакше Nominatim, інакше без координат (диспетчер уточнить).
        decimal? latitude = keyLocation?.Latitude, longitude = keyLocation?.Longitude;
        if (keyLocation == null && await geocoder.GeocodePlace(extracted.Location, cancellationToken) is { } place)
            (latitude, longitude) = (place.Latitude, place.Longitude);

        var type = await db.RoadEventTypes.FirstAsync(t => t.Code == extracted.TypeCode, cancellationToken);
        DateTime? endsAt = extracted.UntilLocal is { } until ? KyivClock.ToUtc(DateOnly.FromDateTime(until), TimeOnly.FromDateTime(until)) : null;
        var autoConfirm = latitude != null && await IsAutoConfirmed(extracted.Confidence, cancellationToken);
        var roadEvent = new RoadEvent
        {
            RoadEventType = type,
            KeyLocationId = keyLocation?.Id,
            Latitude = latitude,
            Longitude = longitude,
            LocationText = extracted.Location,
            Direction = extracted.Direction,
            Severity = extracted.Severity,
            StartsAt = post.PostedAt,
            EndsAt = endsAt > post.PostedAt ? endsAt : null,
            Status = autoConfirm ? RoadEventStatuses.Confirmed : RoadEventStatuses.New,
            AutoConfirmed = autoConfirm,
            TelegramPost = post,
            AiConfidence = extracted.Confidence,
            Advice = extracted.Advice,
            CreatedAt = DateTime.UtcNow,
        };
        db.RoadEvents.Add(roadEvent);
        await db.SaveChangesAsync(cancellationToken);

        var where = keyLocation != null ? $"прив'язано до «{keyLocation.Name}»" : latitude != null ? "координати з Nominatim" : "без координат";
        return Done(post, TelegramPostStatuses.Relevant, $"створено подію №{roadEvent.Id} ({where}{(autoConfirm ? ", підтверджено автоматично" : "")})", roadEvent.Id);
    }

    // Чи підтвердити подію без диспетчера. Події спільні для всіх бізнесів платформи (мости в них одні),
    // тож досить, щоб автопідтвердження ввімкнув хоч один бізнес і впевненість ШІ досягла його порогу.
    private Task<bool> IsAutoConfirmed(decimal? confidence, CancellationToken cancellationToken) =>
        db.Businesses.AnyAsync(b => b.IsActive && b.AutoConfirmRoadEvents && confidence >= b.AutoConfirmMinConfidence, cancellationToken);

    private static PostProcessingDto Done(TelegramPost post, string status, string note, int? eventId = null, bool isDuplicate = false)
    {
        post.Status = status;
        post.StatusNote = note.Length > 300 ? note[..300] : note;
        return new PostProcessingDto(post.TelegramChannel.Username, post.MessageId, post.Url, status, post.StatusNote, eventId, isDuplicate);
    }
}
