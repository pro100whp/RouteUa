using System.Diagnostics;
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

public record OutageRefreshSummary(int Updated, int FromCache, int NotUpdated, List<string> Messages);

// Графіки відключень (розділ 5.4): кеш у OutageSchedules, оновлення з провайдера (OUTAGE_PROVIDER), ручне введення.
// Для YASNO група будинку зберігається в Addresses.OutageGroup і перевіряється раз на тиждень.
// Якщо провайдер не відповів — лишається останній кеш / ручний графік, а якщо нічого немає — графік невідомий:
// правило ліфта для такої адреси не застосовується, і диспетчер це бачить. Вигаданих графіків не підставляємо.
public class OutageScheduleService(IAppDbContext db, ICurrentUser currentUser, IOutageProvider provider)
{
    public static readonly TimeSpan RefreshInterval = TimeSpan.FromHours(3);   // не частіше ніж раз на 3 год на адресу
    public static readonly TimeSpan FreshFor = TimeSpan.FromHours(6);           // «актуальний» для планування
    private static readonly TimeSpan FailedPause = TimeSpan.FromMinutes(15);    // перед планом не перепитуємо джерело, яке щойно не відповіло
    private static readonly TimeSpan RefreshBudget = TimeSpan.FromSeconds(60);  // довше не чекаємо: план складеться з тим, що є
    private static readonly SemaphoreSlim RefreshLock = new(1, 1);              // кнопка і фонове оновлення не працюють одночасно
    public static readonly TimeSpan GroupRecheckInterval = TimeSpan.FromDays(7); // групу YASNO перевіряємо раз на тиждень
    public const string Yasno = "Yasno", Dtek = "Dtek", Demo = "Demo", Manual = "Manual";

    public async Task<OutageDayDto> GetDay(DateOnly date, CancellationToken cancellationToken)
    {
        var addresses = await AddressesOfDay(date, currentUser.GetBusinessId(), cancellationToken);
        var ids = addresses.Select(a => a.Address.Id).ToList();
        var checks = await ChecksOfDay(ids, date, cancellationToken);
        var schedules = await db.OutageSchedules.Where(s => s.OutageDate == date && ids.Contains(s.AddressId))
            .OrderBy(s => s.OffFrom).ToListAsync(cancellationToken);

        return new OutageDayDto(date, provider.Source, ProviderNote(), addresses.Select(a => new OutageAddressDto(
            a.Address.Id, $"{a.Address.Street}, {a.Address.House}", a.Address.Floors, a.Address.HasLift, a.OrderIds,
            schedules.Where(s => s.AddressId == a.Address.Id)
                .Select(s => new OutageRangeDto(s.Id, s.OffFrom, s.OffTo, s.Source, Utc(s.FetchedAt))).ToList(),
            checks.GetValueOrDefault(a.Address.Id) is { } check ? Utc(check.CheckedAt) : null, checks.GetValueOrDefault(a.Address.Id)?.Error,
            checks.GetValueOrDefault(a.Address.Id)?.Source, a.Address.OutageGroup, a.Address.OutageGroupCheckedAt is { } groupAt ? Utc(groupAt) : null)).ToList());
    }

    // Скільки будинків дня мають актуальний графік, а для скількох він застарілий або невідомий.
    public async Task<OutageStatusDto> GetStatus(DateOnly date, CancellationToken cancellationToken)
    {
        var ids = (await AddressesOfDay(date, currentUser.GetBusinessId(), cancellationToken)).Select(a => a.Address.Id).ToList();
        var checks = await ChecksOfDay(ids, date, cancellationToken);
        var schedules = (await db.OutageSchedules.Where(s => s.OutageDate == date && ids.Contains(s.AddressId))
            .ToListAsync(cancellationToken)).ToLookup(s => s.AddressId);

        int fresh = 0, unknown = 0;
        foreach (var id in ids)
        {
            var check = checks.GetValueOrDefault(id);
            if (!schedules[id].Any() && check is not { Error: null }) unknown++;
            // Ручний графік актуальний, доки диспетчер його не змінить; у режимах Manual / Demo оновлювати нема звідки.
            else if (check is { Error: null } && DateTime.UtcNow - check.CheckedAt < FreshFor
                     || provider.Source is Manual or Demo || schedules[id].Any(s => s.Source == Manual)) fresh++;
        }
        var lastCheck = checks.Values.Where(c => c.Error == null).Select(c => (DateTime?)c.CheckedAt).Max();
        return new OutageStatusDto(ids.Count, fresh, ids.Count - fresh - unknown, unknown, lastCheck is { } at ? Utc(at) : null, provider.Source != Manual);
    }

