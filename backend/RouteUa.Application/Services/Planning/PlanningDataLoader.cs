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

    public async Task<PlanningData> Load(Business business, DateOnly date, CancellationToken cancellationToken)
    {
        var orderIds = await db.VwOrderDetails
            .Where(o => o.BusinessId == business.Id && o.DeliveryDate == date
                        && (o.StatusCode == OrderStatusCodes.New || o.StatusCode == OrderStatusCodes.Planned))
            .Select(o => o.OrderId)
            .ToListAsync(cancellationToken);

        var all = await LoadOrders(orderIds, date, cancellationToken);
        var notes = new List<PlanExplanation>();

        // «Прибрано вручну» — не плануємо; видно в «Не розміщено» з цією причиною.
        var excluded = await db.Orders.Where(o => orderIds.Contains(o.Id) && o.ExcludedFromPlan).Select(o => o.Id).ToListAsync(cancellationToken);
        notes.AddRange(excluded.Select(ExcludedNote));
        var orders = all.Where(o => !excluded.Contains(o.OrderId)).ToList();
        var retries = orders.Where(o => o.IsRetry).Select(o => $"№{o.OrderId}").ToList();
        if (retries.Count > 0)
            notes.Add(new PlanExplanation(ExplanationKinds.Summary,
                $"Повторні спроби невдалих доставок ({string.Join(", ", retries)}) розміщуються першими."));
        var couriers = await LoadCouriers(business.Id, date, notes, cancellationToken);
        // Кур'єр, за яким закріплено замовлення, цього дня не працює — хай вирішує алгоритм.
        foreach (var lost in orders.Where(o => o.ForcedCourierId is { } id && couriers.All(c => c.CourierId != id)).ToList())
        {
            notes.Add(new PlanExplanation(ExplanationKinds.Manual,
                $"№{lost.OrderId} було закріплено за кур'єром, який цього дня не працює, — кур'єра вибрав алгоритм.", lost.OrderId));
            orders[orders.IndexOf(lost)] = lost with { ForcedCourierId = null };
        }
        var settings = SettingsOf(business);
        var depot = new GeoPoint((double)business.DepotLatitude, (double)business.DepotLongitude);

        var input = new PlanningInput(depot, couriers, StopMerger.Merge(orders), settings);
        return new PlanningData(input, await LoadBridges(date, cancellationToken), notes);
    }

    public static PlanExplanation ExcludedNote(int orderId) =>
        new(ExplanationKinds.Manual, $"№{orderId} прибрано з маршруту вручну — алгоритм його не планує, доки ви не додасте його знову.", orderId);

    // Налаштування бізнесу для алгоритму: пороги «потрібен ліфт» і пріоритет рівномірності.
    public static PlanningSettings SettingsOf(Business business) =>
        new(business.LiftFloorThreshold, business.LiftWeightThresholdKg, business.BalancePriority);

    // Замовлення з адресою, вагою, «місцями» і графіком відключень будинку на цю дату.
    public async Task<List<PlanningOrder>> LoadOrders(IReadOnlyCollection<int> orderIds, DateOnly date, CancellationToken cancellationToken)
    {
        var orders = await db.Orders
            .Where(o => orderIds.Contains(o.Id))
            .Include(o => o.CustomerAddress).ThenInclude(ca => ca.Address)
            .Include(o => o.OrderItems).ThenInclude(i => i.Product)
            .ToListAsync(cancellationToken);

        var addressIds = orders.Select(o => o.CustomerAddress.AddressId).Distinct().ToList();
        var outages = await LoadOutages(addressIds, date, cancellationToken);
        // Графік на завтра — щоб запропонувати вікно зі світлом для «потрібен ліфт», яке сьогодні не вмістилось.
        var tomorrow = await LoadOutages(addressIds, date.AddDays(1), cancellationToken);

        return orders.Select(o => ToPlanningOrder(o,
            outages.GetValueOrDefault(o.CustomerAddress.AddressId),
            tomorrow.GetValueOrDefault(o.CustomerAddress.AddressId))).ToList();
    }

    // Відключення будинків на дату: адреса → проміжки «немає світла» (порожньо — перевірено, відключень немає).
    // Адреси з невідомим графіком у словник не потрапляють.
    private async Task<Dictionary<int, List<TimeRange>>> LoadOutages(List<int> addressIds, DateOnly date, CancellationToken cancellationToken)
    {
        var result = (await db.OutageSchedules
                .Where(s => s.OutageDate == date && addressIds.Contains(s.AddressId))
                .ToListAsync(cancellationToken))
            .GroupBy(s => s.AddressId)
            .ToDictionary(g => g.Key, g => g.OrderBy(s => s.OffFrom).Select(s => new TimeRange(s.OffFrom, s.OffTo)).ToList());
        var withoutOutages = await db.OutageChecks
            .Where(c => c.OutageDate == date && c.Error == null && addressIds.Contains(c.AddressId))
            .Select(c => c.AddressId).ToListAsync(cancellationToken);
        foreach (var id in withoutOutages) result.TryAdd(id, []);
        return result;
    }

    // outages / tomorrowOutages = null — графік будинку на цей день невідомий.
    private static PlanningOrder ToPlanningOrder(Order order, List<TimeRange>? outages, List<TimeRange>? tomorrowOutages)
    {
        var address = order.CustomerAddress.Address;
        var bank = address.RiverBank ?? RiverBankDetector.Detect((double)address.Latitude, (double)address.Longitude);
        return new PlanningOrder(
            order.Id, address.Id, $"{address.Street}, {address.House}",
            new GeoPoint((double)address.Latitude, (double)address.Longitude), bank,
            order.CustomerAddress.Floor, address.HasLift,
            order.OrderItems.Sum(i => i.Quantity * i.Product.UnitWeightKg),
            order.OrderItems.Where(i => i.Product.UnitWeightKg >= SeatItemMinWeightKg).Sum(i => i.Quantity),
            order.WindowFrom, order.WindowTo, outages ?? [], tomorrowOutages, order.RetryNumber > 0,
            order.IgnoreLightRule, order.ForcedCourierId, OutagesKnown: outages != null);
    }

    // Працюючі кур'єри з годинами зміни і машиною (див. WorkingCouriers). Маршрут у БД вимагає машину,
    // тож кур'єр без вільного транспорту в план не потрапляє (про це — примітка).
    public async Task<List<PlanningCourier>> LoadCouriers(int businessId, DateOnly date, List<PlanExplanation> notes, CancellationToken cancellationToken)
    {
        var days = await LoadCourierDays(businessId, date, cancellationToken);
        var vehicles = await db.Vehicles
            .Where(v => v.BusinessId == businessId && v.IsActive)
            .Select(v => new PlanningVehicle(v.Id, v.Name, v.CapacityKg, v.CapacitySeats, v.VehicleType.Name == VehicleTypeNames.Bicycle))
            .ToListAsync(cancellationToken);

        foreach (var day in days.Where(d => !d.IsWorking))
            notes.Add(new PlanExplanation(ExplanationKinds.Summary, $"{day.CourierName} цього дня не працює."));
        return WorkingCouriers.Resolve(days, vehicles, notes);
    }

    public static PlanningVehicle ToVehicle(Vehicle v) =>
        new(v.Id, v.Name, v.CapacityKg, v.CapacitySeats, v.VehicleType?.Name == VehicleTypeNames.Bicycle);

    // Дні всіх активних кур'єрів бізнесу на дату: запис CourierShifts або типова зміна.
    public async Task<List<CourierDay>> LoadCourierDays(int businessId, DateOnly date, CancellationToken cancellationToken)
    {
        var couriers = await db.Couriers
            .Where(c => c.BusinessId == businessId && c.IsActive)
            .OrderBy(c => c.Id).ToListAsync(cancellationToken);
        var ids = couriers.Select(c => c.Id).ToList();
        var shifts = await db.CourierShifts
            .Where(s => s.ShiftDate == date && ids.Contains(s.CourierId))
            .ToDictionaryAsync(s => s.CourierId, cancellationToken);

        return couriers.Select(c => WorkingCouriers.DayOf(c, shifts.GetValueOrDefault(c.Id))).ToList();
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
