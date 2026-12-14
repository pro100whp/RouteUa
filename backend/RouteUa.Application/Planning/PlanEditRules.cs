namespace RouteUa.Application.Planning;

// Порушення правила в маршруті: Key — що саме і де (щоб порівняти «до» і «після»), Amount — наскільки (хвилини, кг),
// Text — наслідок людською мовою для диспетчера.
public record RuleViolation(string Key, double Amount, string Text, string ShortText, int? OrderId = null);

// Перевірка ручних змін: які жорсткі правила порушує маршрут і що з цього з'явилося саме через дію диспетчера.
public static class PlanEditRules
{
    private const double NoticeableMinutes = 5;   // порушення, яке вже було, вважаємо новим, якщо стало гіршим на стільки

    public static List<RuleViolation> Check(PlannedRoute route)
    {
        var courier = route.Courier;
        var result = new List<RuleViolation>();
        foreach (var timing in route.Stops)
        {
            var stop = timing.Stop;
            var id = stop.First.OrderId;
            var eta = RouteTimeline.FormatMinute(timing.ArrivalMinute);
            if (double.IsInfinity(timing.ArrivalMinute))
            {
                result.Add(new RuleViolation($"road{id}", 0, $"{stop.OrderNumbers}: немає проїзду — мости через Дніпро закрито", "немає проїзду", id));
                break;
            }
            if (stop.WeightKg > courier.CapacityKg)
                result.Add(new RuleViolation($"kg{id}", (double)(stop.WeightKg - courier.CapacityKg),
                    $"{stop.OrderNumbers}: {stop.WeightKg:0.#} кг — перевищення місткості «{courier.VehicleName}» на {stop.WeightKg - courier.CapacityKg:0.#} кг",
                    $"перевищення місткості на {stop.WeightKg - courier.CapacityKg:0.#} кг", id));
            else if (stop.Seats > courier.CapacitySeats)
                result.Add(new RuleViolation($"seats{id}", stop.Seats - courier.CapacitySeats,
                    $"{stop.OrderNumbers}: {stop.Seats} великих бутлів, а в «{courier.VehicleName}» вміщується {courier.CapacitySeats}",
                    $"на {stop.Seats - courier.CapacitySeats} бутлів більше, ніж вміщується", id));
            if (timing.LiftWithoutPower && !stop.IgnoreLightRule)
                result.Add(new RuleViolation($"light{id}", 0, $"{stop.OrderNumbers}: о {eta} немає світла ({string.Join(", ", stop.Outages)}) — {OnFoot(stop)}",
                    "без ліфта — пішки", id));
            if (timing.WindowViolated)
            {
                var late = timing.ArrivalMinute - RouteTimeline.ToMinutes(stop.WindowTo!.Value);
                result.Add(new RuleViolation($"window{id}", late,
                    $"{stop.OrderNumbers}: кур'єр приїде о {eta}, а вікно клієнта — до {stop.WindowTo:HH\\:mm} (запізнення {late:0} хв)",
                    $"поза вікном клієнта, запізнення {late:0} хв", id));
            }
        }
        var overtime = route.EndMinute - RouteTimeline.ToMinutes(courier.ShiftEnd);
        if (route.Stops.Count > 0 && overtime >= 1 && double.IsFinite(overtime))
            result.Add(new RuleViolation("shift", overtime,
                $"{courier.CourierName} вийде за зміну на {overtime:0} хв — повернеться о {RouteTimeline.FormatMinute(route.EndMinute)} замість {courier.ShiftEnd:HH\\:mm}",
                $"кур'єр вийде за зміну на {overtime:0} хв"));
        return result;
    }

    // Лише ті порушення, яких до правки не було (або вони стали помітно гіршими).
    public static List<RuleViolation> New(IReadOnlyList<RuleViolation> before, IReadOnlyList<RuleViolation> after) =>
        after.Where(a => before.FirstOrDefault(b => b.Key == a.Key) is not { } old || a.Amount > old.Amount + NoticeableMinutes).ToList();

    // «кур'єр понесе 57 кг пішки на 12 поверх (+11 хв)»
    public static string OnFoot(PlanningStop stop)
    {
        var heavy = stop.Orders.OrderByDescending(o => o.Floor).First();
        return $"кур'єр понесе {stop.WeightKg:0.#} кг пішки на {heavy.Floor} поверх (+{stop.Orders.Sum(ServiceTimeRules.WalkingMinutes):0} хв)";
    }

    // Позначка зупинки в маршруті: «вручну» або «вручну, всупереч правилу: …» (поле RouteStops.ManualNote).
    public static string Note(IEnumerable<RuleViolation> violations)
    {
        var broken = string.Join("; ", violations.Select(v => v.ShortText).Distinct());
        var text = broken == "" ? "вручну" : $"вручну, всупереч правилу: {broken}";
        return text.Length > 300 ? text[..299] + "…" : text;
    }
}
