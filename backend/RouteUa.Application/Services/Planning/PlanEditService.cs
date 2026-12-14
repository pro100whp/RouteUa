using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Common;
using RouteUa.Application.Dtos.Planning;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Planning;
using RouteUa.Domain.Entities;

namespace RouteUa.Application.Services.Planning;

// Ручне керування чернеткою плану: додати / перенести / прибрати зупинку, змінити вікно, перенести на іншу дату, скасувати останню дію.
// Без переоптимізації: порядок решти зупинок не змінюється, перераховуються лише час, кілометри й завантаження (див. PlanSaver).
// Порушено правило — повертаємо відмову з наслідками; диспетчер може повторити дію з Force («Все одно зробити»).
public class PlanEditService(IAppDbContext db, PlanWorkspaceLoader workspaces, PlanSaver saver, PlanningQueryService query)
{
    // Поставити замовлення в маршрут кур'єра (або в найкращий маршрут, якщо кур'єра не вказано).
    public async Task<Result<PlanEditResultDto>> Place(DateOnly date, int orderId, PlaceOrderDto dto, CancellationToken cancellationToken)
    {
        var loaded = await workspaces.Load(date, cancellationToken);
        if (loaded.Refusal is { } refusal) return refusal;
        var ws = loaded.Value!;
        if (!ws.Stops.ContainsKey(orderId)) return NotInDay(orderId, date);
        var snapshot = Snapshot(ws, [orderId]);

        var placed = PlaceInLayout(ws, ws.Layout(), orderId, dto);
        if (placed.Refusal is { } refused) return refused;
        var (courier, layout, sameCourier, note) = placed.Value!;

        // Інший кур'єр — рішення закріплюємо; зміна місця в тому самому маршруті кур'єра не закріплює.
        var order = await db.Orders.FirstAsync(o => o.Id == orderId, cancellationToken);
        Decide(order, ws, sameCourier ? null : courier.CourierId);
        var message = sameCourier
            ? $"№{orderId}: змінено місце в маршруті ({courier.CourierName})"
            : $"№{orderId} тепер у маршруті: {courier.CourierName}";
        await saver.Save(ws, layout, new() { [orderId] = note }, snapshot with { Action = message }, cancellationToken);
        return await Done(date, message, cancellationToken);
    }

    // «Включити всі, ігноруючи світло»: кожне — в найкращий маршрут; ті, що порушили б інші правила, лишаються нерозміщеними.
    public async Task<Result<PlanEditResultDto>> PlaceMany(DateOnly date, PlaceManyDto dto, CancellationToken cancellationToken)
    {
        var loaded = await workspaces.Load(date, cancellationToken);
        if (loaded.Refusal is { } refusal) return refusal;
        var ws = loaded.Value!;
        var ids = dto.OrderIds.Distinct().Where(ws.Stops.ContainsKey).ToList();
        var snapshot = Snapshot(ws, ids);
        var layout = ws.Layout();
        var orders = await db.Orders.Where(o => ids.Contains(o.Id)).ToDictionaryAsync(o => o.Id, cancellationToken);
        var notes = new Dictionary<int, string?>();
        var failed = new List<string>();
        foreach (var id in ids)
        {
            var placed = PlaceInLayout(ws, layout, id, new PlaceOrderDto { IgnoreLight = dto.IgnoreLight });
            if (placed.Refusal is { } refused)
            {
                ws.Change(id, o => o with { IgnoreLightRule = orders[id].IgnoreLightRule });
                failed.Add(refused.Details?.FirstOrDefault() ?? refused.Message);
                continue;
            }
            layout = placed.Value!.Layout;
            notes[id] = placed.Value.Note;
            Decide(orders[id], ws, courierId: null);
        }
        if (notes.Count == 0)
            return Refusal.Conflict("Жодне з вибраних замовлень не вдалося включити — заважають інші правила.") with { Details = failed };

        var message = $"Включено в маршрути {notes.Count} з {ids.Count}: {Numbers(notes.Keys)}";
        await saver.Save(ws, layout, notes, snapshot with { Action = message }, cancellationToken);
        if (failed.Count > 0) message += $". Не вдалося: {string.Join("; ", failed)}";
        return await Done(date, message, cancellationToken);
    }

