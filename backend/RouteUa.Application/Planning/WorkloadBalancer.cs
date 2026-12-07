namespace RouteUa.Application.Planning;

// Перенесення зупинки заради рівномірності (для пояснення): від кого, кому і на скільки км зріс загальний пробіг.
public record BalanceMove(PlanningStop Stop, PlanningCourier FromCourier, PlanningCourier ToCourier, double ExtraKm);

// Підсумок балансування для пояснення «рівномірність»: тривалість найдовшого маршруту і пробіг до/після.
public record BalanceSummary(double LongestBeforeMinutes, double LongestAfterMinutes, double KmBefore, double KmAfter, List<BalanceMove> Moves);

// Крок 3б (режим Balanced): вирівнювання навантаження між кур'єрами.
// Жадібний розподіл економить кілометри, тому може вийти «один кур'єр 8 год, інший 20 хв».
// Тут по одній переносимо зупинки з НАЙДОВШОГО маршруту в коротші, поки:
//   - обидва змінені маршрути стають коротшими за найдовший (отже, максимальна тривалість зменшується);
//   - загальний пробіг зріс не більше ніж на 15 % від пробігу до балансування;
//   - вистачає місткості, кур'єр-отримувач вкладається у СВОЮ зміну, не з'являються нові проблеми
//     (порушені вікна клієнтів, ліфт без світла).
// З кількох можливих переносів беремо той, що додає найменше кілометрів.
public static class WorkloadBalancer
{
    public const double MaxExtraKmShare = 0.15;
    private const double MinGainMinutes = 1;   // дрібніші покращення не варті зайвих кілометрів
    private const int MaxMoves = 200;          // запобіжник: кожен перенос скорочує найдовший маршрут, тож цикл скінченний

    public static BalanceSummary Balance(List<CourierRoute> routes, TravelMatrix matrix, PlanningSettings settings)
    {
        if (routes.Count == 0) return new BalanceSummary(0, 0, 0, 0, []);
        var kmBefore = routes.Sum(r => Timeline(r, matrix, settings).TotalKm);
        var longestBefore = routes.Max(r => Timeline(r, matrix, settings).TotalMinutes);
        var kmLimit = kmBefore * (1 + MaxExtraKmShare);
        var moves = new List<BalanceMove>();

        while (moves.Count < MaxMoves)
        {
            var longest = routes.Where(r => r.Stops.Count > 0).MaxBy(r => Timeline(r, matrix, settings).TotalMinutes);
            if (longest == null) break;

            var move = BestMove(longest, routes, matrix, settings, kmLimit);
            if (move == null) break;   // найдовший маршрут уже не скоротити — зупиняємось

            longest.Stops = move.SourceStops;
            move.Target.Stops = move.TargetStops;
            moves.Add(new BalanceMove(move.Stop, longest.Courier, move.Target.Courier, move.KmAfter - move.KmBefore));
        }

        PolishOrder(routes, moves, matrix, settings);
        return new BalanceSummary(longestBefore, routes.Max(r => Timeline(r, matrix, settings).TotalMinutes),
            kmBefore, routes.Sum(r => Timeline(r, matrix, settings).TotalKm), moves);
    }

    private record Candidate(PlanningStop Stop, CourierRoute Target, List<PlanningStop> SourceStops, List<PlanningStop> TargetStops,
        double KmBefore, double KmAfter, double NewLongestMinutes);

    // Найдешевший (за кілометрами) перенос однієї зупинки з найдовшого маршруту, який скорочує найдовший маршрут.
    private static Candidate? BestMove(CourierRoute longest, List<CourierRoute> routes, TravelMatrix matrix, PlanningSettings settings, double kmLimit)
    {
        var source = Timeline(longest, matrix, settings);
        var totalKm = routes.Sum(r => Timeline(r, matrix, settings).TotalKm);
        Candidate? best = null;

        foreach (var stop in longest.Stops)
        {
            var sourceStops = longest.Stops.Where(s => s != stop).ToList();
            var sourceAfter = RouteTimeline.Calculate(longest.Courier, sourceStops, matrix, settings);

            foreach (var target in routes.Where(r => r != longest && r.CanCarry(stop)))
            {
                var targetBefore = Timeline(target, matrix, settings);
                var problemsBefore = RouteTimeline.CountProblems(source) + RouteTimeline.CountProblems(targetBefore);
                var insertion = BestInsertion(target, stop, matrix, settings, problemsBefore - RouteTimeline.CountProblems(sourceAfter));
                if (insertion == null) continue;

                var newLongest = Math.Max(sourceAfter.TotalMinutes, insertion.Value.Timeline.TotalMinutes);
                if (newLongest > source.TotalMinutes - MinGainMinutes) continue;

                var kmAfter = totalKm - source.TotalKm - targetBefore.TotalKm + sourceAfter.TotalKm + insertion.Value.Timeline.TotalKm;
                if (kmAfter > kmLimit) continue;

                if (best == null || kmAfter < best.KmAfter - 1e-6 || (Math.Abs(kmAfter - best.KmAfter) < 1e-6 && newLongest < best.NewLongestMinutes))
                    best = new Candidate(stop, target, sourceStops, insertion.Value.Stops, totalKm, kmAfter, newLongest);
            }
        }
        return best;
    }

    // Найкоротша позиція для зупинки в маршруті отримувача: у межах його зміни і без нових проблем
    // (maxProblems — скільки проблем може бути в маршруті отримувача, щоб разом їх не стало більше).
    private static (List<PlanningStop> Stops, PlannedRoute Timeline)? BestInsertion(
        CourierRoute target, PlanningStop stop, TravelMatrix matrix, PlanningSettings settings, int maxProblems)
    {
        (List<PlanningStop> Stops, PlannedRoute Timeline)? best = null;
        for (var position = 0; position <= target.Stops.Count; position++)
        {
            var candidate = target.Stops.ToList();
            candidate.Insert(position, stop);
            var timeline = RouteTimeline.Calculate(target.Courier, candidate, matrix, settings);
            if (double.IsInfinity(timeline.EndMinute) || timeline.EndMinute > RouteTimeline.ToMinutes(target.Courier.ShiftEnd)) continue;
            if (RouteTimeline.CountProblems(timeline) > maxProblems) continue;
            if (best == null || timeline.TotalMinutes < best.Value.Timeline.TotalMinutes) best = (candidate, timeline);
        }
        return best;
    }

    // Після переносів — 2-opt у змінених маршрутах (лише якщо не з'являються нові проблеми).
    private static void PolishOrder(List<CourierRoute> routes, List<BalanceMove> moves, TravelMatrix matrix, PlanningSettings settings)
    {
        var changed = moves.SelectMany(m => new[] { m.FromCourier, m.ToCourier }).ToHashSet();
        foreach (var route in routes.Where(r => changed.Contains(r.Courier) && r.Stops.Count > 1))
        {
            var problems = RouteTimeline.CountProblems(Timeline(route, matrix, settings));
            route.Stops = RouteOrdering.TwoOpt(route.Stops, matrix,
                candidate => RouteTimeline.CountProblems(RouteTimeline.Calculate(route.Courier, candidate, matrix, settings)) <= problems);
        }
    }

    private static PlannedRoute Timeline(CourierRoute route, TravelMatrix matrix, PlanningSettings settings) =>
        RouteTimeline.Calculate(route.Courier, route.Stops, matrix, settings);
}
