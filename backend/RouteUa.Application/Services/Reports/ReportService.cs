using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Dtos.Reports;
using RouteUa.Application.Exceptions;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Planning;
using RouteUa.Application.Reports;
using RouteUa.Application.Services.Planning;
using RouteUa.Domain.Constants;

namespace RouteUa.Application.Services.Reports;

// Звіти за період (диспетчер і власник): читає з БД «сирі» дані, рахує — ReportCalculator.
// Враховуються лише плани, відправлені кур'єрам (чернетку ніхто не виконував).
public class ReportService(IAppDbContext db, ICurrentUser currentUser)
{
    public async Task<DeliveriesReportDto> GetDeliveries(ReportFilterDto filter, CancellationToken cancellationToken) =>
        ReportCalculator.BuildDeliveries(await LoadDeliveries(filter, cancellationToken));

    public async Task<CouriersReportDto> GetCouriers(ReportFilterDto filter, CancellationToken cancellationToken) =>
        ReportCalculator.BuildCouriers(await LoadCourierRoutes(filter, cancellationToken));

    public async Task<SavingsReportDto> GetSavings(ReportFilterDto filter, CancellationToken cancellationToken)
    {
        var businessId = currentUser.GetBusinessId();
        var fuelPrice = await db.Businesses.Where(b => b.Id == businessId).Select(b => b.FuelPricePerLiter).FirstAsync(cancellationToken);
        return ReportCalculator.BuildSavings(await LoadSavings(filter, businessId, cancellationToken), fuelPrice);
    }

    public async Task<ImpactReportDto> GetImpact(ReportFilterDto filter, CancellationToken cancellationToken)
    {
        var businessId = currentUser.GetBusinessId();
        var facts = await db.RouteExplanations
            .Where(e => e.RoutePlan.BusinessId == businessId && e.RoutePlan.Status != PlanningService.DraftStatus
                        && e.RoutePlan.PlanDate >= filter.From && e.RoutePlan.PlanDate <= filter.To
                        && (e.Kind == ExplanationKinds.Outage || e.Kind == ExplanationKinds.RoadEvent))
            .Select(e => new ExplanationFact(e.RoutePlan.PlanDate, e.Kind, e.RouteStopId,
                e.RouteStop != null ? e.RouteStop.RouteId : null, e.Text))
            .ToListAsync(cancellationToken);
        return ReportCalculator.BuildImpact(facts);
    }

    public async Task<PayoutsReportDto> GetPayouts(ReportFilterDto filter, CancellationToken cancellationToken)
    {
        var businessId = currentUser.GetBusinessId();
        var rows = await db.CourierPayouts
            .Where(p => p.Route.RoutePlan.BusinessId == businessId
                        && p.Route.RoutePlan.PlanDate >= filter.From && p.Route.RoutePlan.PlanDate <= filter.To
                        && (filter.CourierId == null || p.Route.CourierId == filter.CourierId))
            .Select(p => new PayoutRowDto(p.Id, p.Route.RoutePlan.PlanDate, p.Route.CourierId, p.Route.Courier.FullName,
                p.Km, p.Deliveries, p.Hours, p.FloorsOnFoot, p.Amount, p.IsPaid, p.PaidAt))
            .ToListAsync(cancellationToken);
        return ReportCalculator.BuildPayouts(rows.Select(r => r with { PaidAt = Utc(r.PaidAt) }).ToList());
    }

    // Позначка «виплачено» (лише власник — перевірка ролі в контролері).
    public async Task<PayoutRowDto> SetPaid(int payoutId, bool isPaid, CancellationToken cancellationToken)
    {
        var businessId = currentUser.GetBusinessId();
        var payout = await db.CourierPayouts
            .Include(p => p.Route).ThenInclude(r => r.RoutePlan)
            .Include(p => p.Route).ThenInclude(r => r.Courier)
            .FirstOrDefaultAsync(p => p.Id == payoutId && p.Route.RoutePlan.BusinessId == businessId, cancellationToken)
            ?? throw new NotFoundException("Виплату не знайдено.");
        payout.IsPaid = isPaid;
        payout.PaidAt = isPaid ? DateTime.UtcNow : null;
        await db.SaveChangesAsync(cancellationToken);
        return new PayoutRowDto(payout.Id, payout.Route.RoutePlan.PlanDate, payout.Route.CourierId, payout.Route.Courier.FullName,
            payout.Km, payout.Deliveries, payout.Hours, payout.FloorsOnFoot, payout.Amount, payout.IsPaid, Utc(payout.PaidAt));
    }