    // «Оновити з YASNO / ДТЕК»: питаємо провайдера для кожного будинку дня (з урахуванням 3-годинного кешу).
    // auto — оновлення перед «Сформувати»: досить графіка, не старшого за 6 год, а джерело, яке щойно не відповіло, не чіпаємо.
    public async Task<Result<OutageRefreshResultDto>> Refresh(DateOnly date, CancellationToken cancellationToken, bool auto = false)
    {
        if (provider.Source == Manual)
            return Refusal.BadRequest("Автоматичне джерело вимкнено (OUTAGE_PROVIDER=Manual) — додайте графіки вручну.");

        var addresses = (await AddressesOfDay(date, currentUser.GetBusinessId(), cancellationToken)).Select(a => a.Address).ToList();
        var result = await RefreshAddresses(addresses, date, auto ? FreshFor : RefreshInterval, auto, cancellationToken);
        return new OutageRefreshResultDto(result.Updated, result.FromCache, result.NotUpdated, result.Messages, await GetDay(date, cancellationToken));
    }

    // Фонове оновлення: будинки із замовлень усіх бізнесів на дату.
    public async Task<OutageRefreshSummary> RefreshAllBusinesses(DateOnly date, CancellationToken cancellationToken)
    {
        if (provider.Source == Manual) return new OutageRefreshSummary(0, 0, 0, []);
        var addresses = (await AddressesOfDay(date, businessId: null, cancellationToken)).Select(a => a.Address).ToList();
        // Запуски рівно через 3 год, тож поріг трохи менший — інакше попередня перевірка ще вважалась би свіжою.
        return await RefreshAddresses(addresses, date, RefreshInterval - TimeSpan.FromMinutes(30), skipRecentFailures: false, cancellationToken);
    }

    private async Task<OutageRefreshSummary> RefreshAddresses(List<Address> addresses, DateOnly date, TimeSpan freshFor, bool skipRecentFailures, CancellationToken cancellationToken)
    {
        await RefreshLock.WaitAsync(cancellationToken);
        try
        {
            return await RefreshLocked(addresses, date, freshFor, skipRecentFailures, cancellationToken);
        }
        finally
        {
            RefreshLock.Release();
        }
    }

