using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Planning;
using RouteUa.Domain.Constants;
using RouteUa.Domain.Entities;

namespace RouteUa.Application.Services.Planning;

// Записує вручну змінений порядок зупинок: маршрути, час прибуття, кілометри, підсумки плану, пояснення і статуси замовлень.
public class PlanSaver(IAppDbContext db, ICurrentUser currentUser)
{
    // layout — нові маршрути (кур'єр → замовлення по порядку). notes — позначки «вручну» для змінених зупинок, решта зберігає свої.
    // undo — стан до дії, щоб її можна було скасувати; null — це саме скасування. movedAway — замовлення, що пішли на іншу дату.
    public async Task Save(PlanWorkspace ws, Dictionary<int, List<int>> layout, Dictionary<int, string?> notes, PlanSnapshot? undo,
        CancellationToken cancellationToken, List<int>? movedAway = null)
    {
        var plan = ws.Plan;
        var kmBefore = plan.Routes.Sum(r => r.PlannedKm ?? 0);
        var placedIds = layout.Values.SelectMany(ids => ids).ToHashSet();

        await ClearExplanations(plan, placedIds, notes.Keys.ToHashSet(), cancellationToken);
        var stops = ArrangeStops(ws, layout, placedIds);
        await db.SaveChangesAsync(cancellationToken);   // з тимчасовими номерами зупинок

        foreach (var route in plan.Routes.ToList())
        {
            var orderIds = layout.GetValueOrDefault(route.CourierId) ?? [];
            if (orderIds.Count == 0)
            {
                plan.Routes.Remove(route);
                db.Routes.Remove(route);
                continue;
            }
            WriteRoute(ws, route, orderIds, stops, notes);
        }
        UpdateTotals(ws, placedIds, kmBefore);
        ExplainUnplaced(ws, layout, placedIds, stops);
        if (undo != null)
            Explain(plan, new PlanExplanation(ExplanationKinds.Manual, $"Ручна зміна: {undo.Action}.",
                undo.Orders.Count == 1 ? undo.Orders[0].OrderId : null), stops);
        plan.UndoSnapshot = undo == null ? null : JsonSerializer.Serialize(undo);

        var unplacedIds = ws.Stops.Keys.Concat(movedAway ?? []).Where(id => !placedIds.Contains(id)).ToList();
        await UpdateStatuses(placedIds, unplacedIds, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    // Розкладає зупинки по маршрутах. Номери унікальні в межах маршруту (UQ_RouteStops_Sequence),
    // тому спершу ставимо тимчасові від'ємні, а остаточні 1, 2, 3… — після збереження.
    private Dictionary<int, RouteStop> ArrangeStops(PlanWorkspace ws, Dictionary<int, List<int>> layout, HashSet<int> placedIds)
    {
        var plan = ws.Plan;
        var stops = new Dictionary<int, RouteStop>();
        foreach (var route in plan.Routes)
            foreach (var stop in route.RouteStops.ToList())
            {
                if (placedIds.Contains(stop.OrderId))
                {
                    stops[stop.OrderId] = stop;
                    continue;
                }
                route.RouteStops.Remove(stop);
                db.RouteStops.Remove(stop);
            }

        var temporary = -1;
        foreach (var (courierId, orderIds) in layout.Where(r => r.Value.Count > 0))
        {
            var route = plan.Routes.FirstOrDefault(r => r.CourierId == courierId);
            if (route == null)
            {
                route = new Route { CourierId = courierId };
                plan.Routes.Add(route);
            }
            route.VehicleId = ws.Courier(courierId)!.VehicleId;
            foreach (var orderId in orderIds)
            {
                if (!stops.TryGetValue(orderId, out var stop)) stops[orderId] = stop = new RouteStop { OrderId = orderId };
                if (!route.RouteStops.Contains(stop))
                {
                    foreach (var other in plan.Routes) other.RouteStops.Remove(stop);
                    route.RouteStops.Add(stop);
                    stop.Route = route;
                }
                stop.Sequence = temporary--;
            }
        }
        return stops;
    }

    private static void WriteRoute(PlanWorkspace ws, Route route, List<int> orderIds, Dictionary<int, RouteStop> stops, Dictionary<int, string?> notes)
    {
        var date = ws.Plan.PlanDate;
        var timeline = ws.Timeline(ws.Courier(route.CourierId)!, orderIds);
        for (var i = 0; i < orderIds.Count; i++)
        {
            var stop = stops[orderIds[i]];
            stop.Sequence = i + 1;
            if (notes.TryGetValue(stop.OrderId, out var note)) stop.ManualNote = note;
            PlanningService.WriteTiming(stop, timeline.Stops[i], 0, date, timeline.Stops[i].ArrivalMinute, ws.Settings);
        }
        route.PlannedStart = PlanningService.At(date, timeline.StartMinute);
        route.PlannedEnd = PlanningService.At(date, timeline.EndMinute);
        route.PlannedKm = PlanningService.Km(timeline.TotalKm);
        foreach (var explanation in PlanExplainer.TimeNotes(timeline, ws.Matrix)) Explain(ws.Plan, explanation, stops);
    }

    private static void UpdateTotals(PlanWorkspace ws, HashSet<int> placedIds, decimal kmBefore)
    {
        var plan = ws.Plan;
        plan.OptimizedKm = plan.Routes.Sum(r => r.PlannedKm ?? 0);
        plan.ManualKm += plan.OptimizedKm.Value - kmBefore;
        plan.OptimizedMinutes = (int)Math.Round(plan.Routes.Sum(r =>
            (r.PlannedEnd!.Value - r.PlannedStart!.Value).TotalMinutes - r.RouteStops.Sum(s => s.WaitMinutes)));

        // «Наївний» план — на тих самих замовленнях, інакше після додавання зупинки економія була б нечесною.
        var stops = StopMerger.Merge(placedIds.Select(id => ws.Stops[id].First))
            .Select(m => new PlanningStop(ws.Stops[m.First.OrderId].Index, m.Orders)).ToList();
        var naive = NaivePlan.Measure(stops, ws.Couriers, ws.Matrix, ws.Settings);
        plan.NaiveKm = PlanningService.Km(naive.Km);
        plan.NaiveMinutes = double.IsFinite(naive.Minutes) ? (int)Math.Round(naive.Minutes) : 0;
    }

    // Чому решта замовлень не в маршрутах — за поточним станом маршрутів.
    private void ExplainUnplaced(PlanWorkspace ws, Dictionary<int, List<int>> layout, HashSet<int> placedIds, Dictionary<int, RouteStop> stops)
    {
        var excluded = db.Orders.Local.Where(o => o.ExcludedFromPlan).Select(o => o.Id).ToHashSet();
        var routes = ws.Couriers.Select(c => new CourierRoute(c) { Stops = layout[c.CourierId].Select(id => ws.Stops[id]).ToList() }).ToList();
        foreach (var (id, stop) in ws.Stops.Where(s => !placedIds.Contains(s.Key)))
        {
            var texts = excluded.Contains(id)
                ? [PlanningDataLoader.ExcludedNote(id)]
                : PlanExplainer.UnplacedNotes(UnplacedReasons.Explain(stop, routes, ws.Matrix, ws.Settings));
            foreach (var text in texts) Explain(ws.Plan, text, stops);
        }
    }

    // Прибирає пояснення, які після зміни стали неправдою: про час маршрутів, про нерозміщені і «чому саме цей кур'єр» для змінених.
    private async Task ClearExplanations(RoutePlan plan, HashSet<int> placedIds, HashSet<int> changedIds, CancellationToken cancellationToken)
    {
        string[] recalculated = [ExplanationKinds.Window, ExplanationKinds.Outage, ExplanationKinds.RoadEvent, ExplanationKinds.Capacity,
            ExplanationKinds.CourierCheck, ExplanationKinds.Postponed];
        string[] aboutCourier = [ExplanationKinds.Assignment, ExplanationKinds.Balance, ExplanationKinds.Manual];
        var all = await db.RouteExplanations.Where(e => e.RoutePlanId == plan.Id).Include(e => e.RouteStop).ToListAsync(cancellationToken);
        foreach (var explanation in all)
        {
            if ((explanation.OrderId ?? explanation.RouteStop?.OrderId) is not { } orderId) continue;   // про план загалом
            if (!placedIds.Contains(orderId) || recalculated.Contains(explanation.Kind)
                                             || (changedIds.Contains(orderId) && aboutCourier.Contains(explanation.Kind)))
                db.RouteExplanations.Remove(explanation);
        }
    }

    private static void Explain(RoutePlan plan, PlanExplanation explanation, Dictionary<int, RouteStop> stops) =>
        plan.RouteExplanations.Add(new RouteExplanation
        {
            Kind = explanation.Kind,
            Text = explanation.Text.Length > 500 ? explanation.Text[..497] + "…" : explanation.Text,
            CreatedAt = DateTime.UtcNow,
            OrderId = explanation.OrderId,
            CourierId = explanation.CourierId,
            RouteStop = explanation.OrderId is { } orderId ? stops.GetValueOrDefault(orderId) : null,
        });

    // У маршруті — «Заплановане», прибране з маршруту — знову «Нове».
    private async Task UpdateStatuses(HashSet<int> placedIds, List<int> unplacedIds, CancellationToken cancellationToken)
    {
        var ids = placedIds.Concat(unplacedIds).ToList();
        var current = await db.VwOrderCurrentStatuses.Where(s => ids.Contains(s.OrderId))
            .ToDictionaryAsync(s => s.OrderId, s => s.StatusCode, cancellationToken);
        var statusIds = await db.OrderStatuses.ToDictionaryAsync(s => s.Code, s => s.Id, cancellationToken);
        foreach (var id in ids)
        {
            var (from, to) = placedIds.Contains(id)
                ? (OrderStatusCodes.New, OrderStatusCodes.Planned)
                : (OrderStatusCodes.Planned, OrderStatusCodes.New);
            if (current.GetValueOrDefault(id) != from) continue;
            db.OrderStatusHistories.Add(new OrderStatusHistory
            {
                OrderId = id,
                OrderStatusId = statusIds[to],
                ChangedAt = DateTime.UtcNow,
                ChangedByUserId = currentUser.UserId,
                Reason = "Ручна зміна плану",
            });
        }
    }
}