    // «Прибрати з маршруту»: повертається в «Не розміщено» з позначкою «прибрано вручну», при перебудові алгоритм його не бере.
    public async Task<Result<PlanEditResultDto>> Remove(DateOnly date, int orderId, CancellationToken cancellationToken)
    {
        var loaded = await workspaces.Load(date, cancellationToken);
        if (loaded.Refusal is { } refusal) return refusal;
        var ws = loaded.Value!;
        var layout = ws.Layout();
        if (!layout.Values.Any(ids => ids.Contains(orderId))) return Refusal.Conflict($"№{orderId} зараз не стоїть у жодному маршруті.");

        var message = $"№{orderId} прибрано з маршруту";
        var snapshot = Snapshot(ws, [orderId]) with { Action = message };
        foreach (var ids in layout.Values) ids.Remove(orderId);
        var order = await db.Orders.FirstAsync(o => o.Id == orderId, cancellationToken);
        (order.ExcludedFromPlan, order.ForcedCourierId, order.IgnoreLightRule) = (true, null, false);
        await saver.Save(ws, layout, [], snapshot, cancellationToken);
        return await Done(date, message, cancellationToken);
    }

    // «Зняти ручне рішення»: зараз зупинка лишається де є, а при перебудові місце вибере алгоритм.
    public async Task<Result<PlanEditResultDto>> Unpin(DateOnly date, int orderId, CancellationToken cancellationToken)
    {
        var loaded = await workspaces.Load(date, cancellationToken);
        if (loaded.Refusal is { } refusal) return refusal;
        var ws = loaded.Value!;
        if (!ws.Stops.ContainsKey(orderId)) return NotInDay(orderId, date);

        var message = $"№{orderId}: ручне рішення знято, при перебудові місце вибере алгоритм";
        var snapshot = Snapshot(ws, [orderId]) with { Action = message };
        var order = await db.Orders.FirstAsync(o => o.Id == orderId, cancellationToken);
        (order.ExcludedFromPlan, order.ForcedCourierId, order.IgnoreLightRule) = (false, null, false);
        ws.Change(orderId, o => o with { IgnoreLightRule = false, ForcedCourierId = null });
        await saver.Save(ws, ws.Layout(), new() { [orderId] = null }, snapshot, cancellationToken);
        return await Done(date, message, cancellationToken);
    }

    // «Змінити вікно клієнта» (після дзвінка): нове вікно і, якщо замовлення не розміщене, — одразу пробуємо вставити.
    public async Task<Result<PlanEditResultDto>> ChangeWindow(DateOnly date, int orderId, OrderWindowDto dto, CancellationToken cancellationToken)
    {
        if (dto.From != null && dto.To != null && dto.From >= dto.To)
            return Refusal.BadRequest("Початок вікна доставки має бути раніше за кінець.");
        var loaded = await workspaces.Load(date, cancellationToken);
        if (loaded.Refusal is { } refusal) return refusal;
        var ws = loaded.Value!;
        if (!ws.Stops.ContainsKey(orderId)) return NotInDay(orderId, date);

        var snapshot = Snapshot(ws, [orderId]);
        var order = await db.Orders.FirstAsync(o => o.Id == orderId, cancellationToken);
        (order.WindowFrom, order.WindowTo) = (dto.From, dto.To);
        ws.Change(orderId, o => o with { WindowFrom = dto.From, WindowTo = dto.To });
        var layout = ws.Layout();
        var message = $"№{orderId}: вікно клієнта тепер {WindowText(dto)}";
        if (!layout.Values.Any(ids => ids.Contains(orderId)))
        {
            if (PlaceInLayout(ws, layout, orderId, new PlaceOrderDto()).Value is { } placed)
            {
                layout = placed.Layout;
                Decide(order, ws, courierId: null);
                message += $", додано в маршрут: {placed.Courier.CourierName}";
            }
            else message += ", але в маршрути воно поки не вміщується";
        }
        await saver.Save(ws, layout, [], snapshot with { Action = message }, cancellationToken);
        return await Done(date, message, cancellationToken);
    }

    // «Перенести на іншу дату»: замовлення зникає з цього дня і чекає на планування нового.
    public async Task<Result<PlanEditResultDto>> MoveToDate(DateOnly date, MoveToDateDto dto, CancellationToken cancellationToken)
    {
        var newDate = dto.NewDate!.Value;
        if (newDate < KyivClock.Today) return Refusal.BadRequest("Дата доставки не може бути в минулому.");
        if (newDate == date) return Refusal.BadRequest("Це та сама дата — виберіть іншу.");
        var loaded = await workspaces.Load(date, cancellationToken);
        if (loaded.Refusal is { } refusal) return refusal;
        var ws = loaded.Value!;
        var ids = dto.OrderIds.Distinct().Where(ws.Stops.ContainsKey).ToList();
        if (ids.Count == 0) return Refusal.Conflict("Ці замовлення вже виконано, скасовано або перенесено — оновіть сторінку.");

        var message = $"Перенесено на {newDate:dd.MM}: {Numbers(ids)}";
        var snapshot = Snapshot(ws, ids) with { Action = message };
        var orders = await db.Orders.Where(o => ids.Contains(o.Id)).ToListAsync(cancellationToken);
        foreach (var order in orders)
        {
            order.DeliveryDate = newDate;
            (order.ExcludedFromPlan, order.ForcedCourierId, order.IgnoreLightRule) = (false, null, false);
        }
        var layout = ws.Layout();
        foreach (var route in layout.Values) route.RemoveAll(ids.Contains);
        foreach (var id in ids) ws.Stops.Remove(id);
        await saver.Save(ws, layout, [], snapshot, cancellationToken, movedAway: ids);
        return await Done(date, message, cancellationToken);
    }

