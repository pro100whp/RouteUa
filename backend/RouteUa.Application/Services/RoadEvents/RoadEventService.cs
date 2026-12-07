using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Dtos.RoadEvents;
using RouteUa.Application.Exceptions;
using RouteUa.Application.Interfaces;
using RouteUa.Domain.Constants;
using RouteUa.Domain.Entities;

namespace RouteUa.Application.Services.RoadEvents;

// Дорожні події: список із фільтром за статусом, модерація (підтвердити/відхилити/завершити), ручне додавання.
// Події спільні для всієї платформи (мости одні для всіх бізнесів), тому без фільтра за BusinessId.
public class RoadEventService(IAppDbContext db, ICurrentUser currentUser)
{
    private const int ListLimit = 200;

    public async Task<List<RoadEventDto>> GetEvents(string? status, CancellationToken cancellationToken)
    {
        if (status != null && !RoadEventStatuses.All.Contains(status))
            throw new BadRequestException($"Невідомий статус «{status}».");
        var events = await WithDetails(db.RoadEvents)
            .Where(e => status == null || e.Status == status)
            .OrderByDescending(e => e.CreatedAt).ThenByDescending(e => e.Id)
            .Take(ListLimit)
            .ToListAsync(cancellationToken);
        return events.Select(ToDto).ToList();
    }

    // Скільки подій чекають модерації — для лічильника в меню.
    public Task<int> CountNew(CancellationToken cancellationToken) =>
        db.RoadEvents.CountAsync(e => e.Status == RoadEventStatuses.New, cancellationToken);

    public async Task<RoadEventDto> GetEvent(int id, CancellationToken cancellationToken) =>
        ToDto(await WithDetails(db.RoadEvents).FirstOrDefaultAsync(e => e.Id == id, cancellationToken)
              ?? throw new NotFoundException("Подію не знайдено."));

    public async Task<RoadEventLookupsDto> GetLookups(CancellationToken cancellationToken)
    {
        var types = await db.RoadEventTypes.OrderBy(t => t.Id).Select(t => new RoadEventTypeDto(t.Code, t.Name)).ToListAsync(cancellationToken);
        var locations = await db.KeyLocations.OrderBy(k => k.Kind).ThenBy(k => k.Name)
            .Select(k => new KeyLocationDto(k.Id, k.Name, k.Kind, k.Latitude, k.Longitude)).ToListAsync(cancellationToken);
        return new RoadEventLookupsDto(types, locations);
    }

    // Ручна подія вводиться диспетчером — він і є модератором, тому одразу «Підтверджена».
    public async Task<RoadEventDto> Create(RoadEventCreateDto dto, CancellationToken cancellationToken)
    {
        var type = await db.RoadEventTypes.FirstOrDefaultAsync(t => t.Code == dto.TypeCode, cancellationToken)
                   ?? throw new BadRequestException("Невідомий тип події.");
        if (!RoadEventSeverities.All.Contains(dto.Severity))
            throw new BadRequestException("Серйозність має бути Low, Medium або High.");

        KeyLocation? keyLocation = null;
        if (dto.KeyLocationId != null)
            keyLocation = await db.KeyLocations.FirstOrDefaultAsync(k => k.Id == dto.KeyLocationId, cancellationToken)
                          ?? throw new BadRequestException("Об'єкт не знайдено в довіднику.");
        else if (dto.Latitude is not { } lat || dto.Longitude is not { } lon)
            throw new BadRequestException("Виберіть міст із довідника або точку на карті.");
        else if (lat is < 50.2m or > 50.6m || lon is < 30.2m or > 30.9m)
            throw new BadRequestException("Точка поза Києвом — виберіть місце на карті міста.");

        var locationText = string.IsNullOrWhiteSpace(dto.LocationText) ? keyLocation?.Name : dto.LocationText.Trim();
        if (locationText == null) throw new BadRequestException("Опишіть місце (наприклад, «вулиця Хрещатик біля Бессарабки»).");

        var startsAt = dto.StartsAt?.ToUniversalTime() ?? DateTime.UtcNow;
        var endsAt = dto.EndsAt?.ToUniversalTime();
        if (endsAt <= startsAt) throw new BadRequestException("Час завершення має бути пізніше за початок.");

        var roadEvent = new RoadEvent
        {
            RoadEventType = type,
            KeyLocation = keyLocation,
            Latitude = keyLocation?.Latitude ?? dto.Latitude,
            Longitude = keyLocation?.Longitude ?? dto.Longitude,
            LocationText = locationText,
            Direction = string.IsNullOrWhiteSpace(dto.Direction) ? null : dto.Direction.Trim(),
            Severity = dto.Severity,
            StartsAt = startsAt,
            EndsAt = endsAt,
            Status = RoadEventStatuses.Confirmed,
            Advice = string.IsNullOrWhiteSpace(dto.Advice) ? null : dto.Advice.Trim(),
            ModeratedByUserId = currentUser.UserId,
            CreatedAt = DateTime.UtcNow,
        };
        db.RoadEvents.Add(roadEvent);
        await db.SaveChangesAsync(cancellationToken);
        return await GetEvent(roadEvent.Id, cancellationToken);
    }

