using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Dtos.Planning;
using RouteUa.Application.Exceptions;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Planning;
using RouteUa.Domain.Entities;

namespace RouteUa.Application.Services.Planning;

// Ручна правка плану: перенести зупинку іншому кур'єру або на іншу позицію.
// БЕЗ переоптимізації (розділ 5.3): порядок лишається таким, як вибрав диспетчер,
// перераховуються лише ETA, час обслуговування, «немає світла» і кілометри змінених маршрутів.
public class StopMoveService(
    IAppDbContext db, ICurrentUser currentUser, PlanningDataLoader loader, IDistanceProvider distances, PlanningQueryService query)
{
    private List<BridgeStatus>? _bridges;   // стан мостів на дату плану (читаємо один раз за запит)
    private Dictionary<int, CourierDay>? _days;   // зміни кур'єрів на дату плану

    public async Task<PlanningDayDto> MoveStop(int stopId, StopMoveDto dto, CancellationToken cancellationToken)
    {
        var businessId = currentUser.GetBusinessId();
        var stop = await db.RouteStops.Include(s => s.Route).ThenInclude(r => r.RoutePlan).ThenInclude(p => p.Business)
                       .FirstOrDefaultAsync(s => s.Id == stopId && s.Route.RoutePlan.BusinessId == businessId, cancellationToken)
                   ?? throw new NotFoundException("Зупинку не знайдено.");
        var plan = stop.Route.RoutePlan;
        if (plan.Status != PlanningService.DraftStatus)
            throw new ConflictException("План уже відправлено кур'єрам — змінювати його не можна.");

        var routes = await db.Routes.Where(r => r.RoutePlanId == plan.Id)
            .Include(r => r.RouteStops).Include(r => r.Courier).Include(r => r.Vehicle).ThenInclude(v => v.VehicleType)
            .ToListAsync(cancellationToken);
        var source = routes.First(r => r.Id == stop.RouteId);
        var target = routes.FirstOrDefault(r => r.CourierId == dto.CourierId)
                     ?? throw new BadRequestException("Цей кур'єр не задіяний у плані — виберіть кур'єра, який має маршрут.");

        var oldSourceStops = source.RouteStops.OrderBy(s => s.Sequence).ToList();
        var oldTargetStops = target.RouteStops.OrderBy(s => s.Sequence).ToList();
        var sourceStops = oldSourceStops.Where(s => s != stop).ToList();
        var targetStops = target == source ? sourceStops : oldTargetStops.ToList();
        targetStops.Insert(Math.Clamp((dto.Position ?? targetStops.Count + 1) - 1, 0, targetStops.Count), stop);
        if (target != source) await CheckCapacity(target, targetStops, cancellationToken);

        // Робочий час змінених маршрутів до і після правки — щоб оновити підсумок плану (метрику «після»).
        var workBefore = (await Timeline(plan, source, oldSourceStops, cancellationToken))?.WorkMinutes ?? 0;
        if (target != source) workBefore += (await Timeline(plan, target, oldTargetStops, cancellationToken))?.WorkMinutes ?? 0;

        // Жорстке правило світла: «потрібен ліфт» не можна ставити на час без світла (з запасом 15 хв) — до збереження.
        await CheckLiftPower(plan, target, targetStops, cancellationToken);
        if (target != source) await CheckLiftPower(plan, source, sourceStops, cancellationToken);

        await Renumber(stop, target, [sourceStops, targetStops], cancellationToken);
        var warnings = new List<string>();
        var workAfter = await Recalculate(plan, source, sourceStops, warnings, cancellationToken);
        if (target != source) workAfter += await Recalculate(plan, target, targetStops, warnings, cancellationToken);
        if (sourceStops.Count == 0) db.Routes.Remove(source);

        await ReplaceExplanations(plan, stop, source, target, targetStops.IndexOf(stop) + 1, sourceStops.Concat(targetStops), warnings, cancellationToken);
        plan.OptimizedKm = routes.Where(r => r != source || sourceStops.Count > 0).Sum(r => r.PlannedKm ?? 0);
        plan.OptimizedMinutes = (plan.OptimizedMinutes ?? 0) + (int)Math.Round(workAfter - workBefore);
        await db.SaveChangesAsync(cancellationToken);
        return await query.GetDay(plan.PlanDate, cancellationToken);
    }

    private async Task CheckCapacity(Route target, List<RouteStop> stops, CancellationToken cancellationToken)
    {
        var ids = stops.Select(s => s.OrderId).ToList();
        var orders = await loader.LoadOrders(ids, target.RoutePlan.PlanDate, cancellationToken);
        // Більше, ніж вміщується за раз, — не помилка: буде додатковий рейс зі складу. Не можна лише те, що не влізе й у порожній транспорт.
        var tooBig = orders.FirstOrDefault(o => o.WeightKg > target.Vehicle.CapacityKg || o.Seats > target.Vehicle.CapacitySeats);
        if (tooBig != null)
            throw new BadRequestException($"№{tooBig.OrderId} не вміститься в «{target.Vehicle.Name}»: {tooBig.WeightKg:0.#} кг / {tooBig.Seats} місць " +
                                          $"при місткості {target.Vehicle.CapacityKg:0.#} кг / {target.Vehicle.CapacitySeats} місць.");
    }

    private async Task CheckLiftPower(RoutePlan plan, Route route, List<RouteStop> stops, CancellationToken cancellationToken)
    {
        var timeline = await Timeline(plan, route, stops, cancellationToken);
        var blocked = timeline?.Stops.Select((t, i) => (Timing: t, Stop: stops[i])).FirstOrDefault(x => x.Timing.LiftWithoutPower);
        if (blocked is { Timing: { } timing, Stop: { } stop })
            throw new BadRequestException(
                $"Не можна: №{stop.OrderId} потребує ліфта, а прибуття о {RouteTimeline.FormatMinute(timing.ArrivalMinute)} припадає на час без світла " +
                $"({string.Join(", ", timing.Stop.Outages)}, запас {OutageRules.PowerMarginMinutes:0} хв). Виберіть іншу позицію чи кур'єра.");
    }

    // Номери зупинок унікальні в межах маршруту (UQ_RouteStops_Sequence), тому спершу тимчасово
    // ставимо від'ємні номери, зберігаємо, і лише потім — остаточні 1, 2, 3…
    private async Task Renumber(RouteStop moved, Route target, List<RouteStop>[] lists, CancellationToken cancellationToken)
    {
        moved.Route = target;
        foreach (var list in lists)
            for (var i = 0; i < list.Count; i++) list[i].Sequence = -(i + 1);
        await db.SaveChangesAsync(cancellationToken);
        foreach (var list in lists)
            for (var i = 0; i < list.Count; i++) list[i].Sequence = i + 1;
    }

    // Перерахунок маршруту в заданому порядку: оновлює ETA, обслуговування, «немає світла» і км. Повертає робочий час;
    // у warnings додає зупинки, де після правки порушено вікно клієнта або ліфт буде без світла.
    private async Task<double> Recalculate(RoutePlan plan, Route route, List<RouteStop> stops, List<string> warnings, CancellationToken cancellationToken)
    {
        var timeline = await Timeline(plan, route, stops, cancellationToken);
        if (timeline == null) return 0;
        for (var i = 0; i < stops.Count; i++)
        {
            var timing = timeline.Stops[i];
            PlanningService.WriteTiming(stops[i], timing, 0, plan.PlanDate, timing.ArrivalMinute, PlanningDataLoader.SettingsOf(plan.Business));
            if (timing.WindowViolated) warnings.Add($"№{stops[i].OrderId} — поза вікном клієнта ({RouteTimeline.FormatMinute(timing.ArrivalMinute)})");
            if (timing.NoPowerWarning) warnings.Add($"№{stops[i].OrderId} — о {RouteTimeline.FormatMinute(timing.ArrivalMinute)} світла немає (ліфт не потрібен)");
        }
        if (timeline.EndMinute > RouteTimeline.ToMinutes(timeline.Courier.ShiftEnd))
            warnings.Add($"{route.Courier.FullName} повертається о {RouteTimeline.FormatMinute(timeline.EndMinute)} — після кінця своєї зміни ({timeline.Courier.ShiftEnd:HH\\:mm})");
        route.PlannedStart = PlanningService.At(plan.PlanDate, timeline.StartMinute);
        route.PlannedEnd = PlanningService.At(plan.PlanDate, timeline.EndMinute);
        route.PlannedKm = PlanningService.Km(timeline.TotalKm);
        return timeline.WorkMinutes;
    }

    // Розрахунок часу маршруту в заданому порядку: кожне замовлення — окрема зупинка
    // (сусідні замовлення в тому ж будинку рахуються як один візит — див. RouteTimeline).
    private async Task<PlannedRoute?> Timeline(RoutePlan plan, Route route, List<RouteStop> stops, CancellationToken cancellationToken)
    {
        if (stops.Count == 0) return null;
        var orders = (await loader.LoadOrders(stops.Select(s => s.OrderId).ToList(), plan.PlanDate, cancellationToken))
            .ToDictionary(o => o.OrderId);
        var planningStops = stops.Select((s, i) => new PlanningStop(i + 1, [orders[s.OrderId]])).ToList();

        var business = plan.Business;
        var depot = new GeoPoint((double)business.DepotLatitude, (double)business.DepotLongitude);
        _bridges ??= await loader.LoadBridges(plan.PlanDate, cancellationToken);
        var matrix = await PlanningMatrix.Build(distances, depot, planningStops, _bridges, cancellationToken);
        var settings = PlanningDataLoader.SettingsOf(business);
        _days ??= (await loader.LoadCourierDays(business.Id, plan.PlanDate, cancellationToken)).ToDictionary(d => d.CourierId);
        var day = _days.GetValueOrDefault(route.CourierId) ?? WorkingCouriers.DayOf(route.Courier, null);
        var courier = WorkingCouriers.ToCourier(day, PlanningDataLoader.ToVehicle(route.Vehicle));

        return RouteTimeline.Calculate(courier, planningStops, matrix, settings);
    }

    // Пояснення алгоритму про час (вікна, світло, переїзди) у змінених маршрутах і «чому віддано цьому кур'єру»
    // для перенесеної зупинки вже неправдиві — прибираємо їх і записуємо ручну правку з попередженнями.
    private async Task ReplaceExplanations(RoutePlan plan, RouteStop stop, Route source, Route target, int position,
        IEnumerable<RouteStop> changedStops, List<string> warnings, CancellationToken cancellationToken)
    {
        string[] timeKinds = [ExplanationKinds.Window, ExplanationKinds.Outage, ExplanationKinds.RoadEvent];
        var changedIds = changedStops.Select(s => s.Id).ToList();
        var old = await db.RouteExplanations
            .Where(e => e.RouteStopId != null && ((changedIds.Contains(e.RouteStopId.Value) && timeKinds.Contains(e.Kind))
                                                  || (e.RouteStopId == stop.Id && e.Kind == ExplanationKinds.Assignment)))
            .ToListAsync(cancellationToken);
        db.RouteExplanations.RemoveRange(old);

        var who = source == target ? $"у маршруті {target.Courier.FullName}" : $"від {source.Courier.FullName} до {target.Courier.FullName}";
        var warningText = warnings.Count == 0 ? "" : $" ⚠️ Після правки: {string.Join("; ", warnings)}.";
        var text = $"Ручна правка: №{stop.OrderId} перенесено {who} на позицію {position}. Час і кілометри перераховано без переоптимізації.{warningText}";
        db.RouteExplanations.Add(new RouteExplanation
        {
            RoutePlan = plan,
            RouteStop = stop,
            Kind = ExplanationKinds.Manual,
            Text = text.Length > 500 ? text[..497] + "…" : text,   // поле в БД — до 500 символів
            CreatedAt = DateTime.UtcNow,
        });
    }
}