    // Скасувати останню ручну дію: повертаємо маршрути, рішення, вікна й дати, які були до неї.
    public async Task<Result<PlanEditResultDto>> Undo(DateOnly date, CancellationToken cancellationToken)
    {
        var loaded = await workspaces.Load(date, cancellationToken);
        if (loaded.Refusal is { } refusal) return refusal;
        var plan = loaded.Value!.Plan;
        if (plan.UndoSnapshot == null) return Refusal.Conflict("Немає ручної дії, яку можна скасувати.");
        var snapshot = JsonSerializer.Deserialize<PlanSnapshot>(plan.UndoSnapshot)!;

        var ids = snapshot.Orders.Select(o => o.OrderId).ToList();
        var taken = await db.RouteStops.Where(s => ids.Contains(s.OrderId) && s.Route.RoutePlanId != plan.Id && s.Order.DeliveryDate != date)
            .Select(s => s.OrderId).ToListAsync(cancellationToken);
        if (taken.Count > 0) return Refusal.Conflict($"{Numbers(taken)} уже стоїть у плані іншої дати — скасувати перенесення не можна.");

        var orders = await db.Orders.Where(o => ids.Contains(o.Id)).ToDictionaryAsync(o => o.Id, cancellationToken);
        foreach (var saved in snapshot.Orders)
        {
            var order = orders[saved.OrderId];
            (order.DeliveryDate, order.WindowFrom, order.WindowTo) = (saved.DeliveryDate, saved.WindowFrom, saved.WindowTo);
            (order.IgnoreLightRule, order.ForcedCourierId, order.ExcludedFromPlan) = (saved.IgnoreLightRule, saved.ForcedCourierId, saved.ExcludedFromPlan);
        }
        await db.SaveChangesAsync(cancellationToken);

        // Замовлення могли повернутися з іншої дати — готуємо дані заново вже з ними.
        var ws = await workspaces.Build(plan, loaded.Value.Stops.Keys.Union(ids).ToList(), cancellationToken);
        var layout = ws.Couriers.ToDictionary(c => c.CourierId, _ => new List<int>());
        foreach (var route in snapshot.Routes.Where(r => layout.ContainsKey(r.CourierId)))
            layout[route.CourierId] = route.Stops.Select(s => s.OrderId).Where(ws.Stops.ContainsKey).ToList();
        var notes = snapshot.Routes.SelectMany(r => r.Stops).ToDictionary(s => s.OrderId, s => s.Note);
        await saver.Save(ws, layout, notes, undo: null, cancellationToken);
        return await Done(date, $"Скасовано дію «{snapshot.Action}»", cancellationToken);
    }

    private record Placement(PlanningCourier Courier, Dictionary<int, List<int>> Layout, bool SameCourier, string Note);

    // Шукає місце і перевіряє правила. layout не змінює — повертає новий.
    private static Result<Placement> PlaceInLayout(PlanWorkspace ws, Dictionary<int, List<int>> layout, int orderId, PlaceOrderDto dto)
    {
        var source = layout.FirstOrDefault(r => r.Value.Contains(orderId)).Key;
        if (dto.CourierId is { } wanted && ws.Courier(wanted) == null)
            return Refusal.Conflict("Цей кур'єр цього дня не працює або не має транспорту — увімкніть його в блоці «Хто працює».");
        if (ws.Couriers.Count == 0) return Refusal.Conflict("Цього дня немає працюючих кур'єрів з транспортом — перевірте «Хто працює».");
        if (dto.IgnoreLight) ws.Change(orderId, o => o with { IgnoreLightRule = true });

        var rest = layout.ToDictionary(r => r.Key, r => r.Value.Where(id => id != orderId).ToList());
        var targets = dto.CourierId is { } only ? [ws.Courier(only)!] : ws.Couriers;
        var best = targets.Select(courier =>
            {
                var route = rest[courier.CourierId];
                var exact = dto.Position is { } p ? Math.Clamp(p - 1, 0, route.Count) : dto.AtEnd ? route.Count : (int?)null;
                var (position, after) = exact is { } index
                    ? (index, ws.Timeline(courier, PlanWorkspace.With(route, index, orderId)))
                    : ws.BestPlace(courier, route, orderId);
                // «До» — той самий маршрут: що вже порушено, вдруге не питаємо.
                var before = ws.Timeline(courier, layout[courier.CourierId]);
                var broken = PlanEditRules.New(PlanEditRules.Check(before), PlanEditRules.Check(after));
                return (Courier: courier, Position: position, Route: after, Broken: broken, ExtraKm: after.TotalKm - before.TotalKm);
            })
            .OrderBy(o => o.Broken.Count == 0 ? 0 : 1).ThenBy(o => o.Route.Violations).ThenBy(o => o.ExtraKm).First();

        if (best.Broken.Count > 0 && !dto.Force) return Refuse(ws, orderId, best.Courier, best.Broken, dto);

        rest[best.Courier.CourierId].Insert(best.Position, orderId);
        var stop = ws.Stops[orderId];
        if (best.Route.Stops[best.Position].LiftWithoutPower && stop.IgnoreLightRule)
            best.Broken.Insert(0, new RuleViolation("light", 0, "", $"без ліфта — пішки на {stop.First.Floor} поверх", orderId));
        return new Placement(best.Courier, rest, source == best.Courier.CourierId, PlanEditRules.Note(best.Broken));
    }

