using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Couriers;
using RouteUa.Application.Dtos.Courier;
using RouteUa.Application.Common;
using RouteUa.Application.Exceptions;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Services.Notifications;
using RouteUa.Application.Services.Orders;
using RouteUa.Application.Services.Planning;
using RouteUa.Domain.Constants;
using RouteUa.Domain.Entities;

namespace RouteUa.Application.Services.CourierApp;

// Статуси зупинок від кур'єра: «На місці», «Доставлено», «Не вдалося».
// Статус пишемо ЛИШЕ в історію (OrderStatusHistory), як і всюди в системі.
// Коли завершено всі зупинки — фіксуємо фактичний час маршруту і нараховуємо виплату (CourierPayouts).
// «Не вдалося» → повторна спроба на наступний день (OrderRetryService); «Доставлено» / «Не вдалося» →
// сповіщення клієнту наступної зупинки «Кур'єр буде через ~15 хв» (CustomerNotifier).
public class CourierStopService(
    IAppDbContext db, ICurrentUser currentUser, CourierRouteService routeService, OrderRetryService retries, CustomerNotifier notifier)
{
    public const string CompletedStatus = "Completed";

    // Статус з офлайн-черги може прийти пізніше — але не пізніше ніж через добу.
    private static readonly TimeSpan MaxOfflineDelay = TimeSpan.FromHours(24);

    public Task<Result<CourierTodayDto>> MarkArrived(int stopId, CourierStopActionDto dto, CancellationToken cancellationToken) =>
        Apply(stopId, StopAction.Arrived, dto, "Кур'єр на місці", cancellationToken);

    public Task<Result<CourierTodayDto>> MarkDelivered(int stopId, CourierStopActionDto dto, CancellationToken cancellationToken) =>
        Apply(stopId, StopAction.Delivered, dto, null, cancellationToken);

    public async Task<Result<CourierTodayDto>> MarkFailed(int stopId, CourierFailDto dto, CancellationToken cancellationToken)
    {
        if (dto.Reason == null || !StopFailReasons.Names.TryGetValue(dto.Reason, out var reasonName))
            return Refusal.BadRequest("Виберіть причину: немає вдома, відмова, немає доступу або інше.");
        var comment = string.IsNullOrWhiteSpace(dto.Comment) ? "" : $" — {dto.Comment.Trim()}";
        return await Apply(stopId, StopAction.Failed, dto, $"{FailedPrefix}{reasonName}{comment}", cancellationToken);
    }

    private const string FailedPrefix = "Не вдалося: ";

    private async Task<Result<CourierTodayDto>> Apply(int stopId, StopAction action, CourierStopActionDto dto, string? reason, CancellationToken cancellationToken)
    {
        var route = await LoadRouteOfStop(stopId, cancellationToken);
        var stop = route.RouteStops.First(s => s.Id == stopId);
        var statuses = await CurrentOrderStatuses.Load(db, route.RouteStops.Select(s => s.OrderId).ToList(), cancellationToken);
        var current = statuses.GetValueOrDefault(stop.OrderId);

        var transition = StopTransitions.Apply(current?.Code, action);
        if (transition.Error != null) return Refusal.Conflict(transition.Error);
        if (transition.NewStatus == null) return await routeService.GetToday(cancellationToken);   // повтор — нічого не змінюємо

        // Час дії: коли кур'єр натиснув кнопку (UTC), але не раніше попереднього запису історії.
        var occurredUtc = ActionTime(dto.OccurredAt);
        if (current != null && occurredUtc < current.ChangedAt) occurredUtc = current.ChangedAt;
        var occurredKyiv = KyivClock.FromUtc(occurredUtc);

        // «Не вдалося»: замовлення стає кандидатом на завтра (повторна спроба), а після двох спроб — «потребує уваги диспетчера».
        if (action == StopAction.Failed)
        {
            var failReason = reason![FailedPrefix.Length..];
            var retry = await retries.CreateRetry(stop.OrderId, route.RoutePlan.PlanDate.AddDays(1), failReason, currentUser.UserId,
                ignoreLimit: false, cancellationToken);
            reason += retry != null
                ? $" · повторна спроба {retry.RetryNumber} — {retry.DeliveryDate:dd.MM}"
                : $" · потребує уваги диспетчера ({RetryRules.MaxRetries} повторні спроби вичерпано)";
            if (reason.Length > 300) reason = reason[..299] + "…";   // поле в БД — до 300 символів
        }

        await AddStatus(stop.OrderId, transition.NewStatus, reason, occurredUtc, cancellationToken);
        stop.ActualArrival ??= occurredKyiv;
        if (action == StopAction.Delivered)
        {
            stop.DeliveredLatitude = dto.Latitude;
            stop.DeliveredLongitude = dto.Longitude;
        }
        SaveLocation(route.CourierId, dto, occurredUtc);
        route.ActualStart ??= EstimateStart(route, occurredKyiv);

        statuses[stop.OrderId] = new CurrentStatus(transition.NewStatus, reason, occurredUtc);
        if (route.RouteStops.All(s => StopTransitions.IsFinished(statuses.GetValueOrDefault(s.OrderId)?.Code)))
            await CompleteRoute(db, route, statuses, occurredKyiv, cancellationToken);

        await db.SaveChangesAsync(cancellationToken);
        if (action != StopAction.Arrived)
            await notifier.NotifyNextStop(stop.Id, occurredUtc, cancellationToken);
        return await routeService.GetToday(cancellationToken);
    }

    // Зупинка має належати маршруту ЦЬОГО кур'єра з відправленого плану; чужа — «не знайдено».
    private async Task<Route> LoadRouteOfStop(int stopId, CancellationToken cancellationToken) =>
        await CourierAccess.MyRoutes(db, currentUser)
            .Where(r => r.RouteStops.Any(s => s.Id == stopId))
            .Include(r => r.RouteStops)
            .Include(r => r.RoutePlan).ThenInclude(p => p.Business)
            .FirstOrDefaultAsync(cancellationToken)
        ?? throw new NotFoundException("Зупинку не знайдено у вашому маршруті.");

    private async Task AddStatus(int orderId, string statusCode, string? reason, DateTime changedAtUtc, CancellationToken cancellationToken)
    {
        var statusId = await db.OrderStatuses.Where(s => s.Code == statusCode).Select(s => s.Id).FirstAsync(cancellationToken);
        db.OrderStatusHistories.Add(new OrderStatusHistory
        {
            OrderId = orderId,
            OrderStatusId = statusId,
            ChangedAt = changedAtUtc,
            ChangedByUserId = currentUser.UserId,
            Reason = reason,
        });
    }

    // Позиція кур'єра в момент зміни статусу (якщо він дозволив геолокацію).
    private void SaveLocation(int courierId, CourierStopActionDto dto, DateTime recordedAtUtc)
    {
        if (dto.Latitude is not { } latitude || dto.Longitude is not { } longitude) return;
        db.CourierLocations.Add(new CourierLocation
        {
            CourierId = courierId, Latitude = latitude, Longitude = longitude,
            RecordedAt = recordedAtUtc, EventType = CourierLocationEvents.Status,
        });
    }

    // Усі зупинки завершено: фактичний кінець, км і виплата за тарифом бізнесу. Якщо завершено всі маршрути плану — план теж.
    // Спільне з переплануванням: маршрут кур'єра, який вибув, завершуємо тут же (виконані зупинки лишаються за ним).
    public static async Task CompleteRoute(IAppDbContext db, Route route, Dictionary<int, CurrentStatus> statuses, DateTime lastActionKyiv,
        CancellationToken cancellationToken)
    {
        route.ActualEnd = EstimateEnd(route, lastActionKyiv);
        // GPS-треку немає (позиція раз на 2 хв) — фактичні км беремо з плану маршруту.
        route.ActualKm = route.PlannedKm ?? 0;

        var business = route.RoutePlan.Business;
        var rates = new PayoutRates(business.RatePerKm, business.RatePerDelivery, business.RatePerHour, business.RatePerFloorOnFoot);
        var deliveredStops = route.RouteStops.Where(s => statuses.GetValueOrDefault(s.OrderId)?.Code == OrderStatusCodes.Delivered).ToList();
        var delivered = deliveredStops.Count;
        // Потрібен ліфт, а світла за графіком не було — ніс пішки (перший поверх — без сходів).
        var onFootIds = deliveredStops.Where(s => s.NeedsLift && s.NoPowerWarning).Select(s => s.OrderId).ToList();
        var floorsOnFoot = onFootIds.Count == 0 ? 0
            : await db.Orders.Where(o => onFootIds.Contains(o.Id)).SumAsync(o => o.CustomerAddress.Floor - 1, cancellationToken);
        var payout = PayoutCalculator.Calculate(rates, route.ActualKm.Value, delivered, route.ActualStart ?? lastActionKyiv, route.ActualEnd.Value, floorsOnFoot);

        db.CourierPayouts.Add(new CourierPayout
        {
            RouteId = route.Id, Km = payout.Km, Deliveries = payout.Deliveries, Hours = payout.Hours, FloorsOnFoot = payout.FloorsOnFoot, Amount = payout.Amount,
        });

        var otherRoutesOpen = await db.Routes.AnyAsync(r => r.RoutePlanId == route.RoutePlanId && r.Id != route.Id && r.ActualEnd == null, cancellationToken);
        if (!otherRoutesOpen) route.RoutePlan.Status = CompletedStatus;
    }

    // Виїзд зі складу = перша дія кур'єра мінус плановий час дороги від складу до першої точки.
    public static DateTime EstimateStart(Route route, DateTime firstActionKyiv)
    {
        var first = route.RouteStops.OrderBy(s => s.Sequence).FirstOrDefault();
        var lead = first?.PlannedArrival - route.PlannedStart;
        return lead is { } value && value > TimeSpan.Zero ? firstActionKyiv - value : firstActionKyiv;
    }

    // Повернення на склад = остання дія плюс плановий час дороги від останньої точки до складу.
    public static DateTime EstimateEnd(Route route, DateTime lastActionKyiv)
    {
        var last = route.RouteStops.OrderBy(s => s.Sequence).LastOrDefault();
        var back = route.PlannedEnd - last?.PlannedArrival?.AddMinutes(last.ServiceMinutes);
        return back is { } value && value > TimeSpan.Zero ? lastActionKyiv + value : lastActionKyiv;
    }

    // Коли натиснули кнопку (UTC). Немає часу, час «з майбутнього» або старіший за добу — беремо час сервера.
    private static DateTime ActionTime(DateTime? occurredAt)
    {
        var now = DateTime.UtcNow;
        if (occurredAt is not { } value) return now;
        var utc = value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : DateTime.SpecifyKind(value, DateTimeKind.Utc);
        return utc > now.AddMinutes(1) || now - utc > MaxOfflineDelay ? now : utc;
    }
}
