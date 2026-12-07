using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Dtos.Outages;
using RouteUa.Application.Exceptions;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Outages;
using RouteUa.Application.Planning;
using RouteUa.Domain.Constants;
using RouteUa.Domain.Entities;

namespace RouteUa.Application.Services.Outages;

// Графіки відключень (розділ 5.4): кеш у OutageSchedules, оновлення з провайдера (OUTAGE_PROVIDER), ручне введення.
// Якщо провайдер не відповів — лишається останній кеш / ручний графік, а якщо нічого немає — демо-графік; адреса позначається «не оновлено».
public class OutageScheduleService(IAppDbContext db, ICurrentUser currentUser, IOutageProvider provider)
{
    public static readonly TimeSpan RefreshInterval = TimeSpan.FromHours(3);   // не частіше ніж раз на 3 год на адресу
    public const string Dtek = "Dtek", Demo = "Demo", Manual = "Manual";

    public async Task<OutageDayDto> GetDay(DateOnly date, CancellationToken cancellationToken)
    {
        var addresses = await AddressesOfDay(date, cancellationToken);
        var ids = addresses.Select(a => a.Address.Id).ToList();
        var schedules = await db.OutageSchedules.Where(s => s.OutageDate == date && ids.Contains(s.AddressId))
            .OrderBy(s => s.OffFrom).ToListAsync(cancellationToken);

        return new OutageDayDto(date, provider.Source, ProviderNote(), addresses.Select(a => new OutageAddressDto(
            a.Address.Id, $"{a.Address.Street}, {a.Address.House}", a.Address.Floors, a.Address.HasLift, a.OrderIds,
            schedules.Where(s => s.AddressId == a.Address.Id)
                .Select(s => new OutageRangeDto(s.Id, s.OffFrom, s.OffTo, s.Source, Utc(s.FetchedAt))).ToList(),
            a.Address.OutagesCheckedAt is { } at ? Utc(at) : null, a.Address.OutagesCheckError)).ToList());
    }

    // «Оновити з ДТЕК»: питаємо провайдера для кожного будинку дня (з урахуванням 3-годинного кешу).
    public async Task<OutageRefreshResultDto> Refresh(DateOnly date, CancellationToken cancellationToken)
    {
        if (provider.Source == Manual)
            throw new BadRequestException("Автоматичне джерело вимкнено (OUTAGE_PROVIDER=Manual) — додайте графіки вручну.");

        var addresses = await AddressesOfDay(date, cancellationToken);
        int updated = 0, fromCache = 0, notUpdated = 0;
        var messages = new List<string>();
        string? portalBlocked = null;   // портал не пускає — решту адрес не питаємо

        foreach (var address in addresses.Select(a => a.Address))
        {
            var existing = await db.OutageSchedules.Where(s => s.AddressId == address.Id && s.OutageDate == date).ToListAsync(cancellationToken);
            if (IsFresh(address, existing))
            {
                fromCache++;
                continue;
            }

            try
            {
                if (portalBlocked != null) throw new OutageProviderException(portalBlocked, portalBlocked: true);
                var ranges = await provider.GetOutages(new OutageAddress(address.Id, address.City, address.Street, address.House), date, cancellationToken) ?? [];
                // Нові дані замінюють попередні автоматичні (з того ж джерела і демо); ручні — лишаються.
                db.OutageSchedules.RemoveRange(existing.Where(s => s.Source == provider.Source || s.Source == Demo));
                AddRanges(address.Id, date, ranges, provider.Source);
                address.OutagesCheckedAt = DateTime.UtcNow;
                address.OutagesCheckError = null;
                updated++;
            }
            catch (OutageProviderException exception)
            {
                if (exception.PortalBlocked) portalBlocked = exception.Message;
                notUpdated++;
                address.OutagesCheckedAt = DateTime.UtcNow;
                var fallback = existing.Count > 0
                    ? "лишено останній відомий графік"
                    : "показано демо-графік";
                if (existing.Count == 0) AddRanges(address.Id, date, DemoOutageSchedule.For(address.Id, date), Demo);
                address.OutagesCheckError = Cut($"не оновлено: {exception.Message}; {fallback}", 300);
                if (!messages.Contains(exception.Message)) messages.Add(exception.Message);
            }
        }
        await db.SaveChangesAsync(cancellationToken);
        return new OutageRefreshResultDto(updated, fromCache, notUpdated, messages, await GetDay(date, cancellationToken));
    }

