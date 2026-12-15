using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Dtos.Courier;
using RouteUa.Application.Dtos.Planning;
using RouteUa.Application.Exceptions;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Mappings;
using RouteUa.Application.Planning;
using RouteUa.Application.Services.Outages;
using RouteUa.Domain.Constants;
using RouteUa.Domain.Entities;

namespace RouteUa.Application.Services.Planning;

// Читання для сторінки «Планування»: замовлення дня, збережений план, дорожні події, лінії маршрутів для карти.
public class PlanningQueryService(IAppDbContext db, ICurrentUser currentUser, PlanningDataLoader loader, IDistanceProvider distances,
    OutageScheduleService outages)
{
    public async Task<PlanningDayDto> GetDay(DateOnly date, CancellationToken cancellationToken)
    {
        var businessId = currentUser.GetBusinessId();
        var business = await db.Businesses.FirstAsync(b => b.Id == businessId, cancellationToken);
        var orders = await db.VwOrderDetails
            .Where(o => o.BusinessId == businessId && o.DeliveryDate == date)
            .OrderBy(o => o.OrderId)
            .ToListAsync(cancellationToken);

        var plan = await db.RoutePlans
            .Where(p => p.BusinessId == businessId && p.PlanDate == date)
            .OrderByDescending(p => p.Id)
            .Include(p => p.Routes).ThenInclude(r => r.Courier)
            .Include(p => p.Routes).ThenInclude(r => r.Vehicle)
            .Include(p => p.Routes).ThenInclude(r => r.RouteStops)
            .Include(p => p.RouteExplanations).ThenInclude(e => e.RouteStop)
            .FirstOrDefaultAsync(cancellationToken);

        var depot = new DepotDto(business.DepotAddress, business.DepotLatitude, business.DepotLongitude);
        var planDto = plan == null ? null : await ToDto(plan, orders, cancellationToken);
        var decisions = await db.Orders
            .Where(o => o.BusinessId == businessId && o.DeliveryDate == date && (o.ForcedCourierId != null || o.IgnoreLightRule || o.ExcludedFromPlan))
            .Select(o => new ManualDecisionDto(o.Id, o.ForcedCourierId, o.IgnoreLightRule, o.ExcludedFromPlan))
            .ToListAsync(cancellationToken);
        return new PlanningDayDto(date, depot, orders.Select(o => o.ToDto()).ToList(), planDto, await GetRoadEvents(date, cancellationToken),
            await GetPower(business, orders.Select(o => o.OrderId).ToList(), date, cancellationToken),
            await outages.GetStatus(date, cancellationToken), decisions);
    }

    // «Потрібен ліфт» і графік відключень будинку на дату — для значків і попапів на карті.
    private async Task<List<OrderPowerDto>> GetPower(Business business, List<int> orderIds, DateOnly date, CancellationToken cancellationToken)
    {
        var settings = PlanningDataLoader.SettingsOf(business);
        var orders = await loader.LoadOrders(orderIds, date, cancellationToken);
        return orders
            .Select(o => new OrderPowerDto(o.OrderId, ServiceTimeRules.NeedsLift(o, settings), o.Outages.Select(r => r.ToString()).ToList(), !o.OutagesKnown))
            .Where(p => p.NeedsLift || p.IsUnknown || p.Outages.Count > 0)
            .OrderBy(p => p.OrderId)
            .ToList();
    }

    // Лінія маршруту дорогами (склад → зупинки → склад). Якщо OSRM недоступний — прямі відрізки.
    public async Task<RouteLineDto> GetRouteLine(int routeId, CancellationToken cancellationToken)
    {
        var businessId = currentUser.GetBusinessId();
        var route = await db.Routes
            .Include(r => r.RoutePlan).ThenInclude(p => p.Business)
            .Include(r => r.RouteStops).ThenInclude(s => s.Order).ThenInclude(o => o.CustomerAddress).ThenInclude(ca => ca.Address)
            .FirstOrDefaultAsync(r => r.Id == routeId && r.RoutePlan.BusinessId == businessId, cancellationToken)
            ?? throw new NotFoundException("Маршрут не знайдено.");

        var depot = new GeoPoint((double)route.RoutePlan.Business.DepotLatitude, (double)route.RoutePlan.Business.DepotLongitude);
        var points = new List<GeoPoint> { depot };
        points.AddRange(RoutePoints(route, depot));
        points.Add(depot);

        var line = await distances.GetRouteLine(points, cancellationToken);
        return new RouteLineDto((line ?? points).Select(p => new[] { p.Latitude, p.Longitude }).ToList(), line != null);
    }

    // Точки зупинок по порядку; перед зупинкою нового рейсу — ще й склад.
    public static IEnumerable<GeoPoint> RoutePoints(Route route, GeoPoint depot)
    {
        foreach (var stop in route.RouteStops.OrderBy(s => s.Sequence))
        {
            if (stop.ReloadBefore) yield return depot;
            var address = stop.Order.CustomerAddress.Address;
            yield return new GeoPoint((double)address.Latitude, (double)address.Longitude);
        }
    }

    private async Task<RoutePlanDto> ToDto(RoutePlan plan, List<VwOrderDetail> orders, CancellationToken cancellationToken)
    {
        var orderById = orders.ToDictionary(o => o.OrderId);
        var seats = await SeatsByOrder(orderById.Keys, cancellationToken);
        var days = (await loader.LoadCourierDays(plan.BusinessId, plan.PlanDate, cancellationToken)).ToDictionary(d => d.CourierId);
        var positions = await LastPositions(plan, cancellationToken);
        var routes = plan.Routes.OrderBy(r => r.Id)
            .Select(r => ToDto(r, orderById, seats, days.GetValueOrDefault(r.CourierId) ?? WorkingCouriers.DayOf(r.Courier, null),
                positions.GetValueOrDefault(r.CourierId)))
            .ToList();

        var plannedIds = plan.Routes.SelectMany(r => r.RouteStops).Select(s => s.OrderId).ToHashSet();
        var unplaced = orders.Where(o => !plannedIds.Contains(o.OrderId)
                                         && o.StatusCode is OrderStatusCodes.New or OrderStatusCodes.Planned)
            .Select(o => o.OrderId).ToList();
        var explanations = plan.RouteExplanations.OrderBy(e => e.Id)
            .Select(e => new PlanExplanationDto(e.Id, e.Kind, e.Text, e.RouteStopId, e.OrderId ?? e.RouteStop?.OrderId, e.CourierId)).ToList();
        var idle = await IdleCouriers(plan, cancellationToken);

        decimal? saved = plan.NaiveKm > 0 ? Math.Round((plan.NaiveKm.Value - (plan.OptimizedKm ?? 0)) / plan.NaiveKm.Value * 100, 1) : null;
        var fuelPrice = await db.Businesses.Where(b => b.Id == plan.BusinessId).Select(b => b.FuelPricePerLiter).FirstAsync(cancellationToken);
        var fuelPer100Km = plan.Routes.Average(r => r.Vehicle.FuelPer100Km) ?? 0;   // машини без витрати (велосипед) не враховуються — як у звіті «Економія»
        decimal? savedUah = plan.NaiveKm > 0 ? Math.Round((plan.NaiveKm.Value - (plan.OptimizedKm ?? 0)) * fuelPer100Km / 100 * fuelPrice) : null;
        return new RoutePlanDto(plan.Id, plan.Status, DateTime.SpecifyKind(plan.CreatedAt, DateTimeKind.Utc),
            plan.NaiveKm, plan.OptimizedKm, plan.NaiveMinutes, plan.OptimizedMinutes, saved, savedUah, SavingNote(plan),
            plan.UndoSnapshot == null ? null : JsonSerializer.Deserialize<PlanSnapshot>(plan.UndoSnapshot)!.Action, BalanceOf(plan, routes, idle), routes, idle, unplaced, explanations,
            plan.Status == PlanningService.DispatchedStatus && !await HasStarted(plan, cancellationToken));
    }

    // Чи почали кур'єри маршрути: хтось виїхав або хоч одне замовлення плану вже не «Заплановане» (на місці, доставлено…).
    // Тоді план у чернетку не повернеш — лише «Перепланувати залишок дня».
    public async Task<bool> HasStarted(RoutePlan plan, CancellationToken cancellationToken)
    {
        if (await db.Routes.AnyAsync(r => r.RoutePlanId == plan.Id && r.ActualStart != null, cancellationToken)) return true;
        var orderIds = await db.RouteStops.Where(s => s.Route.RoutePlanId == plan.Id).Select(s => s.OrderId).ToListAsync(cancellationToken);
        return await db.VwOrderCurrentStatuses.AnyAsync(s => orderIds.Contains(s.OrderId) && s.StatusCode != OrderStatusCodes.Planned, cancellationToken);
    }

    // Пояснення різниці з «наївним» планом: без нього від'ємна економія виглядає як помилка.
    // Null — економія додатна і ручних змін не було, пояснювати нічого.
    private static string? SavingNote(RoutePlan plan)
    {
        if (plan.OptimizedKm is not { } optimized || plan.NaiveKm is not { } naive) return null;
        var manual = plan.ManualKm;
        var longer = optimized - naive;
        if (longer <= 0 && Math.Abs(manual) < 0.1m) return null;

        var parts = new List<string>();
        var balance = plan.EconomyKm == null ? 0 : Math.Max(0, optimized - manual - plan.EconomyKm.Value);
        if (Math.Abs(manual) >= 0.1m) parts.Add($"{manual:+0.#;-0.#} км — ваші ручні зміни");
        if (longer > 0)
        {
            if (balance >= 0.1m) parts.Add($"+{balance:0.#} км — заради рівномірності");
            var rules = longer - balance - Math.Max(0, manual);
            if (rules >= 0.1m) parts.Add($"+{rules:0.#} км — вікна клієнтів, світло й місткість, яких план без оптимізації не враховує");
            return $"План довший, ніж без оптимізації, на {longer:0.#} км: {string.Join(", ", parts)}.";
        }
        return $"У плані {string.Join(", ", parts)}.";
    }

    // Кур'єри на зміні, яким не дісталося маршруту, — з поясненням алгоритму (або «усе прибрано вручну»).
    private async Task<List<IdleCourierDto>> IdleCouriers(RoutePlan plan, CancellationToken cancellationToken)
    {
        var busy = plan.Routes.Where(r => r.RouteStops.Count > 0).Select(r => r.CourierId).ToHashSet();
        var working = await loader.LoadCouriers(plan.BusinessId, plan.PlanDate, [], cancellationToken);
        return working.Where(c => !busy.Contains(c.CourierId)).Select(c =>
        {
            var note = plan.RouteExplanations.FirstOrDefault(e => e.CourierId == c.CourierId
                                                                  && e.Kind is ExplanationKinds.Idle or ExplanationKinds.IdleImpossible);
            return new IdleCourierDto(c.CourierId, c.CourierName, c.VehicleName, c.CapacityKg, c.CapacitySeats, c.ShiftStart, c.ShiftEnd,
                note?.Text ?? "Зараз у цього кур'єра немає жодної зупинки.", note?.Kind != ExplanationKinds.IdleImpossible);
        }).ToList();
    }

    // Середнє завантаження і розкид — за поточним станом плану (після ручних правок теж). Незайняті кур'єри рахуються як 0 %.
    private static PlanBalanceDto BalanceOf(RoutePlan plan, List<PlanRouteDto> routes, List<IdleCourierDto> idle)
    {
        var usage = routes.Where(r => r.DropNote == null).Select(r => r.ShiftUsagePercent).Concat(idle.Where(i => i.CanServe).Select(_ => 0)).ToList();
        var spread = usage.Count < 2 ? 0 : usage.Max() - usage.Min();
        var warning = spread <= WorkloadReport.SpreadWarningPercent ? null : plan.SpreadReason ?? "маршрути змінено вручну";
        return new PlanBalanceDto(usage.Count == 0 ? 0 : (int)Math.Round(usage.Average()), spread,
            plan.EconomyKm, plan.EconomySpreadPercent, plan.EconomyKm == null ? null : plan.OptimizedKm - plan.ManualKm - plan.EconomyKm, warning);
    }

    // Остання позиція кожного кур'єра плану за день плану (київська доба → UTC). Для чернетки — не потрібна.
    private async Task<Dictionary<int, CourierPositionDto>> LastPositions(RoutePlan plan, CancellationToken cancellationToken)
    {
        if (plan.Status == PlanningService.DraftStatus) return [];
        var courierIds = plan.Routes.Select(r => r.CourierId).ToList();
        var fromUtc = KyivClock.ToUtc(plan.PlanDate, TimeOnly.MinValue);
        var toUtc = KyivClock.ToUtc(plan.PlanDate.AddDays(1), TimeOnly.MinValue);
        var rows = await db.CourierLocations
            .Where(l => courierIds.Contains(l.CourierId) && l.RecordedAt >= fromUtc && l.RecordedAt < toUtc)
            .GroupBy(l => l.CourierId)
            .Select(g => g.OrderByDescending(l => l.RecordedAt).First())
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(l => l.CourierId,
            l => new CourierPositionDto(l.Latitude, l.Longitude, DateTime.SpecifyKind(l.RecordedAt, DateTimeKind.Utc)));
    }

    private static PlanRouteDto ToDto(Route route, Dictionary<int, VwOrderDetail> orders, Dictionary<int, int> seats, CourierDay day,
        CourierPositionDto? position)
    {
        var stops = route.RouteStops.OrderBy(s => s.Sequence)
            .Where(s => orders.ContainsKey(s.OrderId))
            .Select(s => ToDto(s, orders[s.OrderId])).ToList();
        var loadKg = stops.Sum(s => s.WeightKg);
        var loadSeats = route.RouteStops.Sum(s => seats.GetValueOrDefault(s.OrderId));
        var percent = LoadPercent(route, stops, seats);

        return new PlanRouteDto(route.Id, route.CourierId, route.Courier.FullName, route.Vehicle.Name,
            route.Vehicle.CapacityKg, route.Vehicle.CapacitySeats, loadKg, loadSeats, percent,
            route.PlannedStart, route.PlannedEnd, route.PlannedKm, day.Start, day.End, ShiftUsagePercent(route, day),
            route.RouteStops.Sum(s => s.WaitMinutes), stops.Count == 0 ? 0 : 1 + stops.Count(s => s.ReloadBefore),
            route.ActualStart, route.ActualEnd, position, stops,
            day.DropReason == null ? null : day.IsWorking ? $"вибув о {day.End:HH\\:mm}: {day.DropReason}" : $"вибув: {day.DropReason}");
    }

    // Заповненість транспорту в найважчому рейсі (між рейсами кур'єр повертається на склад), %.
    private static int LoadPercent(Route route, List<PlanStopDto> stops, Dictionary<int, int> seats)
    {
        decimal kg = 0, max = 0;
        var tripSeats = 0;
        foreach (var stop in stops)
        {
            if (stop.ReloadBefore) (kg, tripSeats) = (0, 0);
            kg += stop.WeightKg;
            tripSeats += seats.GetValueOrDefault(stop.OrderId);
            if (route.Vehicle.CapacityKg > 0) max = Math.Max(max, kg / route.Vehicle.CapacityKg);
            if (route.Vehicle.CapacitySeats > 0) max = Math.Max(max, (decimal)tripSeats / route.Vehicle.CapacitySeats);
        }
        return (int)Math.Round(max * 100);
    }

    // Завантаження зміни: робочий час маршруту (дорога + обслуговування, без очікування) / тривалість зміни, %.
    private static int ShiftUsagePercent(Route route, CourierDay day)
    {
        var shiftMinutes = (day.End - day.Start).TotalMinutes;
        if (route.PlannedStart is not { } start || route.PlannedEnd is not { } end || shiftMinutes <= 0) return 0;
        var work = (end - start).TotalMinutes - route.RouteStops.Sum(s => s.WaitMinutes);
        return (int)Math.Round(work / shiftMinutes * 100);
    }

    private static PlanStopDto ToDto(RouteStop stop, VwOrderDetail order) => new(
        stop.Id, stop.Sequence, stop.OrderId, order.CustomerName, order.CustomerPhone,
        $"{order.Street}, {order.House}" + (order.Apartment != null ? $", кв. {order.Apartment}" : ""),
        order.Latitude, order.Longitude, stop.PlannedArrival, stop.ServiceMinutes, stop.NeedsLift, stop.NoPowerWarning,
        order.WindowFrom, order.WindowTo, order.TotalWeightKg ?? 0, order.Floor, order.StatusCode, stop.ActualArrival, stop.WaitMinutes, stop.ReloadBefore, stop.ManualNote);

    // Скільки «місць» (великих бутлів) у кожному замовленні.
    private async Task<Dictionary<int, int>> SeatsByOrder(IEnumerable<int> orderIds, CancellationToken cancellationToken)
    {
        var ids = orderIds.ToList();
        return await db.OrderItems
            .Where(i => ids.Contains(i.OrderId) && i.Product.UnitWeightKg >= PlanningDataLoader.SeatItemMinWeightKg)
            .GroupBy(i => i.OrderId)
            .Select(g => new { OrderId = g.Key, Seats = g.Sum(i => i.Quantity) })
            .ToDictionaryAsync(x => x.OrderId, x => x.Seats, cancellationToken);
    }

    // Підтверджені події дня для карти: координати події або її ключового об'єкта (моста).
    private async Task<List<RoadEventMapDto>> GetRoadEvents(DateOnly date, CancellationToken cancellationToken)
    {
        var events = await loader.ActiveConfirmedEvents(date)
            .Include(e => e.RoadEventType).Include(e => e.KeyLocation).Include(e => e.TelegramPost)
            .ToListAsync(cancellationToken);
        return events
            .Where(e => e.Latitude != null || e.KeyLocation != null)
            .Select(e => new RoadEventMapDto(e.Id, e.RoadEventType.Name, e.LocationText, e.Severity,
                e.Latitude ?? e.KeyLocation!.Latitude, e.Longitude ?? e.KeyLocation!.Longitude, PlanningDataLoader.Source(e)))
            .ToList();
    }
}