    private async Task<OutageRefreshSummary> RefreshLocked(List<Address> addresses, DateOnly date, TimeSpan freshFor, bool skipRecentFailures, CancellationToken cancellationToken)
    {
        int updated = 0, fromCache = 0, notUpdated = 0;
        var messages = new List<string>();
        string? portalBlocked = null;   // портал не пускає — решту адрес не питаємо
        var checks = await ChecksOfDay(addresses.Select(a => a.Id).ToList(), date, cancellationToken);
        var watch = Stopwatch.StartNew();

        foreach (var address in addresses)
        {
            var existing = await db.OutageSchedules.Where(s => s.AddressId == address.Id && s.OutageDate == date).ToListAsync(cancellationToken);
            var check = checks.GetValueOrDefault(address.Id);
            if (IsFresh(check, existing, freshFor, skipRecentFailures))
            {
                fromCache++;
                continue;
            }
            if (check == null) db.OutageChecks.Add(check = new OutageCheck { AddressId = address.Id, OutageDate = date });
            check.CheckedAt = DateTime.UtcNow;

            try
            {
                if (portalBlocked != null) throw new OutageProviderException(portalBlocked, portalBlocked: true);
                if (watch.Elapsed > RefreshBudget) throw new OutageProviderException("джерело відповідає надто повільно — спробуйте оновити ще раз пізніше");
                var outages = provider is IOutageGroupProvider groups
                    ? await FetchByGroup(groups, address, date, cancellationToken)
                    : new GroupOutages(await provider.GetOutages(ToOutageAddress(address), date, cancellationToken) ?? [], provider.Source);
                // Нові дані замінюють усі попередні автоматичні (з будь-якого джерела й демо); ручні — лишаються.
                var manual = existing.Where(s => s.Source == Manual).ToList();
                db.OutageSchedules.RemoveRange(existing.Except(manual));
                // Ручний запис з тим самим початком уже є — не дублюємо (у таблиці унікальний (адреса, дата, початок)).
                AddRanges(address.Id, date, outages.Ranges.Where(r => manual.All(m => m.OffFrom != r.From)), outages.Source);
                check.Source = outages.Source;
                if (outages.Note != null && !messages.Contains(outages.Note)) messages.Add(outages.Note);
                // Орієнтовний графік (тижневий шаблон) не видаємо за справжній: адреса «не оновлено», наступне оновлення перепитає.
                check.Error = outages.Tentative ? Cut($"не оновлено: {outages.Note ?? "графік орієнтовний"}", 300) : null;
                if (outages.Tentative) notUpdated++;
                else updated++;
            }
            catch (OutageProviderException exception)
            {
                // Для групового провайдера (YASNO) блокування адресного пошуку не заважає іншим адресам:
                // у них може бути збережена група, а графік групи має запасне джерело.
                if (exception.PortalBlocked && provider is not IOutageGroupProvider) portalBlocked = exception.Message;
                notUpdated++;
                var fallback = existing.Count > 0 ? "лишено останній відомий графік" : "графік невідомий";
                check.Error = Cut($"не оновлено: {exception.Message}; {fallback}", 300);
                if (!messages.Contains(exception.Message)) messages.Add(exception.Message);
            }
        }
        await db.SaveChangesAsync(cancellationToken);
        return new OutageRefreshSummary(updated, fromCache, notUpdated, messages);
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

    // Кеш свіжий: джерело питали недавно (freshFor) й успішно. Демо-провайдер не чіпає будинки,
    // де графік уже є (наприклад, підготовлені в seed демо-випадки для планування).
    private bool IsFresh(OutageCheck? check, List<OutageSchedule> existing, TimeSpan freshFor, bool skipRecentFailures)
    {
        if (provider.Source == Demo && existing.Count > 0) return true;
        if (check == null) return false;
        var age = DateTime.UtcNow - check.CheckedAt;
        return check.Error == null ? age < freshFor : skipRecentFailures && age < FailedPause;
    }

    private Task<Dictionary<int, OutageCheck>> ChecksOfDay(List<int> addressIds, DateOnly date, CancellationToken cancellationToken) =>
        db.OutageChecks.Where(c => c.OutageDate == date && addressIds.Contains(c.AddressId)).ToDictionaryAsync(c => c.AddressId, cancellationToken);

    public async Task<Result<OutageDayDto>> AddManual(ManualOutageDto dto, CancellationToken cancellationToken)
    {
        if (dto.From is not { } from || dto.To is not { } to) return Refusal.BadRequest("Вкажіть проміжок без світла.");
        if (from >= to) return Refusal.BadRequest("Початок відключення має бути раніше за кінець.");
        if (!(await AddressesOfDay(dto.Date, currentUser.GetBusinessId(), cancellationToken)).Any(a => a.Address.Id == dto.AddressId))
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
        if (!(await AddressesOfDay(schedule.OutageDate, currentUser.GetBusinessId(), cancellationToken)).Any(a => a.Address.Id == schedule.AddressId))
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

    // Будинки, куди бізнес (null — усі бізнеси) везе замовлення на дату (крім скасованих).
    private async Task<List<DayAddress>> AddressesOfDay(DateOnly date, int? businessId, CancellationToken cancellationToken)
    {
        // Поточний статус замовлення — останній запис історії статусів.
        var orders = await db.Orders
            .Where(o => (businessId == null || o.BusinessId == businessId) && o.DeliveryDate == date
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
                 "далі графік черги. Якщо YASNO не відповів — outage-data-ua (GitHub), потім останній збережений або ручний. " +
                 "Оновлення не частіше ніж раз на 3 год на адресу.",
        Dtek => "Джерело — портал «ДТЕК Київські електромережі». Оновлення не частіше ніж раз на 3 год на адресу; якщо портал недоступний — останні збережені або ручні.",
        Demo => "Демо-графіки (OUTAGE_PROVIDER=Demo): згенеровані для показу, не справжні.",
        _ => "Графіки вводяться вручну (OUTAGE_PROVIDER=Manual).",
    };

    private static DateTime Utc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);

    private static string Cut(string text, int max) => text.Length <= max ? text : text[..max];
}
