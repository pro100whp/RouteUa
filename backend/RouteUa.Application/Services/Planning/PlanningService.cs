using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Dtos.Planning;
using RouteUa.Application.Exceptions;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Planning;
using RouteUa.Application.Services.Notifications;
using RouteUa.Domain.Constants;
using RouteUa.Domain.Entities;

namespace RouteUa.Application.Services.Planning;

// Планування маршрутів на дату: побудувати план (алгоритм RoutePlanner) і зберегти його,
// відправити кур'єрам. Ручні правки — у StopMoveService.
// Статуси плану: Draft (чернетка, можна перебудувати) → Dispatched (відправлено кур'єрам).
public class PlanningService(
    IAppDbContext db, ICurrentUser currentUser, PlanningDataLoader loader, IDistanceProvider distances, PlanningQueryService query,
    CustomerNotifier notifier)
{
    public const string DraftStatus = "Draft";
    public const string DispatchedStatus = "Dispatched";

    public async Task<PlanningDayDto> BuildPlan(DateOnly date, CancellationToken cancellationToken)
    {
        if (date < KyivClock.Today) throw new BadRequestException("Не можна планувати маршрути на минулу дату.");
        var businessId = currentUser.GetBusinessId();
        var business = await db.Businesses.FirstAsync(b => b.Id == businessId, cancellationToken);

        await RemoveDraft(businessId, date, cancellationToken);
        var data = await loader.Load(business, date, cancellationToken);
        if (data.Input.Stops.Count == 0)
            throw new BadRequestException($"На {date:dd.MM.yyyy} немає замовлень зі статусом «Нове» або «Заплановане».");
        if (data.Input.Couriers.Count == 0)
            throw new BadRequestException("Цього дня немає працюючих кур'єрів з транспортом — перевірте блок «Хто працює» і довідник «Транспорт».");

        var matrix = await PlanningMatrix.Build(distances, data.Input.Depot, data.Input.Stops, data.Bridges, cancellationToken);
        var result = RoutePlanner.BuildRoutes(data.Input, matrix, data.Bridges);

        db.RoutePlans.Add(ToEntity(businessId, date, result, data));
        await UpdateOrderStatuses(result, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await query.GetDay(date, cancellationToken);
    }

    public async Task<PlanningDayDto> Dispatch(DateOnly date, CancellationToken cancellationToken)
    {
        var businessId = currentUser.GetBusinessId();
        var plan = await db.RoutePlans.Where(p => p.BusinessId == businessId && p.PlanDate == date)
                       .OrderByDescending(p => p.Id).FirstOrDefaultAsync(cancellationToken)
                   ?? throw new NotFoundException($"План на {date:dd.MM.yyyy} ще не сформовано.");
        if (plan.Status != DraftStatus) throw new ConflictException("План уже відправлено кур'єрам.");

        plan.Status = DispatchedStatus;
        await db.SaveChangesAsync(cancellationToken);
        // Клієнтам — «Сьогодні доставка у вікні 14:00–15:00» і посилання на сторінку замовлення.
        await notifier.NotifyPlanDispatched(plan.Id, cancellationToken);
        return await query.GetDay(date, cancellationToken);
    }

    // Повторна побудова замінює чернетку. Відправлений план не чіпаємо.
    private async Task RemoveDraft(int businessId, DateOnly date, CancellationToken cancellationToken)
    {
        var plans = await db.RoutePlans.Where(p => p.BusinessId == businessId && p.PlanDate == date)
            .Include(p => p.RouteExplanations)
            .Include(p => p.Routes).ThenInclude(r => r.RouteStops)
            .ToListAsync(cancellationToken);
        if (plans.Any(p => p.Status != DraftStatus))
            throw new ConflictException($"План на {date:dd.MM.yyyy} уже відправлено кур'єрам — перебудувати його не можна.");

        foreach (var plan in plans)
        {
            db.RouteExplanations.RemoveRange(plan.RouteExplanations);
            db.RouteStops.RemoveRange(plan.Routes.SelectMany(r => r.RouteStops));
            db.Routes.RemoveRange(plan.Routes);
            db.RoutePlans.Remove(plan);
        }
    }

    // Результат алгоритму → RoutePlan з маршрутами, зупинками (рядок на кожне замовлення) і поясненнями.
    private RoutePlan ToEntity(int businessId, DateOnly date, PlanningResult result, PlanningData data)
    {
        var plan = new RoutePlan
        {
            BusinessId = businessId,
            PlanDate = date,
            Status = DraftStatus,
            CreatedByUserId = currentUser.UserId,
            CreatedAt = DateTime.UtcNow,
            NaiveKm = Km(result.Metrics.NaiveKm),
            OptimizedKm = Km(result.Metrics.OptimizedKm),
            EconomyKm = Km(result.Balance.KmBefore),
            EconomySpreadPercent = (int)Math.Round(result.Balance.SpreadBefore),
            SpreadReason = result.SpreadReason is { Length: > 300 } reason ? reason[..299] + "…" : result.SpreadReason,
            NaiveMinutes = Minutes(result.Metrics.NaiveMinutes),
            OptimizedMinutes = Minutes(result.Metrics.OptimizedMinutes),
        };

        var stopByOrder = new Dictionary<int, RouteStop>();
        foreach (var route in result.Routes)
            plan.Routes.Add(ToEntity(route, date, data.Input.Settings, stopByOrder));

        foreach (var explanation in data.Notes.Concat(result.Explanations))
            plan.RouteExplanations.Add(new RouteExplanation
            {
                Kind = explanation.Kind,
                Text = explanation.Text.Length > 500 ? explanation.Text[..497] + "…" : explanation.Text,
                CreatedAt = DateTime.UtcNow,
                OrderId = explanation.OrderId,
                CourierId = explanation.CourierId,
                RouteStop = explanation.OrderId is { } orderId ? stopByOrder.GetValueOrDefault(orderId) : null,
            });
        return plan;
    }

    private static Route ToEntity(PlannedRoute route, DateOnly date, PlanningSettings settings, Dictionary<int, RouteStop> stopByOrder)
    {
        var entity = new Route
        {
            CourierId = route.Courier.CourierId,
            VehicleId = route.Courier.VehicleId,
            PlannedStart = At(date, route.StartMinute),
            PlannedEnd = At(date, route.EndMinute),
            PlannedKm = Km(route.TotalKm),
        };

        var sequence = 1;
        foreach (var timing in route.Stops)
        {
            // Склеєні замовлення — окремі рядки підряд: друге «прибуває», коли закінчили з першим.
            var arrival = timing.ArrivalMinute;
            for (var i = 0; i < timing.Stop.Orders.Count; i++)
            {
                var order = timing.Stop.Orders[i];
                var stop = new RouteStop { OrderId = order.OrderId, Sequence = sequence++ };
                WriteTiming(stop, timing, i, date, arrival, settings);
                arrival += timing.OrderServiceMinutes[i];
                entity.RouteStops.Add(stop);
                stopByOrder[order.OrderId] = stop;
            }
        }
        return entity;
    }

    // Розрахований час зупинки → рядок RouteStops (index — номер замовлення серед склеєних).
    public static void WriteTiming(RouteStop stop, StopTiming timing, int index, DateOnly date, double arrival, PlanningSettings settings)
    {
        stop.PlannedArrival = At(date, arrival);
        stop.ServiceMinutes = (int)Math.Round(timing.OrderServiceMinutes[index]);
        stop.NeedsLift = ServiceTimeRules.NeedsLift(timing.Stop.Orders[index], settings);
        stop.NoPowerWarning = !timing.LiftWorks;
        stop.WaitMinutes = index == 0 ? (int)Math.Round(timing.WaitMinutes) : 0;
        stop.ReloadBefore = index == 0 && timing.ReloadBefore;
    }

    // Розміщені «Нові» → «Заплановане»; «Заплановані» з попередньої чернетки, що тепер не вмістилися, → назад у «Нове».
    private async Task UpdateOrderStatuses(PlanningResult result, CancellationToken cancellationToken)
    {
        var placed = result.Routes.SelectMany(r => r.Stops).SelectMany(s => s.Stop.Orders).Select(o => o.OrderId).ToHashSet();
        var unplaced = result.Unplaced.SelectMany(u => u.Stop.Orders).Select(o => o.OrderId).ToHashSet();
        var ids = placed.Concat(unplaced).ToList();
        var current = await db.VwOrderCurrentStatuses.Where(s => ids.Contains(s.OrderId))
            .ToDictionaryAsync(s => s.OrderId, s => s.StatusCode, cancellationToken);
        var statusIds = await db.OrderStatuses.ToDictionaryAsync(s => s.Code, s => s.Id, cancellationToken);

        foreach (var orderId in placed.Where(id => current.GetValueOrDefault(id) == OrderStatusCodes.New))
            AddStatus(orderId, statusIds[OrderStatusCodes.Planned], "Включено в план маршрутів");
        foreach (var orderId in unplaced.Where(id => current.GetValueOrDefault(id) == OrderStatusCodes.Planned))
            AddStatus(orderId, statusIds[OrderStatusCodes.New], "Не вмістилося в новий план маршрутів");
    }

    private void AddStatus(int orderId, int statusId, string reason) =>
        db.OrderStatusHistories.Add(new OrderStatusHistory
        {
            OrderId = orderId,
            OrderStatusId = statusId,
            ChangedAt = DateTime.UtcNow,
            ChangedByUserId = currentUser.UserId,
            Reason = reason,
        });

    // Час у плані — київський (без часового поясу): дата плану + хвилини від початку доби.
    public static DateTime At(DateOnly date, double minute) => date.ToDateTime(TimeOnly.MinValue).AddMinutes(Math.Round(minute));

    // Нескінченність (усі мости закрито) у БД не запишеш — зберігаємо 0.
    public static decimal Km(double km) => double.IsFinite(km) ? Math.Round((decimal)km, 2) : 0;

    private static int Minutes(double minutes) => double.IsFinite(minutes) ? (int)Math.Round(minutes) : 0;
}
