using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Common;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Planning;
using RouteUa.Domain.Constants;
using RouteUa.Domain.Entities;

namespace RouteUa.Application.Services.Planning;

// Кожне замовлення — окрема зупинка (сусідні в одному будинку RouteTimeline рахує як один візит).
public class PlanWorkspace
{
    public required RoutePlan Plan { get; init; }
    public required PlanningSettings Settings { get; init; }
    public required List<PlanningCourier> Couriers { get; init; }
    public required Dictionary<int, PlanningStop> Stops { get; init; }
    public required TravelMatrix Matrix { get; init; }

    public PlanningCourier? Courier(int courierId) => Couriers.FirstOrDefault(c => c.CourierId == courierId);

    public Dictionary<int, List<int>> Layout()
    {
        var layout = Couriers.ToDictionary(c => c.CourierId, _ => new List<int>());
        foreach (var route in Plan.Routes)
            layout[route.CourierId] = route.RouteStops.OrderBy(s => s.Sequence).Select(s => s.OrderId).ToList();
        return layout;
    }

    public PlannedRoute Timeline(PlanningCourier courier, IEnumerable<int> orderIds) =>
        RouteTimeline.Calculate(courier, orderIds.Select(id => Stops[id]).ToList(), Matrix, Settings);

    public (int Position, PlannedRoute Route) BestPlace(PlanningCourier courier, IReadOnlyList<int> orderIds, int orderId)
    {
        var best = (Position: 0, Violations: int.MaxValue, Cost: double.MaxValue);
        for (var position = 0; position <= orderIds.Count; position++)
        {
            var metrics = RouteTimeline.Measure(courier, With(orderIds, position, orderId).Select(id => Stops[id]).ToList(), Matrix, Settings);
            var cost = PlanCost.Route(metrics);
            if (metrics.Violations < best.Violations || (metrics.Violations == best.Violations && cost < best.Cost - 1e-9))
                best = (position, metrics.Violations, cost);
        }
        return (best.Position, Timeline(courier, With(orderIds, best.Position, orderId)));
    }

    public void Change(int orderId, Func<PlanningOrder, PlanningOrder> change) =>
        Stops[orderId] = new PlanningStop(Stops[orderId].Index, [change(Stops[orderId].First)]);

    public static List<int> With(IReadOnlyList<int> orderIds, int position, int orderId)
    {
        var result = orderIds.ToList();
        result.Insert(position, orderId);
        return result;
    }
}

public class PlanWorkspaceLoader(IAppDbContext db, ICurrentUser currentUser, PlanningDataLoader loader, IDistanceProvider distances)
{
    public async Task<Result<PlanWorkspace>> Load(DateOnly date, CancellationToken cancellationToken)
    {
        var businessId = currentUser.GetBusinessId();
        var plan = await db.RoutePlans.Where(p => p.BusinessId == businessId && p.PlanDate == date)
            .OrderByDescending(p => p.Id)
            .Include(p => p.Business)
            .Include(p => p.Routes).ThenInclude(r => r.RouteStops)
            .FirstOrDefaultAsync(cancellationToken);
        if (plan == null) return Refusal.Conflict($"План на {date:dd.MM.yyyy} ще не сформовано — спершу натисніть «Сформувати маршрути».");
        if (plan.Status != PlanningService.DraftStatus)
            return Refusal.Conflict("План уже відправлено кур'єрам. Щоб змінити маршрути вручну, поверніть план у чернетку або скористайтеся «Перепланувати залишок дня».");

        var placed = plan.Routes.SelectMany(r => r.RouteStops).Select(s => s.OrderId).ToList();
        var waiting = await db.Orders
            .Where(o => o.BusinessId == businessId && o.DeliveryDate == date
                        && db.VwOrderCurrentStatuses.Any(s => s.OrderId == o.Id
                                                              && (s.StatusCode == OrderStatusCodes.New || s.StatusCode == OrderStatusCodes.Planned)))
            .Select(o => o.Id).ToListAsync(cancellationToken);
        return await Build(plan, placed.Union(waiting).ToList(), cancellationToken);
    }

    public async Task<PlanWorkspace> Build(RoutePlan plan, List<int> orderIds, CancellationToken cancellationToken)
    {
        var business = plan.Business;
        var orders = await loader.LoadOrders(orderIds, plan.PlanDate, cancellationToken);
        var merged = StopMerger.Merge(orders);
        var depot = new GeoPoint((double)business.DepotLatitude, (double)business.DepotLongitude);
        var bridges = await loader.LoadBridges(plan.PlanDate, cancellationToken);
        var couriers = await loader.LoadCouriers(business.Id, plan.PlanDate, [], cancellationToken);
        await AddCouriersFromPlan(plan, couriers, cancellationToken);
        return new PlanWorkspace
        {
            Plan = plan,
            Settings = PlanningDataLoader.SettingsOf(business),
            Couriers = couriers,
            Stops = merged.SelectMany(m => m.Orders.Select(o => new PlanningStop(m.Index, [o]))).ToDictionary(s => s.First.OrderId),
            Matrix = await PlanningMatrix.Build(distances, depot, merged, bridges, cancellationToken),
        };
    }

    private async Task AddCouriersFromPlan(RoutePlan plan, List<PlanningCourier> couriers, CancellationToken cancellationToken)
    {
        foreach (var route in plan.Routes.Where(r => couriers.All(c => c.CourierId != r.CourierId)).ToList())
        {
            var courier = await db.Couriers.FirstAsync(c => c.Id == route.CourierId, cancellationToken);
            var vehicle = await db.Vehicles.Include(v => v.VehicleType).FirstAsync(v => v.Id == route.VehicleId, cancellationToken);
            couriers.Add(WorkingCouriers.ToCourier(WorkingCouriers.DayOf(courier, null), PlanningDataLoader.ToVehicle(vehicle)));
        }
    }
}
