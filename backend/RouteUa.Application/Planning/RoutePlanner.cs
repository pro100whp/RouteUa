namespace RouteUa.Application.Planning;

// Алгоритм планування маршрутів (розділ 7 специфікації) — чиста функція: без БД і мережі.
// Вхід: зупинки (вже склеєні StopMerger), кур'єри з транспортом, матриця відстаней з урахуванням мостів.
// Вихід: маршрути з ETA, нерозміщені зупинки, пояснення, метрики «до/після».
public static class RoutePlanner
{
    public static PlanningResult BuildRoutes(PlanningInput input, TravelMatrix matrix, IReadOnlyList<BridgeStatus> bridges)
    {
        var settings = input.Settings;
        // Крок 2: розподіл між кур'єрами (вставка з урахуванням вікон, світла, місткості й зміни)
        var assignment = CourierAssigner.Assign(input, matrix);

        // Крок 3: порядок у кожному маршруті
        foreach (var route in assignment.Routes)
            route.Stops = RouteOrdering.Improve(route.Courier, route.Stops, matrix, settings);

        // Крок 4: довставити все, що ще можна (після впорядкування в маршрутах з'являються нові місця)
        var left = StopInsertion.InsertAll(assignment.Routes, assignment.Unplaced, matrix, settings);

        // Крок 4а (режим Balanced): вирівняти тривалість маршрутів між кур'єрами і ще раз спробувати довставити
        var balance = settings.BalanceWorkload ? WorkloadBalancer.Balance(assignment.Routes, matrix, settings) : null;
        left = StopInsertion.InsertAll(assignment.Routes, left, matrix, settings);
        var unplaced = left.Select(s => UnplacedReasons.Explain(s, assignment.Routes, matrix, settings)).ToList();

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
            routes, assignment.Decisions, unplaced, matrix, bridges, metrics, input.Settings, balance));

        return new PlanningResult(routes, unplaced, explanations, metrics);
    }
}
