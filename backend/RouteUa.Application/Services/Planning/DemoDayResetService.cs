using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Common;
using RouteUa.Application.Dtos.Planning;
using RouteUa.Application.Interfaces;
using RouteUa.Domain.Constants;
using RouteUa.Domain.Entities;

namespace RouteUa.Application.Services.Planning;

// «Скинути день (демо)»: щоб показ можна було повторити з нуля на ту саму дату.
// Видаляє план, маршрути, пояснення, виплати, історію статусів доставок і позиції кур'єрів за день,
// повторні спроби, створені з цих замовлень, ручні рішення диспетчера — і повертає замовлення дня в «Нові».
// Лише в демо-режимі (DemoMode): у справжній роботі такі дані видаляти не можна.
public class DemoDayResetService(IAppDbContext db, ICurrentUser currentUser, DemoMode demo, PlanningQueryService query)
{
    public async Task<Result<PlanningDayDto>> Reset(DateOnly date, CancellationToken cancellationToken)
    {
        if (!demo.IsOn) return new Refusal(403, "Скинути день можна лише в демо-режимі (DEMO_MODE=true або запуск для розробки).");
        var businessId = currentUser.GetBusinessId();

        // 1. Плани дня з маршрутами, зупинками, поясненнями й виплатами.
        var plans = await db.RoutePlans.Where(p => p.BusinessId == businessId && p.PlanDate == date)
            .Include(p => p.RouteExplanations)
            .Include(p => p.Routes).ThenInclude(r => r.RouteStops)
            .Include(p => p.Routes).ThenInclude(r => r.CourierPayout)
            .ToListAsync(cancellationToken);
        var routes = plans.SelectMany(p => p.Routes).ToList();
        db.CourierPayouts.RemoveRange(routes.Where(r => r.CourierPayout != null).Select(r => r.CourierPayout!));
        db.RouteExplanations.RemoveRange(plans.SelectMany(p => p.RouteExplanations));
        db.RouteStops.RemoveRange(routes.SelectMany(r => r.RouteStops));
        db.Routes.RemoveRange(routes);
        db.RoutePlans.RemoveRange(plans);

        // 2. Замовлення дня: забути ручні рішення, історію — лише перший запис («Нове»).
        var orders = await db.Orders.Where(o => o.BusinessId == businessId && o.DeliveryDate == date)
            .Include(o => o.OrderStatusHistories)
            .ToListAsync(cancellationToken);
        var statusNew = await db.OrderStatuses.Where(s => s.Code == OrderStatusCodes.New).Select(s => s.Id).FirstAsync(cancellationToken);
        foreach (var order in orders)
        {
            (order.IgnoreLightRule, order.ExcludedFromPlan, order.ForcedCourierId) = (false, false, null);
            var history = order.OrderStatusHistories.OrderBy(h => h.ChangedAt).ThenBy(h => h.Id).ToList();
            db.OrderStatusHistories.RemoveRange(history.Skip(1));
            if (history.Count == 0 || history[0].OrderStatusId != statusNew)
            {
                db.OrderStatusHistories.RemoveRange(history.Take(1));
                db.OrderStatusHistories.Add(new OrderStatusHistory
                {
                    OrderId = order.Id, OrderStatusId = statusNew, ChangedAt = DateTime.UtcNow, ChangedByUserId = currentUser.UserId,
                    Reason = "Демо: день скинуто",
                });
            }
        }

        // 3. Повторні спроби («Не вдалося» → нове замовлення на інший день), поки їх ніде не заплановано.
        var orderIds = orders.Select(o => o.Id).ToList();
        var retries = await db.Orders.Where(o => o.RetryOfOrderId != null && orderIds.Contains(o.RetryOfOrderId.Value))
            .Where(o => !db.RouteStops.Any(s => s.OrderId == o.Id) && !db.RouteExplanations.Any(e => e.OrderId == o.Id))
            .Include(o => o.OrderStatusHistories)
            .ToListAsync(cancellationToken);
        db.OrderStatusHistories.RemoveRange(retries.SelectMany(o => o.OrderStatusHistories));
        db.Orders.RemoveRange(retries);   // позиції (OrderItems) видаляються каскадом

        // 4. Позиції кур'єрів за цей день (київська доба) — щоб на карті не лишилось «кур'єр тут 5 хв тому».
        var courierIds = await db.Couriers.Where(c => c.BusinessId == businessId).Select(c => c.Id).ToListAsync(cancellationToken);
        var fromUtc = KyivClock.ToUtc(date, TimeOnly.MinValue);
        var toUtc = KyivClock.ToUtc(date.AddDays(1), TimeOnly.MinValue);
        db.CourierLocations.RemoveRange(await db.CourierLocations
            .Where(l => courierIds.Contains(l.CourierId) && l.RecordedAt >= fromUtc && l.RecordedAt < toUtc)
            .ToListAsync(cancellationToken));

        await db.SaveChangesAsync(cancellationToken);
        return await query.GetDay(date, cancellationToken);
    }
}
