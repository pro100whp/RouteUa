using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Services.CourierApp;
using RouteUa.Domain.Constants;
using RouteUa.Domain.Entities;
using RouteUa.Domain.Rules;

namespace RouteUa.Application.Services.Notifications;

// Адреса фронтенду для посилань клієнтам (PUBLIC_APP_URL у .env): сторінка замовлення /t/{токен}.
public record AppLinks(string PublicAppUrl)
{
    public string Tracking(string token) => $"{PublicAppUrl.TrimEnd('/')}/t/{token}";
}

// Сповіщення клієнтам про доставку. Коли надсилаємо:
//   1) план відправлено кур'єрам — «Сьогодні доставка у вікні 14:00–15:00» + посилання на сторінку замовлення;
//   2) кур'єр завершив попередню зупинку — «Кур'єр буде через ~15 хв».
// Окремої таблиці сповіщень немає: фіксуємо RouteStops.NotifiedAt і запис в OrderStatusHistory
// з тим самим статусом і коментарем «сповіщено: Telegram — текст». З цих даних будується журнал.
public class CustomerNotifier(IAppDbContext db, INotificationSender sender, AppLinks links)
{
    // Статус з офлайн-черги, що прийшов пізніше, вже не означає «кур'єр скоро буде».
    private static readonly TimeSpan MaxSoonDelay = TimeSpan.FromMinutes(10);

    public async Task<int> NotifyPlanDispatched(int planId, CancellationToken cancellationToken)
    {
        var stops = await StopsWithCustomer().Where(s => s.Route.RoutePlanId == planId && s.PlannedArrival != null)
            .OrderBy(s => s.RouteId).ThenBy(s => s.Sequence)
            .ToListAsync(cancellationToken);
        var statuses = await StatusIds(stops, cancellationToken);

        var sent = 0;
        foreach (var stop in stops)
        {
            var plan = stop.Route.RoutePlan;
            var (from, to) = NotificationTexts.DeliveryWindow(TimeOnly.FromDateTime(stop.PlannedArrival!.Value), stop.Order.WindowFrom, stop.Order.WindowTo);
            var text = NotificationTexts.Dispatched(plan.Business.Name, plan.PlanDate, KyivClock.Today, from, to, TrackingUrl(stop.Order));
            if (await Notify(stop, statuses, text, cancellationToken)) sent++;
        }
        await db.SaveChangesAsync(cancellationToken);
        return sent;
    }

    // Кур'єр завершив зупинку finishedStopId — пишемо клієнту наступної незавершеної зупинки маршруту.
    public async Task NotifyNextStop(int finishedStopId, DateTime occurredUtc, CancellationToken cancellationToken)
    {
        if (DateTime.UtcNow - occurredUtc > MaxSoonDelay) return;

        var finished = await db.RouteStops.FirstAsync(s => s.Id == finishedStopId, cancellationToken);
        var routeStops = await StopsWithCustomer().Where(s => s.RouteId == finished.RouteId)
            .OrderBy(s => s.Sequence).ToListAsync(cancellationToken);
        var current = await CurrentOrderStatuses.Load(db, routeStops.Select(s => s.OrderId).ToList(), cancellationToken);
        var next = routeStops.FirstOrDefault(s => s.Sequence > finished.Sequence
                                                  && current.GetValueOrDefault(s.OrderId)?.Code == OrderStatusCodes.Planned);
        if (next == null) return;

        var minutes = NotificationTexts.MinutesToNext(finished.PlannedArrival, finished.ServiceMinutes, next.PlannedArrival);
        var text = NotificationTexts.Soon(next.Route.RoutePlan.Business.Name, next.Route.Courier.FullName, minutes, TrackingUrl(next.Order));
        if (await Notify(next, await StatusIds([next], cancellationToken), text, cancellationToken))
            await db.SaveChangesAsync(cancellationToken);
    }

    private IQueryable<RouteStop> StopsWithCustomer() => db.RouteStops
        .Include(s => s.Order).ThenInclude(o => o.CustomerAddress).ThenInclude(ca => ca.Customer)
        .Include(s => s.Route).ThenInclude(r => r.Courier)
        .Include(s => s.Route).ThenInclude(r => r.RoutePlan).ThenInclude(p => p.Business);

    // Надсилає і фіксує факт: NotifiedAt зупинки + запис історії з поточним статусом замовлення.
    private async Task<bool> Notify(RouteStop stop, Dictionary<int, int> statusIds, string text, CancellationToken cancellationToken)
    {
        var customer = stop.Order.CustomerAddress.Customer;
        if (!sender.CanSend(customer) || !statusIds.TryGetValue(stop.OrderId, out var statusId)) return false;
        if (!await sender.Send(customer, text, cancellationToken)) return false;

        var reason = $"{NotificationTexts.HistoryPrefix}{sender.Channel} — {text}";
        stop.NotifiedAt = DateTime.UtcNow;
        db.OrderStatusHistories.Add(new OrderStatusHistory
        {
            OrderId = stop.OrderId,
            OrderStatusId = statusId,
            ChangedAt = DateTime.UtcNow,
            Reason = reason.Length > 300 ? reason[..299] + "…" : reason,   // поле в БД — до 300 символів
        });
        return true;
    }

    // Id поточного статусу кожного замовлення (запис сповіщення не змінює статус — повторює його).
    private async Task<Dictionary<int, int>> StatusIds(List<RouteStop> stops, CancellationToken cancellationToken)
    {
        var current = await CurrentOrderStatuses.Load(db, stops.Select(s => s.OrderId).ToList(), cancellationToken);
        var ids = await db.OrderStatuses.ToDictionaryAsync(s => s.Code, s => s.Id, cancellationToken);
        return current.Where(c => ids.ContainsKey(c.Value.Code)).ToDictionary(c => c.Key, c => ids[c.Value.Code]);
    }

    // Старі замовлення (до етапу 11) могли не мати токена — створюємо при першому сповіщенні.
    private string TrackingUrl(Order order)
    {
        order.TrackingToken ??= RandomCodes.TrackingToken();
        return links.Tracking(order.TrackingToken);
    }
}
