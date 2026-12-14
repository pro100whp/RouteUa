using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Dtos.Outages;
using RouteUa.Application.Common;
using RouteUa.Application.Exceptions;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Outages;
using RouteUa.Application.Planning;
using RouteUa.Domain.Constants;
using RouteUa.Domain.Entities;

namespace RouteUa.Application.Services.Outages;

// Графіки відключень (розділ 5.4): кеш у OutageSchedules, оновлення з провайдера (OUTAGE_PROVIDER), ручне введення.
// Для YASNO група будинку зберігається в Addresses.OutageGroup і перевіряється раз на тиждень.
// Якщо провайдер не відповів — лишається останній кеш / ручний графік, а якщо нічого немає — демо-графік; адреса позначається «не оновлено».
public class OutageScheduleService(IAppDbContext db, ICurrentUser currentUser, IOutageProvider provider)
{
    public static readonly TimeSpan RefreshInterval = TimeSpan.FromHours(3);   // не частіше ніж раз на 3 год на адресу
    public static readonly TimeSpan GroupRecheckInterval = TimeSpan.FromDays(7); // групу YASNO перевіряємо раз на тиждень
    public const string Yasno = "Yasno", Dtek = "Dtek", Demo = "Demo", Manual = "Manual";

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
            a.Address.OutagesCheckedAt is { } at ? Utc(at) : null, a.Address.OutagesCheckError,
            a.Address.OutagesSource, a.Address.OutageGroup, a.Address.OutageGroupCheckedAt is { } groupAt ? Utc(groupAt) : null)).ToList());
    }

    // «Оновити з YASNO / ДТЕК»: питаємо провайдера для кожного будинку дня (з урахуванням 3-годинного кешу).
    public async Task<Result<OutageRefreshResultDto>> Refresh(DateOnly date, CancellationToken cancellationToken)
    {
        if (provider.Source == Manual)
            return Refusal.BadRequest("Автоматичне джерело вимкнено (OUTAGE_PROVIDER=Manual) — додайте графіки вручну.");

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
                var outages = provider is IOutageGroupProvider groups
                    ? await FetchByGroup(groups, address, date, cancellationToken)
                    : new GroupOutages(await provider.GetOutages(ToOutageAddress(address), date, cancellationToken) ?? [], provider.Source);
                // Нові дані замінюють усі попередні автоматичні (з будь-якого джерела й демо); ручні — лишаються.
                var manual = existing.Where(s => s.Source == Manual).ToList();
                db.OutageSchedules.RemoveRange(existing.Except(manual));
                // Ручний запис з тим самим початком уже є — не дублюємо (у таблиці унікальний (адреса, дата, початок)).
                AddRanges(address.Id, date, outages.Ranges.Where(r => manual.All(m => m.OffFrom != r.From)), outages.Source);
                address.OutagesCheckedAt = DateTime.UtcNow;
                address.OutagesSource = outages.Source;
                if (outages.Note != null && !messages.Contains(outages.Note)) messages.Add(outages.Note);
                // Орієнтовний графік (тижневий шаблон) не видаємо за справжній: адреса «не оновлено», наступне оновлення перепитає.
                address.OutagesCheckError = outages.Tentative ? Cut($"не оновлено: {outages.Note ?? "графік орієнтовний"}", 300) : null;
                if (outages.Tentative) notUpdated++;
                else updated++;
            }
            catch (OutageProviderException exception)
            {
                // Для групового провайдера (YASNO) блокування адресного пошуку не заважає іншим адресам:
                // у них може бути збережена група, а графік групи має запасне джерело.
                if (exception.PortalBlocked && provider is not IOutageGroupProvider) portalBlocked = exception.Message;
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

    // Група з кешу, якщо перевіряли менш ніж тиждень тому; інакше шукаємо в джерелі.
    // Джерело недоступне, а стара група є — працюємо зі старою (групи змінюються рідко).
    // Джерело точно не знає адреси — групу стираємо, адреса отримує «не оновлено» з причиною.
    private async Task<GroupOutages> FetchByGroup(IOutageGroupProvider groups, Address address, DateOnly date, CancellationToken cancellationToken)
    {
        string? note = null;
        var group = address.OutageGroup;
        if (group == null || address.OutageGroupCheckedAt is not { } checkedAt || DateTime.UtcNow - checkedAt >= GroupRecheckInterval)
        {
            try
            {
                group = await groups.FindGroup(ToOutageAddress(address), cancellationToken);
                address.OutageGroup = group;
                address.OutageGroupCheckedAt = DateTime.UtcNow;
            }
            catch (OutageProviderException exception) when (exception.AddressNotFound)
            {
                address.OutageGroup = null;
                address.OutageGroupCheckedAt = DateTime.UtcNow;
                throw;
            }
            catch (OutageProviderException exception) when (group != null)
            {
                note = $"групу не вдалося перевірити ({exception.Message}) — взято збережену";
            }
        }

        var outages = await groups.GetGroupOutages(group, date, cancellationToken);
        return note == null ? outages : outages with { Note = outages.Note == null ? note : $"{note}; {outages.Note}" };
    }

    private static OutageAddress ToOutageAddress(Address address) => new(address.Id, address.City, address.Street, address.House);

    // Кеш свіжий: джерело питали менш ніж 3 год тому й успішно. Демо-провайдер не чіпає будинки, де графік уже є
    // (наприклад, підготовлені в seed демо-випадки для планування).
    private bool IsFresh(Address address, List<OutageSchedule> existing) => provider.Source == Demo
        ? existing.Count > 0
        : address.OutagesCheckError == null && address.OutagesCheckedAt is { } at && DateTime.UtcNow - at < RefreshInterval;

    public async Task<Result<OutageDayDto>> AddManual(ManualOutageDto dto, CancellationToken cancellationToken)
    {
        if (dto.From is not { } from || dto.To is not { } to) return Refusal.BadRequest("Вкажіть проміжок без світла.");
        if (from >= to) return Refusal.BadRequest("Початок відключення має бути раніше за кінець.");
        if (!(await AddressesOfDay(dto.Date, cancellationToken)).Any(a => a.Address.Id == dto.AddressId))
            throw new NotFoundException("На цю дату немає замовлень за цією адресою.");

        var overlaps = await db.OutageSchedules.AnyAsync(s => s.AddressId == dto.AddressId && s.OutageDate == dto.Date
                                                              && s.OffFrom < to && s.OffTo > from, cancellationToken);
        if (overlaps) return Refusal.Conflict("Цей проміжок перетинається з наявним відключенням за адресою.");

        AddRanges(dto.AddressId, dto.Date, [new TimeRange(from, to)], Manual);
        await db.SaveChangesAsync(cancellationToken);
        return await GetDay(dto.Date, cancellationToken);
    }

    // Видалити можна лише ручний запис: решта оновлюється з джерела.
    public async Task<Result<OutageDayDto>> DeleteManual(int id, CancellationToken cancellationToken)
    {
        var schedule = await db.OutageSchedules.FirstOrDefaultAsync(s => s.Id == id, cancellationToken)
                       ?? throw new NotFoundException("Запис графіка не знайдено.");
        if (schedule.Source != Manual)
            return Refusal.Conflict("Видалити можна лише графік, введений вручну, — решта оновлюється з джерела.");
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
        Yasno => "Джерело — YASNO (app.yasno.ua): за адресою визначається черга (група) будинку — її перевіряємо раз на тиждень, — " +
                 "далі графік черги. Якщо YASNO не відповів — outage-data-ua (GitHub), потім останній збережений, ручний або демо-графік. " +
                 "Оновлення не частіше ніж раз на 3 год на адресу.",
        Dtek => "Джерело — портал «ДТЕК Київські електромережі». Оновлення не частіше ніж раз на 3 год на адресу; якщо портал недоступний — кеш, ручні або демо-графіки.",
        Demo => "Демо-графіки (OUTAGE_PROVIDER=Demo): згенеровані для показу, не справжні.",
        _ => "Графіки вводяться вручну (OUTAGE_PROVIDER=Manual).",
    };

    private static DateTime Utc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);

    private static string Cut(string text, int max) => text.Length <= max ? text : text[..max];
}
