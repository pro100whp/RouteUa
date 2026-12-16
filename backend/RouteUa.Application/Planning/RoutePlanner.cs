namespace RouteUa.Application.Planning;

public static class RoutePlanner
{
    public static PlanningResult BuildRoutes(PlanningInput input, TravelMatrix matrix, IReadOnlyList<BridgeStatus> bridges)
    {
        var settings = input.Settings;
        var assignment = CourierAssigner.Assign(input, matrix);
        var all = assignment.Routes;

        foreach (var route in all)
            route.Stops = RouteOrdering.Improve(route.Courier, route.Stops, matrix, settings);

        var left = StopInsertion.InsertAll(all, assignment.Unplaced, matrix, settings);

        new PlanOptimizer(all, input.Stops, matrix, settings, lambda: 0).Run();
        left = StopInsertion.InsertAll(all, left, matrix, settings);
        var economyCourier = all.SelectMany(r => r.Stops.Select(s => (Stop: s, r.Courier))).ToDictionary(x => x.Stop, x => x.Courier);

        var balanced = new PlanOptimizer(all, input.Stops, matrix, settings, PlanCost.Lambda(settings));
        var (kmBefore, spreadBefore) = (balanced.Km, balanced.Spread);
        if (settings.BalancePriority > 0)
        {
            balanced.Run();
            left = StopInsertion.InsertAll(all, left, matrix, settings);
        }
        var final = new PlanOptimizer(all, input.Stops, matrix, settings, lambda: 0);
        var balance = new BalanceSummary(spreadBefore, final.Spread, kmBefore, final.Km, final.MovesSince(economyCourier));

        var unplaced = left.Select(s => UnplacedReasons.Explain(s, all, matrix, settings)).ToList();
        var routes = all.Where(r => r.Stops.Count > 0)
            .Select(r => RouteTimeline.Calculate(r.Courier, r.Stops, matrix, settings))
            .ToList();

        var placed = routes.SelectMany(r => r.Stops.Select(s => s.Stop)).ToList();
        var naive = NaivePlan.Measure(placed, input.Couriers, matrix, settings);
        var metrics = new PlanMetrics(naive.Km, naive.Minutes, routes.Sum(r => r.TotalKm), routes.Sum(r => r.WorkMinutes));

        var idle = all.Where(r => r.Stops.Count == 0)
            .Select(r => (r.Courier, PlanOptimizer.CanServeAny(r.Courier, input.Stops, matrix, settings),
                WorkloadReport.IdleReason(r, input.Stops, matrix, settings))).ToList();
        var spreadReason = balance.SpreadAfter > WorkloadReport.SpreadWarningPercent
            ? WorkloadReport.SpreadReason(all, input.Stops, matrix, settings) : null;
        var explanations = PlanExplainer.Explain(new ExplainContext(
            routes, assignment.Decisions, unplaced, matrix, bridges, metrics, settings, balance, spreadReason, idle));

        return new PlanningResult(routes, unplaced, explanations, metrics, balance, spreadReason);
    }
}
