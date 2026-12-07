namespace RouteUa.Application.Planning;

// Що виправлено на кроці перевірки часу (для пояснень).
public record ScheduleFix(PlanningStop Stop, string Kind, PlanningCourier FromCourier, PlanningCourier ToCourier);

// Крок 4: перевірка часу після впорядкування.
// Якщо зупинка порушує вікно клієнта або «потрібен ліфт», а світла в цей час немає —
// пробуємо переставити її в іншу позицію маршруту, потім — іншому кур'єру.
// Перестановку приймаємо, лише якщо проблем у маршрутах стало менше. Не вдалося: вікно — лишаємо з попередженням,
// «потрібен ліфт» без світла — RoutePlanner прибирає зупинку з маршруту в «Не розміщено» (жорстке правило).
public static class ScheduleFixer
{
    public static List<ScheduleFix> Fix(List<CourierRoute> routes, TravelMatrix matrix, PlanningSettings settings)
    {
        var fixes = new List<ScheduleFix>();
        var problems = routes.SelectMany(r => Timeline(r, matrix, settings).Stops
                .Where(t => t.WindowViolated || t.LiftWithoutPower)
                .Select(t => (Route: r, t.Stop, Kind: t.WindowViolated ? ExplanationKinds.Window : ExplanationKinds.Outage)))
            .ToList();

        foreach (var (route, stop, kind) in problems)
        {
            if (!HasProblem(route, stop, matrix, settings)) continue;   // уже виправилось попередньою перестановкою
            if (TryWithinRoute(route, stop, matrix, settings))
                fixes.Add(new ScheduleFix(stop, kind, route.Courier, route.Courier));
            else if (TryOtherCourier(routes, route, stop, matrix, settings) is { } target)
                fixes.Add(new ScheduleFix(stop, kind, route.Courier, target.Courier));
        }
        return fixes;
    }

    // Найкраща інша позиція в тому ж маршруті.
    private static bool TryWithinRoute(CourierRoute route, PlanningStop stop, TravelMatrix matrix, PlanningSettings settings)
    {
        var before = RouteTimeline.CountProblems(Timeline(route, matrix, settings));
        var rest = route.Stops.Where(s => s != stop).ToList();
        var best = BestPosition(route.Courier, rest, stop, matrix, settings);
        if (best == null || best.Value.Problems >= before) return false;

        route.Stops = best.Value.Stops;
        return true;
    }

    // Віддати зупинку іншому кур'єру, якщо в нього вона вміщається і без проблем.
    private static CourierRoute? TryOtherCourier(List<CourierRoute> routes, CourierRoute source, PlanningStop stop, TravelMatrix matrix, PlanningSettings settings)
    {
        var sourceWithout = source.Stops.Where(s => s != stop).ToList();
        var sourceAfter = RouteTimeline.CountProblems(RouteTimeline.Calculate(source.Courier, sourceWithout, matrix, settings));
        var sourceBefore = RouteTimeline.CountProblems(Timeline(source, matrix, settings));

        var options = routes.Where(r => r != source && r.CanCarry(stop))
            .Select(r => (Route: r, Before: RouteTimeline.CountProblems(Timeline(r, matrix, settings)), Best: BestPosition(r.Courier, r.Stops, stop, matrix, settings)))
            .Where(o => o.Best != null && sourceAfter + o.Best.Value.Problems < sourceBefore + o.Before)
            .OrderBy(o => o.Best!.Value.Problems).ThenBy(o => o.Best!.Value.Minutes)
            .ToList();
        if (options.Count == 0) return null;

        var target = options[0];
        source.Stops = sourceWithout;
        target.Route.Stops = target.Best!.Value.Stops;
        return target.Route;
    }

    // Перебирає всі позиції для зупинки; повертає варіант з найменшою кількістю проблем (за рівності — коротший),
    // де сама зупинка без проблем і кур'єр вкладається в зміну.
    private static (List<PlanningStop> Stops, int Problems, double Minutes)? BestPosition(
        PlanningCourier courier, IReadOnlyList<PlanningStop> stops, PlanningStop stop, TravelMatrix matrix, PlanningSettings settings)
    {
        (List<PlanningStop> Stops, int Problems, double Minutes)? best = null;
        for (var position = 0; position <= stops.Count; position++)
        {
            var candidate = stops.ToList();
            candidate.Insert(position, stop);
            var timeline = RouteTimeline.Calculate(courier, candidate, matrix, settings);
            var own = timeline.Stops.First(t => t.Stop == stop);
            if (own.WindowViolated || own.LiftWithoutPower || timeline.EndMinute > RouteTimeline.ToMinutes(courier.ShiftEnd)) continue;

            var problems = RouteTimeline.CountProblems(timeline);
            if (best == null || problems < best.Value.Problems || (problems == best.Value.Problems && timeline.TotalMinutes < best.Value.Minutes))
                best = (candidate, problems, timeline.TotalMinutes);
        }
        return best;
    }

    private static bool HasProblem(CourierRoute route, PlanningStop stop, TravelMatrix matrix, PlanningSettings settings) =>
        Timeline(route, matrix, settings).Stops.Any(t => t.Stop == stop && (t.WindowViolated || t.LiftWithoutPower));

    private static PlannedRoute Timeline(CourierRoute route, TravelMatrix matrix, PlanningSettings settings) =>
        RouteTimeline.Calculate(route.Courier, route.Stops, matrix, settings);
}