    private static Refusal Refuse(PlanWorkspace ws, int orderId, PlanningCourier courier, List<RuleViolation> broken, PlaceOrderDto dto)
    {
        var message = dto.CourierId == null && ws.Couriers.Count > 1
            ? $"№{orderId} не вміщується в жоден маршрут без порушень. Найменше їх у маршруті, який веде {courier.CourierName}"
            : $"№{orderId} не стає сюди без порушень ({courier.CourierName})";
        // Заважає світло — пропонуємо нести пішки.
        var stop = ws.Stops[orderId];
        var alternative = !stop.IgnoreLightRule && stop.Outages.Count > 0 && ServiceTimeRules.NeedsLift(stop, ws.Settings)
            ? $"Можна ігнорувати правило світла: {PlanEditRules.OnFoot(stop)}" : null;
        return Refusal.Conflict(message) with { Details = broken.Select(v => v.Text).ToList(), CanForce = true, Alternative = alternative };
    }

    // Рішення диспетчера лишається в замовленні — «Перебудувати» його врахує.
    private static void Decide(Order order, PlanWorkspace ws, int? courierId)
    {
        order.ExcludedFromPlan = false;
        order.IgnoreLightRule = ws.Stops[order.Id].IgnoreLightRule;
        if (courierId != null) order.ForcedCourierId = courierId;
    }

    private async Task<PlanEditResultDto> Done(DateOnly date, string message, CancellationToken cancellationToken) =>
        new(message, await query.GetDay(date, cancellationToken));

    // Стан до дії: порядок у всіх маршрутах і рішення щодо замовлень, яких вона стосується.
    private PlanSnapshot Snapshot(PlanWorkspace ws, List<int> orderIds)
    {
        var orders = db.Orders.Local.Where(o => orderIds.Contains(o.Id))
            .Select(o => new OrderSnapshot(o.Id, o.DeliveryDate, o.WindowFrom, o.WindowTo, o.IgnoreLightRule, o.ForcedCourierId, o.ExcludedFromPlan)).ToList();
        var routes = ws.Plan.Routes.Select(r => new RouteSnapshot(r.CourierId,
            r.RouteStops.OrderBy(s => s.Sequence).Select(s => new StopSnapshot(s.OrderId, s.ManualNote)).ToList())).ToList();
        return new PlanSnapshot("", routes, orders);
    }

    private static Refusal NotInDay(int orderId, DateOnly date) =>
        Refusal.Conflict($"№{orderId} не можна запланувати на {date:dd.MM}: його вже виконано, скасовано або перенесено. Оновіть сторінку.");

    private static string Numbers(IEnumerable<int> ids) => string.Join(", ", ids.Select(id => $"№{id}"));

    private static string WindowText(OrderWindowDto dto) => (dto.From, dto.To) switch
    {
        (null, null) => "будь-який час",
        ({ } from, null) => $"з {from:HH\\:mm}",
        (null, { } to) => $"до {to:HH\\:mm}",
        ({ } from, { } to) => $"{from:HH\\:mm}–{to:HH\\:mm}",
    };
}

// Стан плану перед ручною дією (RoutePlans.UndoSnapshot).
public record PlanSnapshot(string Action, List<RouteSnapshot> Routes, List<OrderSnapshot> Orders);
public record RouteSnapshot(int CourierId, List<StopSnapshot> Stops);
public record StopSnapshot(int OrderId, string? Note);
public record OrderSnapshot(int OrderId, DateOnly DeliveryDate, TimeOnly? WindowFrom, TimeOnly? WindowTo,
    bool IgnoreLightRule, int? ForcedCourierId, bool ExcludedFromPlan);