    // «Виплатити все»: позначає виплаченими ще не виплачені нарахування зі списку (чужого бізнесу — пропускає).
    public async Task<PayoutsPaidDto> PayAll(PayoutsPayDto dto, CancellationToken cancellationToken)
    {
        var businessId = currentUser.GetBusinessId();
        var payouts = await db.CourierPayouts
            .Where(p => dto.Ids.Contains(p.Id) && !p.IsPaid && p.Route.RoutePlan.BusinessId == businessId)
            .ToListAsync(cancellationToken);
        foreach (var payout in payouts)
        {
            payout.IsPaid = true;
            payout.PaidAt = DateTime.UtcNow;
        }
        await db.SaveChangesAsync(cancellationToken);
        return new PayoutsPaidDto(payouts.Count, payouts.Sum(p => p.Amount));
    }

    // ---------- Завантаження даних ----------

    private async Task<List<DeliveryFact>> LoadDeliveries(ReportFilterDto filter, CancellationToken cancellationToken)
    {
        var businessId = currentUser.GetBusinessId();
        var orders = await db.VwOrderDetails
            .Where(o => o.BusinessId == businessId && o.DeliveryDate >= filter.From && o.DeliveryDate <= filter.To
                        && (filter.Status == null || o.StatusCode == filter.Status))
            .ToListAsync(cancellationToken);

        // Хто віз і коли (з відправлених планів за період).
        var stops = (await db.RouteStops
            .Where(s => s.Route.RoutePlan.BusinessId == businessId && s.Route.RoutePlan.Status != PlanningService.DraftStatus
                        && s.Route.RoutePlan.PlanDate >= filter.From && s.Route.RoutePlan.PlanDate <= filter.To)
            .Select(s => new { s.OrderId, s.Route.CourierId, s.Route.Courier.FullName, s.PlannedArrival, s.ActualArrival })
            .ToListAsync(cancellationToken))
            .GroupBy(s => s.OrderId).ToDictionary(g => g.Key, g => g.Last());

        // Причина останнього «Не вдалося» для кожного замовлення.
        var failReasons = (await db.OrderStatusHistories
            .Where(h => h.Order.BusinessId == businessId && h.Order.DeliveryDate >= filter.From && h.Order.DeliveryDate <= filter.To
                        && h.OrderStatus.Code == OrderStatusCodes.Failed)
            .Select(h => new { h.OrderId, h.Id, h.ChangedAt, h.Reason })
            .ToListAsync(cancellationToken))
            .GroupBy(h => h.OrderId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(h => h.ChangedAt).ThenByDescending(h => h.Id).First().Reason);

        return orders
            .Select(o => (Order: o, Stop: stops.GetValueOrDefault(o.OrderId)))
            .Where(x => filter.CourierId == null || x.Stop?.CourierId == filter.CourierId)
            .Select(x => new DeliveryFact(x.Order.DeliveryDate, x.Order.OrderId, x.Order.CustomerName,
                $"{x.Order.Street}, {x.Order.House}" + (x.Order.Apartment != null ? $", кв. {x.Order.Apartment}" : ""),
                x.Stop?.FullName, x.Order.StatusCode ?? OrderStatusCodes.New, x.Order.StatusName ?? "",
                failReasons.GetValueOrDefault(x.Order.OrderId), x.Order.WindowFrom, x.Order.WindowTo,
                x.Stop?.PlannedArrival, x.Stop?.ActualArrival))
            .ToList();
    }