    // Кеш свіжий: ДТЕК питали менш ніж 3 год тому й успішно. Демо-провайдер не чіпає будинки, де графік уже є
    // (наприклад, підготовлені в seed демо-випадки для планування).
    private bool IsFresh(Address address, List<OutageSchedule> existing) => provider.Source == Demo
        ? existing.Count > 0
        : address.OutagesCheckError == null && address.OutagesCheckedAt is { } at && DateTime.UtcNow - at < RefreshInterval;

    public async Task<OutageDayDto> AddManual(ManualOutageDto dto, CancellationToken cancellationToken)
    {
        if (dto.From is not { } from || dto.To is not { } to) throw new BadRequestException("Вкажіть проміжок без світла.");
        if (from >= to) throw new BadRequestException("Початок відключення має бути раніше за кінець.");
        if (!(await AddressesOfDay(dto.Date, cancellationToken)).Any(a => a.Address.Id == dto.AddressId))
            throw new NotFoundException("На цю дату немає замовлень за цією адресою.");

        var overlaps = await db.OutageSchedules.AnyAsync(s => s.AddressId == dto.AddressId && s.OutageDate == dto.Date
                                                              && s.OffFrom < to && s.OffTo > from, cancellationToken);
        if (overlaps) throw new ConflictException("Цей проміжок перетинається з наявним відключенням за адресою.");

        AddRanges(dto.AddressId, dto.Date, [new TimeRange(from, to)], Manual);
        await db.SaveChangesAsync(cancellationToken);
        return await GetDay(dto.Date, cancellationToken);
    }

    // Видалити можна лише ручний запис: ДТЕК і демо оновлюються з джерела.
    public async Task<OutageDayDto> DeleteManual(int id, CancellationToken cancellationToken)
    {
        var schedule = await db.OutageSchedules.FirstOrDefaultAsync(s => s.Id == id, cancellationToken)
                       ?? throw new NotFoundException("Запис графіка не знайдено.");
        if (schedule.Source != Manual)
            throw new ConflictException("Видалити можна лише графік, введений вручну, — решта оновлюється з джерела.");
        if (!(await AddressesOfDay(schedule.OutageDate, cancellationToken)).Any(a => a.Address.Id == schedule.AddressId))
            throw new NotFoundException("Запис графіка не знайдено.");

        db.OutageSchedules.Remove(schedule);
        await db.SaveChangesAsync(cancellationToken);
        return await GetDay(schedule.OutageDate, cancellationToken);
    }

    private void AddRanges(int addressId, DateOnly date, IEnumerable<TimeRange> ranges, string source)
    {
        foreach (var range in ranges)
            db.OutageSchedules.Add(new OutageSchedule
            {
                AddressId = addressId, OutageDate = date, OffFrom = range.From, OffTo = range.To, Source = source, FetchedAt = DateTime.UtcNow,
            });
    }

    private record DayAddress(Address Address, List<int> OrderIds);

    // Будинки, куди бізнес везе замовлення на дату (крім скасованих).
    private async Task<List<DayAddress>> AddressesOfDay(DateOnly date, CancellationToken cancellationToken)
    {
        var businessId = currentUser.GetBusinessId();
        // Поточний статус замовлення — останній запис історії статусів.
        var orders = await db.Orders
            .Where(o => o.BusinessId == businessId && o.DeliveryDate == date
                        && o.OrderStatusHistories.OrderByDescending(h => h.ChangedAt).ThenByDescending(h => h.Id)
                            .Select(h => h.OrderStatus.Code).FirstOrDefault() != OrderStatusCodes.Cancelled)
            .Select(o => new { o.Id, o.CustomerAddress.Address })
            .ToListAsync(cancellationToken);
        return orders.GroupBy(o => o.Address.Id)
            .Select(g => new DayAddress(g.First().Address, g.Select(o => o.Id).OrderBy(id => id).ToList()))
            .OrderBy(a => a.Address.Street).ThenBy(a => a.Address.House)
            .ToList();
    }

    private string ProviderNote() => provider.Source switch
    {
        Dtek => "Джерело — портал «ДТЕК Київські електромережі». Оновлення не частіше ніж раз на 3 год на адресу; якщо портал недоступний — кеш, ручні або демо-графіки.",
        Demo => "Демо-графіки (OUTAGE_PROVIDER=Demo): згенеровані для показу, не справжні.",
        _ => "Графіки вводяться вручну (OUTAGE_PROVIDER=Manual).",
    };

    private static DateTime Utc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);

    private static string Cut(string text, int max) => text.Length <= max ? text : text[..max];
}
