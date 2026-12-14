namespace RouteUa.Application.Planning;

// Алгоритм планування маршрутів (розділ 7 специфікації) — чиста функція: без БД і мережі.
// Вхід: зупинки (вже склеєні StopMerger), кур'єри з транспортом, матриця відстаней з урахуванням мостів.
// Вихід: маршрути з ETA, нерозміщені зупинки, пояснення, метрики «до/після». Однаковий вхід → однаковий план.
public static class RoutePlanner
{
    public static PlanningResult BuildRoutes(PlanningInput input, TravelMatrix matrix, IReadOnlyList<BridgeStatus> bridges)
    {
        var settings = input.Settings;
        // Крок 2: розподіл між кур'єрами (вставка з урахуванням вікон, світла, місткості й зміни)
        var assignment = CourierAssigner.Assign(input, matrix);
        var all = assignment.Routes;

        // Крок 3: порядок у кожному маршруті
        foreach (var route in all)
            route.Stops = RouteOrdering.Improve(route.Courier, route.Stops, matrix, settings);

        // Крок 4: довставити все, що ще можна (після впорядкування в маршрутах з'являються нові місця)
        var left = StopInsertion.InsertAll(all, assignment.Unplaced, matrix, settings);

        // Крок 5: локальний пошук на мінімум км — це точка відліку «скільки коштує рівномірність»
        new PlanOptimizer(all, input.Stops, matrix, settings, lambda: 0).Run();
        left = StopInsertion.InsertAll(all, left, matrix, settings);
        var economyCourier = all.SelectMany(r => r.Stops.Select(s => (Stop: s, r.Courier))).ToDictionary(x => x.Stop, x => x.Courier);

        // Крок 6: локальний пошук з рівномірністю (λ — повзунок у налаштуваннях)
        var balanced = new PlanOptimizer(all, input.Stops, matrix, settings, PlanCost.Lambda(settings));
        var (kmBefore, spreadBefore) = (balanced.Km, balanced.Spread);
        if (settings.BalancePriority > 0)
        {
            balanced.Run();
            left = StopInsertion.InsertAll(all, left, matrix, settings);
        }
        var final = new PlanOptimizer(all, input.Stops, matrix, settings, lambda: 0);   // лише показники після всіх кроків
        var balance = new BalanceSummary(spreadBefore, final.Spread, kmBefore, final.Km, NetMoves(all, economyCourier, balanced.Moves));

        var unplaced = left.Select(s => UnplacedReasons.Explain(s, all, matrix, settings)).ToList();
        var routes = all.Where(r => r.Stops.Count > 0)
            .Select(r => RouteTimeline.Calculate(r.Courier, r.Stops, matrix, settings))
            .ToList();

        // Крок 7: метрики — наївний план на тих самих зупинках
        var placed = routes.SelectMany(r => r.Stops.Select(s => s.Stop)).ToList();
        var naive = NaivePlan.Measure(placed, input.Couriers, matrix, settings);
        var metrics = new PlanMetrics(naive.Km, naive.Minutes, routes.Sum(r => r.TotalKm), routes.Sum(r => r.WorkMinutes));

        // Крок 8: пояснення
        var idle = all.Where(r => r.Stops.Count == 0)
            .Select(r => (r.Courier, PlanOptimizer.CanServeAny(r.Courier, input.Stops, matrix, settings),
                WorkloadReport.IdleReason(r, input.Stops, matrix, settings))).ToList();
        var spreadReason = balance.SpreadAfter > WorkloadReport.SpreadWarningPercent
            ? WorkloadReport.SpreadReason(all, input.Stops, matrix, settings) : null;
        var explanations = PlanExplainer.Explain(new ExplainContext(
            routes, assignment.Decisions, unplaced, matrix, bridges, metrics, settings, balance, spreadReason, idle));

        return new PlanningResult(routes, unplaced, explanations, metrics, balance, spreadReason);
    }

    // Зупинка могла переходити кілька разів — лишаємо один запис: від кого вона пішла з плану «мінімум км» і до кого дійшла.
    private static List<BalanceMove> NetMoves(List<CourierRoute> routes, Dictionary<PlanningStop, PlanningCourier> before, List<BalanceMove> log) =>
        (from route in routes
         from stop in route.Stops
         where before.TryGetValue(stop, out var first) && first != route.Courier
         let last = log.LastOrDefault(m => m.Stop == stop && m.ToCourier == route.Courier)
         where last != null
         select last with { FromCourier = before[stop] }).ToList();
}