    public Task<RoadEventDto> Confirm(int id, CancellationToken cancellationToken) =>
        ChangeStatus(id, RoadEventStatuses.Confirmed, [RoadEventStatuses.New], "Підтвердити можна лише нову подію.", cancellationToken);

    public Task<RoadEventDto> Reject(int id, CancellationToken cancellationToken) =>
        ChangeStatus(id, RoadEventStatuses.Rejected, [RoadEventStatuses.New, RoadEventStatuses.Confirmed],
            "Відхилити можна лише нову або підтверджену подію.", cancellationToken);

    // Завершити: подія більше не діє — з цього моменту маршрути її не враховують.
    public Task<RoadEventDto> Finish(int id, CancellationToken cancellationToken) =>
        ChangeStatus(id, RoadEventStatuses.Finished, [RoadEventStatuses.Confirmed], "Завершити можна лише підтверджену подію.", cancellationToken);

    private async Task<RoadEventDto> ChangeStatus(int id, string status, string[] allowedFrom, string error, CancellationToken cancellationToken)
    {
        var roadEvent = await db.RoadEvents.FirstOrDefaultAsync(e => e.Id == id, cancellationToken)
                        ?? throw new NotFoundException("Подію не знайдено.");
        if (!allowedFrom.Contains(roadEvent.Status)) throw new ConflictException(error);

        roadEvent.Status = status;
        roadEvent.ModeratedByUserId = currentUser.UserId;
        if (status == RoadEventStatuses.Finished && (roadEvent.EndsAt == null || roadEvent.EndsAt > DateTime.UtcNow))
            roadEvent.EndsAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return await GetEvent(id, cancellationToken);
    }

    private static IQueryable<RoadEvent> WithDetails(IQueryable<RoadEvent> query) =>
        query.Include(e => e.RoadEventType).Include(e => e.KeyLocation).Include(e => e.ModeratedByUser)
            .Include(e => e.TelegramPost).ThenInclude(p => p!.TelegramChannel);

    // Часи в БД — UTC: позначаємо Kind, щоб у JSON був суфікс «Z» і браузер показав київський час.
    public static RoadEventDto ToDto(RoadEvent e) => new(
        e.Id, e.RoadEventType.Code, e.RoadEventType.Name, e.LocationText, e.KeyLocationId, e.KeyLocation?.Name,
        e.Latitude, e.Longitude, e.Direction, e.Severity, Utc(e.StartsAt), e.EndsAt is { } end ? Utc(end) : null,
        e.Status, e.Advice, e.AiConfidence, e.TelegramPost?.TelegramChannel.Username, e.TelegramPost?.Url, e.TelegramPost?.Text,
        e.ModeratedByUser?.FullName, Utc(e.CreatedAt));

    private static DateTime Utc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
