using RouteUa.Application.Common;
using RouteUa.Application.Dtos.Planning;
using RouteUa.Application.Planning;

namespace RouteUa.Application.Services.Planning;

// Підказки для ручних змін чернетки: куди можна поставити кожне замовлення, а куди — ні і чому.
// Фронт заздалегідь вимикає недозволені стрілки й показує причини в меню «Перенести до…» і в «Не розміщено».
public class PlanOptionsService(PlanWorkspaceLoader workspaces)
{
    private const int HintWindowMinutes = 120;   // вікно, яке пропонуємо узгодити з клієнтом

    public async Task<Result<PlanOptionsDto>> GetOptions(DateOnly date, CancellationToken cancellationToken)
    {
        var loaded = await workspaces.Load(date, cancellationToken);
        if (loaded.Refusal is { } refusal) return refusal;
        var ws = loaded.Value!;
        var layout = ws.Layout();
        // Порушення, які вже є в маршрутах, — щоб підказка стосувалася лише нових.
        var current = ws.Couriers.ToDictionary(c => c.CourierId, c => PlanEditRules.Check(ws.Timeline(c, layout[c.CourierId])));
        return new PlanOptionsDto(ws.Stops.Keys.Order().Select(id => ForOrder(ws, layout, current, id)).ToList());
    }

    private static OrderOptionsDto ForOrder(PlanWorkspace ws, Dictionary<int, List<int>> layout,
        Dictionary<int, List<RuleViolation>> current, int orderId)
    {
        var stop = ws.Stops[orderId];
        var courierId = layout.FirstOrDefault(r => r.Value.Contains(orderId)).Key;
        var couriers = ws.Couriers.Select(c =>
        {
            var rest = layout[c.CourierId].Where(id => id != orderId).ToList();
            var (position, route) = ws.BestPlace(c, rest, orderId);
            var broken = PlanEditRules.New(current[c.CourierId], PlanEditRules.Check(route));
            var arrival = route.Stops[position].ArrivalMinute;
            var text = broken.Count == 0
                ? $"приїде о {RouteTimeline.FormatMinute(arrival)}, {route.TotalKm - ws.Timeline(c, rest).TotalKm:+0.0;-0.0;0} км"
                : string.Join("; ", broken.Select(v => v.ShortText));
            return new CourierOptionDto(c.CourierId, c.CourierName, broken.Count == 0, text);
        }).ToList();

        if (courierId != 0)
        {
            var own = layout[courierId];
            var index = own.IndexOf(orderId);
            string? Blocked(int newIndex)
            {
                if (newIndex < 0 || newIndex >= own.Count) return "далі нікуди";
                var candidate = PlanWorkspace.With(own.Where(id => id != orderId).ToList(), newIndex, orderId);
                var broken = PlanEditRules.New(current[courierId], PlanEditRules.Check(ws.Timeline(ws.Courier(courierId)!, candidate)));
                return broken.Count == 0 ? null : string.Join("; ", broken.Select(v => v.Text));
            }
            return new OrderOptionsDto(orderId, couriers, Blocked(index - 1), Blocked(index + 1), null, null, null, null, null);
        }

        // Нерозміщене: чи допоможе «нести пішки», інше вікно клієнта або завтра.
        var onFoot = OnFoot(ws, layout, current, orderId);
        var (hintFrom, hintTo, hint) = WindowHint(ws, layout, current, orderId);
        var tomorrow = stop.Outages.Count == 0 || !ServiceTimeRules.NeedsLift(stop, ws.Settings) || ws.Couriers.Count == 0 ? null
            : OutageRules.SuggestTomorrow(stop, ws.Couriers.Min(c => c.ShiftStart), ws.Couriers.Max(c => c.ShiftEnd));
        return new OrderOptionsDto(orderId, couriers, null, null, onFoot, hintFrom, hintTo, hint,
            string.IsNullOrEmpty(tomorrow) ? null : $"завтра світло буде {tomorrow}");
    }

    // «Все одно включити»: хто повезе і що його чекає, якщо ігнорувати правило світла. null — правило світла тут ні до чого.
    private static string? OnFoot(PlanWorkspace ws, Dictionary<int, List<int>> layout, Dictionary<int, List<RuleViolation>> current, int orderId)
    {
        var stop = ws.Stops[orderId];
        if (stop.Outages.Count == 0 || !ServiceTimeRules.NeedsLift(stop, ws.Settings)) return null;
        ws.Change(orderId, o => o with { IgnoreLightRule = true });
        var best = BestCourier(ws, layout, current, orderId);
        ws.Stops[orderId] = stop;
        if (best is not { } found) return null;
        var extraPay = stop.Orders.Sum(o => o.Floor - 1) * ws.Plan.Business.RatePerFloorOnFoot;
        return $"{found.Courier.CourierName} приїде о {RouteTimeline.FormatMinute(found.ArrivalMinute)}. Якщо світла не буде, {PlanEditRules.OnFoot(stop)}"
               + (extraPay > 0 ? $", надбавка за підйом — {extraPay:0.##} ₴." : ".");
    }

    // Підказка «якщо вікно 11:00–13:00 — вміститься»: пробуємо поставити замовлення без вікна клієнта.
    private static (TimeOnly? From, TimeOnly? To, string? Text) WindowHint(PlanWorkspace ws, Dictionary<int, List<int>> layout,
        Dictionary<int, List<RuleViolation>> current, int orderId)
    {
        var stop = ws.Stops[orderId];
        if (!stop.HasWindow) return (null, null, null);
        ws.Change(orderId, o => o with { WindowFrom = null, WindowTo = null });
        var best = BestCourier(ws, layout, current, orderId);
        ws.Stops[orderId] = stop;
        if (best is not { } found) return (null, null, null);

        // Вікно з запасом навколо часу приїзду, по «круглих» пів годинах.
        var from = Math.Floor((found.ArrivalMinute - 30) / 30) * 30;
        var (start, end) = (TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(Math.Max(0, from))),
            TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(Math.Min(from + HintWindowMinutes, 24 * 60 - 1))));
        return (start, end, $"якщо вікно {start:HH\\:mm}–{end:HH\\:mm} — вміститься, повезе {found.Courier.CourierName}");
    }

    private static (PlanningCourier Courier, double ArrivalMinute)? BestCourier(PlanWorkspace ws, Dictionary<int, List<int>> layout,
        Dictionary<int, List<RuleViolation>> current, int orderId)
    {
        (PlanningCourier Courier, double ArrivalMinute, double Km)? best = null;
        foreach (var courier in ws.Couriers)
        {
            var route = layout[courier.CourierId];
            var (position, after) = ws.BestPlace(courier, route, orderId);
            if (PlanEditRules.New(current[courier.CourierId], PlanEditRules.Check(after)).Count > 0) continue;
            var km = after.TotalKm - ws.Timeline(courier, route).TotalKm;
            if (best == null || km < best.Value.Km) best = (courier, after.Stops[position].ArrivalMinute, km);
        }
        return best is { } b ? (b.Courier, b.ArrivalMinute) : null;
    }
}
