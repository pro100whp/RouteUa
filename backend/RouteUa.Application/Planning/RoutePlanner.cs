namespace RouteUa.Application.Planning;

// Алгоритм планування маршрутів (розділ 7 специфікації) — чиста функція: без БД і мережі.
// Вхід: зупинки (вже склеєні StopMerger), кур'єри з транспортом, матриця відстаней з урахуванням мостів.
// Вихід: маршрути з ETA, нерозміщені зупинки, пояснення, метрики «до/після».
public static class RoutePlanner
{
    public static PlanningResult BuildRoutes(PlanningInput input, TravelMatrix matrix, IReadOnlyList<BridgeStatus> bridges)
    {
        // Крок 2: розподіл між кур'єрами
        var assignment = CourierAssigner.Assign(input, matrix);

        // Крок 3: порядок у кожному маршруті
        foreach (var route in assignment.Routes)
            route.Stops = ChooseOrder(route, matrix, input.Settings);

        // Крок 4: вікна клієнтів і світло для «потрібен ліфт» (переставити в маршруті → віддати іншому кур'єру)
        var fixes = ScheduleFixer.Fix(assignment.Routes, matrix, input.Settings);

        // Крок 4а: жорстке правило світла — що так і не вдалося поставити у час зі світлом, іде в «Не розміщено»
        assignment.Unplaced.AddRange(RemoveLiftStopsWithoutPower(assignment.Routes, matrix, input.Settings));

        // Крок 4б (режим Balanced): вирівняти тривалість маршрутів між кур'єрами
        var balance = input.Settings.BalanceWorkload ? WorkloadBalancer.Balance(assignment.Routes, matrix, input.Settings) : null;

        var routes = assignment.Routes
            .Where(r => r.Stops.Count > 0)
            .Select(r => RouteTimeline.Calculate(r.Courier, r.Stops, matrix, input.Settings))
            .ToList();

        // Крок 6: метрики — наївний план на тих самих зупинках
        var placed = routes.SelectMany(r => r.Stops.Select(s => s.Stop)).ToList();
        var naive = NaivePlan.Measure(placed, input.Couriers, matrix, input.Settings);
        var metrics = new PlanMetrics(naive.Km, naive.Minutes, routes.Sum(r => r.TotalKm), routes.Sum(r => r.WorkMinutes));

        // Крок 5: пояснення
        var explanations = PlanExplainer.Explain(new ExplainContext(
            routes, assignment.Decisions, fixes, assignment.Unplaced, matrix, bridges, metrics, input.Settings, balance));

        return new PlanningResult(routes, assignment.Unplaced, explanations, metrics);
    }

    // Прибирає з маршрутів зупинки «потрібен ліфт», які припадають на час без світла (з запасом 15 хв).
    // По одній: після прибирання однієї наступні зупинки зсуваються раніше, і проблема в інших може зникнути.
    public static List<UnplacedStop> RemoveLiftStopsWithoutPower(List<CourierRoute> routes, TravelMatrix matrix, PlanningSettings settings)
    {
        var removed = new List<UnplacedStop>();
        foreach (var route in routes)
        {
            while (RouteTimeline.Calculate(route.Courier, route.Stops, matrix, settings).Stops
                       .FirstOrDefault(s => s.LiftWithoutPower) is { } blocked)
            {
                route.Stops = route.Stops.Where(s => s != blocked.Stop).ToList();
                removed.Add(UnplacedReasons.NoLightWindow(blocked.Stop, routes));
            }
        }
        return removed;
    }

    // «Найближчий сусід» + 2-opt. Вони не знають про вікна клієнтів, тому якщо новий порядок
    // порушує більше вікон, ніж порядок, у якому зупинки вставлялися, — лишаємо порядок вставки.
    public static List<PlanningStop> ChooseOrder(CourierRoute route, TravelMatrix matrix, PlanningSettings settings)
    {
        if (route.Stops.Count < 2) return route.Stops;

        var optimized = RouteOrdering.TwoOpt(RouteOrdering.NearestNeighbour(route.Stops, matrix), matrix);
        var optimizedProblems = RouteTimeline.CountProblems(RouteTimeline.Calculate(route.Courier, optimized, matrix, settings));
        var insertionProblems = RouteTimeline.CountProblems(RouteTimeline.Calculate(route.Courier, route.Stops, matrix, settings));
        if (optimizedProblems <= insertionProblems) return optimized;

        // Інакше покращуємо порядок вставки тим самим 2-opt, але без нових порушень.
        return RouteOrdering.TwoOpt(route.Stops, matrix,
            candidate => RouteTimeline.CountProblems(RouteTimeline.Calculate(route.Courier, candidate, matrix, settings)) <= insertionProblems);
    }
}
