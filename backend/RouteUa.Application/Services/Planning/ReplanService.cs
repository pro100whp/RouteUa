using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Couriers;
using RouteUa.Application.Dtos.Planning;
using RouteUa.Application.Common;
using RouteUa.Application.Exceptions;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Planning;
using RouteUa.Application.Services.CourierApp;
using RouteUa.Domain.Constants;
using RouteUa.Domain.Entities;
using RouteUa.Domain.Rules;

namespace RouteUa.Application.Services.Planning;

// «Перепланувати залишок дня» для відправленого сьогоднішнього плану (алгоритм — DayReplanner).
// Беремо лише недоставлені зупинки (статус «Заплановане»). Виконані («Доставлено», «Не вдалося», «Скасоване»)
// і ті, де кур'єр зараз «На місці», не змінюються: ні кур'єр, ні порядок, ні час.
// Кур'єр продовжує з місця, де він зараз: зупинка «На місці», остання позиція з телефона або остання виконана зупинка
// (що новіше), інакше — зі складу. Враховуються підтверджені дорожні події на цей момент і кур'єри, які вибули.
public class ReplanService(
    IAppDbContext db, ICurrentUser currentUser, PlanningDataLoader loader, IDistanceProvider distances, PlanningQueryService query)
{
    public async Task<Result<PlanningDayDto>> Replan(DateOnly date, ReplanDto dto, CancellationToken cancellationToken)
    {
        if (await Run(date, dto, KyivClock.Now, cancellationToken) is { } refusal) return refusal;
        return await query.GetDay(date, cancellationToken);
    }

    // now — київський час «зараз»; окремий параметр, щоб тести не залежали від години запуску.
    public async Task<Refusal?> Run(DateOnly date, ReplanDto dto, DateTime now, CancellationToken cancellationToken)
    {
        if (date != DateOnly.FromDateTime(now)) return Refusal.BadRequest("Перепланувати можна лише сьогоднішній план.");
        var businessId = currentUser.GetBusinessId();
        var plan = await db.RoutePlans.Where(p => p.BusinessId == businessId && p.PlanDate == date)
                       .OrderByDescending(p => p.Id)
                       .Include(p => p.Business)
                       .Include(p => p.Routes).ThenInclude(r => r.Courier)
                       .Include(p => p.Routes).ThenInclude(r => r.Vehicle).ThenInclude(v => v.VehicleType)
                       .Include(p => p.Routes).ThenInclude(r => r.RouteStops)
                       .FirstOrDefaultAsync(cancellationToken);
        if (plan == null) return Refusal.Conflict("План на сьогодні ще не сформовано.");
        if (plan.Status == PlanningService.DraftStatus)
            return Refusal.Conflict("План ще не відправлено кур'єрам — просто сформуйте маршрути заново.");
        if (plan.Status == CourierStopService.CompletedStatus)
            return Refusal.Conflict("Усі маршрути дня вже завершено.");

        var nowTime = new TimeOnly(now.Hour, now.Minute);
        var dropped = dto.DroppedCourierIds.ToHashSet();
        if (dropped.Any(id => plan.Routes.All(r => r.CourierId != id)))
            return Refusal.BadRequest("«Вибув сьогодні» можна позначити лише кур'єра з маршрутом у цьому плані.");

        var allStops = plan.Routes.SelectMany(r => r.RouteStops).ToList();
        var statuses = await CurrentOrderStatuses.Load(db, allStops.Select(s => s.OrderId).ToList(), cancellationToken);
        var remaining = allStops.Where(s => statuses.GetValueOrDefault(s.OrderId)?.Code == OrderStatusCodes.Planned).ToList();
        if (remaining.Count == 0)
            return Refusal.BadRequest("Недоставлених зупинок немає — переплановувати нічого (виконані й ті, де кур'єр на місці, не змінюються).");

        var days = (await loader.LoadCourierDays(businessId, date, cancellationToken)).ToDictionary(d => d.CourierId);
        await MarkDropped(dropped, days, date, nowTime, dto.DropReason, cancellationToken);

        // Хто продовжує: не вибув, маршрут не завершено, зміна ще триває.
        var available = plan.Routes.Where(r => !dropped.Contains(r.CourierId) && r.ActualEnd == null
                                               && days.GetValueOrDefault(r.CourierId) is { IsWorking: true } day && day.End > nowTime)
            .OrderBy(r => r.Id).ToList();

        // Нікому їхати (усі зміни закінчились) — план не чіпаємо, інакше він просто спорожніє.
        if (available.Count == 0)
            return Refusal.Conflict($"Передати {remaining.Count} недоставлених зупинок нікому: зараз немає жодного кур'єра на зміні. " +
                                    "План лишився без змін. Продовжте комусь зміну в блоці «Хто працює» або перенесіть ці замовлення на іншу дату.");

        // Недоставлені замовлення → зупинки (склеєні за адресою), індекси 1..N; далі — стартові точки кур'єрів.
        var orders = await loader.LoadOrders(remaining.Select(s => s.OrderId).ToList(), date, cancellationToken);
        // Закріплене за кур'єром, який вибув, може повезти будь-хто.
        orders = orders.Select(o => o.ForcedCourierId is { } id && available.All(r => r.CourierId != id) ? o with { ForcedCourierId = null } : o).ToList();
        var stops = StopMerger.Merge(orders);
        var courierOfOrder = remaining.ToDictionary(s => s.OrderId, s => plan.Routes.First(r => r.Id == s.RouteId).CourierId);
        var depot = new GeoPoint((double)plan.Business.DepotLatitude, (double)plan.Business.DepotLongitude);
        var starts = await StartPoints(plan, available, statuses, depot, date, cancellationToken);

        var points = new List<GeoPoint> { depot };
        points.AddRange(stops.OrderBy(s => s.Index).Select(s => s.Location));
        var banks = new List<string> { RiverBankDetector.Detect(depot.Latitude, depot.Longitude) };
        banks.AddRange(stops.OrderBy(s => s.Index).Select(s => s.RiverBank));
        var couriers = new List<ReplanCourier>();
        foreach (var route in available)
        {
            var start = starts[route.CourierId];
            points.Add(start.Point);
            banks.Add(RiverBankDetector.Detect(start.Point.Latitude, start.Point.Longitude));
            var day = days[route.CourierId];
            var courier = WorkingCouriers.ToCourier(day with { Start = nowTime > day.Start ? nowTime : day.Start }, PlanningDataLoader.ToVehicle(route.Vehicle));
            couriers.Add(new ReplanCourier(courier, points.Count - 1, start.Description));
        }

        var matrix = await distances.GetMatrix(points, cancellationToken);
        RiverCrossingRules.Apply(matrix, points, banks, await loader.LoadBridges(date, cancellationToken));
        var input = new ReplanInput(couriers,
            stops.Select(s => new ReplanStop(s, courierOfOrder[s.First.OrderId])).ToList(),
            plan.Routes.ToDictionary(r => r.CourierId, r => r.Courier.FullName),
            PlanningDataLoader.SettingsOf(plan.Business));
        var result = DayReplanner.Replan(input, matrix);

        await Save(plan, allStops, remaining, statuses, result, now, cancellationToken);
        await SaveExplanations(plan, remaining, result, couriers, dropped, dto.DropReason, now, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return null;
    }

    // «Вибув сьогодні»: зміна кур'єра на сьогодні закінчується зараз (запис CourierShifts на дату).
    private async Task MarkDropped(HashSet<int> dropped, Dictionary<int, CourierDay> days, DateOnly date, TimeOnly now, string? reason,
        CancellationToken cancellationToken)
    {
        foreach (var courierId in dropped)
        {
            var day = days[courierId];
            await EndShift(db, day, date, now, reason, cancellationToken);
            days[courierId] = day with { IsWorking = false };
        }
    }

    // Закінчує зміну кур'єра зараз (або скасовує, якщо вона ще не почалася) — запис CourierShifts на дату, без SaveChanges.
    public static async Task EndShift(IAppDbContext db, CourierDay day, DateOnly date, TimeOnly now, string? reason, CancellationToken cancellationToken)
    {
        var shift = await db.CourierShifts.FirstOrDefaultAsync(s => s.CourierId == day.CourierId && s.ShiftDate == date, cancellationToken);
        if (shift == null)
        {
            shift = new CourierShift { CourierId = day.CourierId, ShiftDate = date, StartTime = day.Start, VehicleId = day.VehicleId };
            db.CourierShifts.Add(shift);
        }
        shift.IsWorking = date == KyivClock.Today && now > shift.StartTime;
        shift.EndTime = shift.IsWorking ? now : day.End;
        shift.DropReason = reason ?? "причину не вказано";
    }

    private record StartPoint(GeoPoint Point, string Description);

    // Звідки кур'єр продовжує: зупинка «На місці» → новіше з (остання позиція з телефона, остання виконана зупинка) → склад.
    private async Task<Dictionary<int, StartPoint>> StartPoints(RoutePlan plan, List<Route> routes, Dictionary<int, CurrentStatus> statuses,
        GeoPoint depot, DateOnly date, CancellationToken cancellationToken)
    {
        var orderIds = routes.SelectMany(r => r.RouteStops).Select(s => s.OrderId).ToList();
        var places = await db.Orders.Where(o => orderIds.Contains(o.Id))
            .Select(o => new { o.Id, o.CustomerAddress.Address.Latitude, o.CustomerAddress.Address.Longitude })
            .ToDictionaryAsync(o => o.Id, o => new GeoPoint((double)o.Latitude, (double)o.Longitude), cancellationToken);

        var courierIds = routes.Select(r => r.CourierId).ToList();
        var fromUtc = KyivClock.ToUtc(date, TimeOnly.MinValue);
        var locations = (await db.CourierLocations
                .Where(l => courierIds.Contains(l.CourierId) && l.RecordedAt >= fromUtc)
                .ToListAsync(cancellationToken))
            .GroupBy(l => l.CourierId)
            .ToDictionary(g => g.Key, g => g.MaxBy(l => l.RecordedAt)!);

        var result = new Dictionary<int, StartPoint>();
        foreach (var route in routes)
        {
            var arrived = route.RouteStops.FirstOrDefault(s => statuses.GetValueOrDefault(s.OrderId)?.Code is OrderStatusCodes.Arrived or OrderStatusCodes.InDelivery);
            if (arrived != null)
            {
                result[route.CourierId] = new StartPoint(places[arrived.OrderId], $"зараз на зупинці №{arrived.OrderId}");
                continue;
            }

            var lastDone = route.RouteStops
                .Where(s => StopTransitions.IsFinished(statuses.GetValueOrDefault(s.OrderId)?.Code))
                .MaxBy(s => statuses[s.OrderId].ChangedAt);
            var location = locations.GetValueOrDefault(route.CourierId);
            if (location != null && (lastDone == null || location.RecordedAt >= statuses[lastDone.OrderId].ChangedAt))
                result[route.CourierId] = new StartPoint(new GeoPoint((double)location.Latitude, (double)location.Longitude),
                    $"остання позиція о {KyivClock.FromUtc(location.RecordedAt):HH:mm}");
            else if (lastDone != null)
                result[route.CourierId] = new StartPoint(places[lastDone.OrderId], $"остання виконана зупинка №{lastDone.OrderId}");
            else
                result[route.CourierId] = new StartPoint(depot, "склад");
        }
        return result;
    }

    // Записує новий порядок: у кожному маршруті спершу незмінні зупинки (виконані, «на місці») у старому порядку,
    // далі — недоставлені з новим часом. Передані — в маршрут нового кур'єра; нерозміщені — з плану, статус «Нове».
    private async Task Save(RoutePlan plan, List<RouteStop> allStops, List<RouteStop> remaining, Dictionary<int, CurrentStatus> statuses,
        ReplanResult result, DateTime now, CancellationToken cancellationToken)
    {
        var date = plan.PlanDate;
        var oldSequence = allStops.ToDictionary(s => s.Id, s => s.Sequence);
        var oldCount = plan.Routes.ToDictionary(r => r.Id, r => r.RouteStops.Count);
        var remainingIds = remaining.Select(s => s.Id).ToHashSet();
        var stopByOrder = remaining.ToDictionary(s => s.OrderId);
        var routeByCourier = plan.Routes.ToDictionary(r => r.CourierId);

        // Номери зупинок унікальні в межах маршруту (UQ_RouteStops_Sequence): спершу тимчасові від'ємні.
        var temp = 0;
        foreach (var stop in allStops) stop.Sequence = -++temp;
        await db.SaveChangesAsync(cancellationToken);

        var newStops = result.Routes.ToDictionary(r => r.Courier.CourierId);
        foreach (var route in plan.Routes.ToList())
        {
            var kept = allStops.Where(s => s.RouteId == route.Id && !remainingIds.Contains(s.Id)).OrderBy(s => oldSequence[s.Id]).ToList();
            var sequence = 1;
            foreach (var stop in kept) stop.Sequence = sequence++;

            if (newStops.TryGetValue(route.CourierId, out var planned))
            {
                foreach (var timing in planned.Stops)
                {
                    var arrival = timing.ArrivalMinute;   // склеєні замовлення — підряд, як у PlanningService
                    for (var i = 0; i < timing.Stop.Orders.Count; i++)
                    {
                        var stop = stopByOrder[timing.Stop.Orders[i].OrderId];
                        stop.Route = route;
                        stop.Sequence = sequence++;
                        PlanningService.WriteTiming(stop, timing, i, date, arrival, PlanningDataLoader.SettingsOf(plan.Business));
                        arrival += timing.OrderServiceMinutes[i];
                    }
                }
                if (planned.Stops.Count > 0) route.PlannedEnd = PlanningService.At(date, planned.EndMinute);
                // Км уже проїханої частини — оцінка за часткою виконаних зупинок старого плану (GPS-треку немає).
                var doneKm = oldCount[route.Id] > 0 ? (route.PlannedKm ?? 0) * kept.Count / oldCount[route.Id] : 0;
                route.PlannedKm = Math.Round(doneKm, 2) + PlanningService.Km(planned.TotalKm);
            }
        }

        // Нерозміщені: прибираємо з плану (і пояснення до них), замовлення — знову «Нове» з причиною.
        var statusNew = await db.OrderStatuses.Where(s => s.Code == OrderStatusCodes.New).Select(s => s.Id).FirstAsync(cancellationToken);
        foreach (var unplaced in result.Unplaced)
        foreach (var order in unplaced.Stop.Orders)
        {
            var stop = stopByOrder[order.OrderId];
            db.RouteExplanations.RemoveRange(await db.RouteExplanations.Where(e => e.RouteStopId == stop.Id).ToListAsync(cancellationToken));
            db.RouteStops.Remove(stop);
            db.OrderStatusHistories.Add(new OrderStatusHistory
            {
                OrderId = order.OrderId, OrderStatusId = statusNew, ChangedAt = DateTime.UtcNow, ChangedByUserId = currentUser.UserId,
                Reason = Cut($"Перепланування: не розміщено — {unplaced.Reason}", 300),
            });
        }
        await db.SaveChangesAsync(cancellationToken);

        // Маршрут кур'єра, який вибув: без зупинок — прибираємо; лише виконані — завершуємо з виплатою.
        var removed = new List<Route>();
        foreach (var route in plan.Routes.ToList())
        {
            if (newStops.ContainsKey(route.CourierId) || route.ActualEnd != null) continue;
            var left = await db.RouteStops.Where(s => s.RouteId == route.Id).ToListAsync(cancellationToken);
            if (left.Count == 0)
            {
                db.Routes.Remove(route);
                removed.Add(route);
            }
            else if (left.All(s => StopTransitions.IsFinished(statuses.GetValueOrDefault(s.OrderId)?.Code)))
                await CourierStopService.CompleteRoute(db, route, statuses, now, cancellationToken);
        }
        plan.OptimizedKm = plan.Routes.Except(removed).Sum(r => r.PlannedKm ?? 0);
    }

    // Старі пояснення алгоритму про недоставлені зупинки (хто, коли, вікна, світло) вже неправдиві — замінюємо новими.
    private async Task SaveExplanations(RoutePlan plan, List<RouteStop> remaining, ReplanResult result, List<ReplanCourier> couriers,
        HashSet<int> dropped, string? dropReason, DateTime now, CancellationToken cancellationToken)
    {
        string[] stale = [ExplanationKinds.Assignment, ExplanationKinds.Window, ExplanationKinds.Outage, ExplanationKinds.RoadEvent,
            ExplanationKinds.Balance, ExplanationKinds.Capacity];
        var ids = remaining.Select(s => s.Id).ToList();
        db.RouteExplanations.RemoveRange(await db.RouteExplanations
            .Where(e => e.RouteStopId != null && ids.Contains(e.RouteStopId.Value) && stale.Contains(e.Kind))
            .ToListAsync(cancellationToken));

        var names = plan.Routes.ToDictionary(r => r.CourierId, r => r.Courier.FullName);
        var summary = $"Перепланування о {now:HH:mm}: недоставлених зупинок — {remaining.Count}, передано іншим кур'єрам — {result.Moves.Count}, " +
                      $"не розміщено — {result.Unplaced.Count}. Виконані зупинки не змінювались.";
        if (dropped.Count > 0) summary += $" Вибули сьогодні: {string.Join(", ", dropped.Select(id => names[id]))}{(dropReason == null ? "" : $" ({dropReason})")}.";
        Add(plan, null, summary);
        foreach (var courier in couriers)
            Add(plan, null, $"{courier.Courier.CourierName} продовжує з {courier.Courier.ShiftStart:HH:mm}, звідки: {courier.StartDescription}.");

        var stopByOrder = remaining.ToDictionary(s => s.OrderId);
        var unplacedOrders = result.Unplaced.SelectMany(u => u.Stop.Orders).Select(o => o.OrderId).ToHashSet();
        foreach (var explanation in result.Explanations)
            Add(plan, explanation.OrderId is { } id && !unplacedOrders.Contains(id) ? stopByOrder.GetValueOrDefault(id) : null, explanation.Text);
    }

    private void Add(RoutePlan plan, RouteStop? stop, string text) => db.RouteExplanations.Add(new RouteExplanation
    {
        RoutePlan = plan,
        RouteStop = stop,
        Kind = ExplanationKinds.Replan,
        Text = Cut(text, 500),
        CreatedAt = DateTime.UtcNow,
    });

    private static string Cut(string text, int max) => text.Length > max ? text[..(max - 1)] + "…" : text;
}