    private async Task<List<CourierRouteFact>> LoadCourierRoutes(ReportFilterDto filter, CancellationToken cancellationToken)
    {
        var businessId = currentUser.GetBusinessId();
        var routes = await db.Routes
            .Where(r => r.RoutePlan.BusinessId == businessId && r.RoutePlan.Status != PlanningService.DraftStatus
                        && r.RoutePlan.PlanDate >= filter.From && r.RoutePlan.PlanDate <= filter.To
                        && (filter.CourierId == null || r.CourierId == filter.CourierId))
            .Select(r => new
            {
                r.Id, r.CourierId, r.Courier.FullName, r.RoutePlan.PlanDate, Payout = r.CourierPayout,
                r.Courier.DefaultShiftStart, r.Courier.DefaultShiftEnd,
                OrderIds = r.RouteStops.Select(s => s.OrderId).ToList(),
            })
            .ToListAsync(cancellationToken);

        var failed = await FailedOrderIds(businessId, filter, cancellationToken);
        var courierIds = routes.Select(r => r.CourierId).Distinct().ToList();
        var shifts = await db.CourierShifts
            .Where(s => courierIds.Contains(s.CourierId) && s.ShiftDate >= filter.From && s.ShiftDate <= filter.To)
            .ToDictionaryAsync(s => (s.CourierId, s.ShiftDate), cancellationToken);

        return routes.Select(r =>
        {
            // Тривалість зміни: окрема зміна на дату (CourierShifts) або типова зміна кур'єра.
            var shift = shifts.GetValueOrDefault((r.CourierId, r.PlanDate));
            var shiftHours = (decimal)((shift?.EndTime ?? r.DefaultShiftEnd) - (shift?.StartTime ?? r.DefaultShiftStart)).TotalHours;
            return new CourierRouteFact(r.CourierId, r.FullName, r.PlanDate, r.Payout != null,
                r.Payout?.Km ?? 0, r.Payout?.Hours ?? 0, r.Payout?.Deliveries ?? 0, r.OrderIds.Count(failed.Contains),
                r.Payout?.Amount ?? 0, shiftHours);
        }).ToList();
    }

    // Замовлення періоду, поточний статус яких — «Не вдалося».
    private async Task<HashSet<int>> FailedOrderIds(int businessId, ReportFilterDto filter, CancellationToken cancellationToken) =>
        (await (from status in db.VwOrderCurrentStatuses
                join order in db.Orders on status.OrderId equals order.Id
                where order.BusinessId == businessId && order.DeliveryDate >= filter.From && order.DeliveryDate <= filter.To
                      && status.StatusCode == OrderStatusCodes.Failed
                select status.OrderId).ToListAsync(cancellationToken)).ToHashSet();

    private async Task<List<PlanSavingFact>> LoadSavings(ReportFilterDto filter, int businessId, CancellationToken cancellationToken)
    {
        var plans = await (from saving in db.VwPlanSavings
                           join plan in db.RoutePlans on saving.RoutePlanId equals plan.Id
                           where saving.BusinessId == businessId && saving.PlanDate >= filter.From && saving.PlanDate <= filter.To
                                 && plan.Status != PlanningService.DraftStatus
                           select new
                           {
                               plan.Id, saving.PlanDate, saving.NaiveKm, saving.OptimizedKm, plan.NaiveMinutes, plan.OptimizedMinutes,
                               Fuel = plan.Routes.Average(r => r.Vehicle.FuelPer100Km),   // AVG у SQL пропускає машини без витрати (велосипед)
                           }).ToListAsync(cancellationToken);
        return plans.Select(p => new PlanSavingFact(p.PlanDate, p.NaiveKm ?? 0, p.OptimizedKm ?? 0, p.NaiveMinutes ?? 0, p.OptimizedMinutes ?? 0,
            p.Fuel ?? 0)).ToList();
    }

    private static DateTime? Utc(DateTime? value) => value is { } v ? DateTime.SpecifyKind(v, DateTimeKind.Utc) : null;
}
