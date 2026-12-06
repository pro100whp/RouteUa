using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Dtos.Planning;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Planning;
using RouteUa.Domain.Constants;
using RouteUa.Domain.Entities;
using RouteUa.Domain.Rules;

namespace RouteUa.Application.Services.Planning;

// Дані для алгоритму + примітки до плану (наприклад, кур'єр без транспорту).
public record PlanningData(PlanningInput Input, IReadOnlyList<BridgeStatus> Bridges, List<PlanExplanation> Notes);

// Читає з БД усе, що потрібно алгоритму, і перетворює на прості моделі Application/Planning.
// Сам алгоритм БД не бачить — так його легко тестувати.
public class PlanningDataLoader(IAppDbContext db)
{
    public const decimal SeatItemMinWeightKg = 10;   // одне «місце» в транспорті — один великий бутель (від 10 кг)

    public async Task<PlanningData> Load(Business business, DateOnly date, PlanBuildRequestDto request, CancellationToken cancellationToken)
    {
        var orderIds = await db.VwOrderDetails
            .Where(o => o.BusinessId == business.Id && o.DeliveryDate == date
                        && (o.StatusCode == OrderStatusCodes.New || o.StatusCode == OrderStatusCodes.Planned))
            .Select(o => o.OrderId)
            .ToListAsync(cancellationToken);

        var orders = await LoadOrders(orderIds, date, cancellationToken);
        var notes = new List<PlanExplanation>();
        var couriers = await LoadCouriers(business.Id, request, notes, cancellationToken);
        var settings = new PlanningSettings(business.LiftFloorThreshold, business.LiftWeightThresholdKg);
        var depot = new GeoPoint((double)business.DepotLatitude, (double)business.DepotLongitude);

        var input = new PlanningInput(depot, couriers, StopMerger.Merge(orders), settings);
        return new PlanningData(input, await LoadBridges(date, cancellationToken), notes);
    }

    // Замовлення з адресою, вагою, «місцями» і графіком відключень будинку на цю дату.
    public async Task<List<PlanningOrder>> LoadOrders(IReadOnlyCollection<int> orderIds, DateOnly date, CancellationToken cancellationToken)
    {
        var orders = await db.Orders
            .Where(o => orderIds.Contains(o.Id))
            .Include(o => o.CustomerAddress).ThenInclude(ca => ca.Address)
            .Include(o => o.OrderItems).ThenInclude(i => i.Product)
            .ToListAsync(cancellationToken);

        var addressIds = orders.Select(o => o.CustomerAddress.AddressId).Distinct().ToList();
        var outages = (await db.OutageSchedules
                .Where(s => s.OutageDate == date && addressIds.Contains(s.AddressId))
                .ToListAsync(cancellationToken))
            .GroupBy(s => s.AddressId)
            .ToDictionary(g => g.Key, g => g.OrderBy(s => s.OffFrom).Select(s => new TimeRange(s.OffFrom, s.OffTo)).ToList());

        return orders.Select(o => ToPlanningOrder(o, outages.GetValueOrDefault(o.CustomerAddress.AddressId) ?? [])).ToList();
    }

    private static PlanningOrder ToPlanningOrder(Order order, List<TimeRange> outages)
    {
        var address = order.CustomerAddress.Address;
        var bank = address.RiverBank ?? RiverBankDetector.Detect((double)address.Latitude, (double)address.Longitude);
        return new PlanningOrder(
            order.Id, address.Id, $"{address.Street}, {address.House}",
            new GeoPoint((double)address.Latitude, (double)address.Longitude), bank,
            order.CustomerAddress.Floor, address.HasLift,
            order.OrderItems.Sum(i => i.Quantity * i.Product.UnitWeightKg),
            order.OrderItems.Where(i => i.Product.UnitWeightKg >= SeatItemMinWeightKg).Sum(i => i.Quantity),
            order.WindowFrom, order.WindowTo, outages);
    }

    // Кур'єрам по черзі видаємо транспорт: найбільша машина — першому. Маршрут у БД вимагає машину,
    // тож кур'єр без транспорту в план не потрапляє (про це — пояснення).
    private async Task<List<PlanningCourier>> LoadCouriers(int businessId, PlanBuildRequestDto request, List<PlanExplanation> notes, CancellationToken cancellationToken)
    {
        var couriers = await db.Couriers
            .Where(c => c.BusinessId == businessId && c.IsActive)
            .Where(c => request.CourierIds == null || request.CourierIds.Contains(c.Id))
            .OrderBy(c => c.Id).ToListAsync(cancellationToken);
        var vehicles = await db.Vehicles
            .Where(v => v.BusinessId == businessId && v.IsActive)
            .OrderByDescending(v => v.CapacityKg).ThenBy(v => v.Id).ToListAsync(cancellationToken);

        var shiftStart = request.ShiftStart ?? PlanningSettings.DefaultShiftStart;
        var shiftEnd = request.ShiftEnd ?? PlanningSettings.DefaultShiftEnd;
        foreach (var courier in couriers.Skip(vehicles.Count))
            notes.Add(new PlanExplanation(ExplanationKinds.Capacity,
                $"{courier.FullName} не задіяний: транспорту лише {vehicles.Count} на {couriers.Count} кур'єрів."));

        return couriers.Zip(vehicles, (c, v) => new PlanningCourier(
            c.Id, c.FullName, v.Id, v.Name, v.CapacityKg, v.CapacitySeats, shiftStart, shiftEnd)).ToList();
    }

    // Мости і найсерйозніша підтверджена подія на кожному в цей день.
    public async Task<List<BridgeStatus>> LoadBridges(DateOnly date, CancellationToken cancellationToken)
    {
        var bridges = await db.KeyLocations.Where(k => k.Kind == "Bridge").ToListAsync(cancellationToken);
        var events = await ActiveConfirmedEvents(date)
            .Where(e => e.KeyLocationId != null)
            .Include(e => e.RoadEventType).Include(e => e.TelegramPost)
            .ToListAsync(cancellationToken);

        return bridges.Select(b =>
        {
            var worst = events.Where(e => e.KeyLocationId == b.Id).MaxBy(e => SeverityRank(e.Severity));
            return new BridgeStatus(b.Name, new GeoPoint((double)b.Latitude, (double)b.Longitude),
                worst?.Severity, worst == null ? null : $"{LowerFirst(worst.RoadEventType.Name)}, джерело: {Source(worst)}");
        }).ToList();
    }

    // Підтверджені події, що діють у цей день. Без часу завершення подія «згасає» через 2 год.
    public IQueryable<RoadEvent> ActiveConfirmedEvents(DateOnly date)
    {
        var dayStart = KyivClock.ToUtc(date, TimeOnly.MinValue);
        var dayEnd = dayStart.AddDays(1);
        return db.RoadEvents.Where(e => e.Status == "Confirmed" && e.StartsAt < dayEnd
                                        && (e.EndsAt ?? e.StartsAt.AddHours(2)) > dayStart);
    }

    public static string Source(RoadEvent roadEvent) => roadEvent.TelegramPost?.Url ?? "введено вручну";

    // «Ремонт дороги» → «ремонт дороги» посеред речення; абревіатури («ДТП») не чіпаємо.
    private static string LowerFirst(string text) =>
        text.Length > 1 && char.IsLower(text[1]) ? char.ToLowerInvariant(text[0]) + text[1..] : text;

    private static int SeverityRank(string severity) => severity switch { "High" => 3, "Medium" => 2, _ => 1 };
}
