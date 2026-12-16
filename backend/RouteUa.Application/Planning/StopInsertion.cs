namespace RouteUa.Application.Planning;

public class CourierRoute(PlanningCourier courier)
{
    public PlanningCourier Courier { get; } = courier;
    public List<PlanningStop> Stops { get; set; } = [];
    public bool WorksOnBank(string bank) => Stops.Any(s => s.RiverBank == bank);

    public bool CanCarry(PlanningStop stop) => stop.ForcedCourierId is { } forced
        ? forced == Courier.CourierId
        : stop.WeightKg <= Courier.CapacityKg && stop.Seats <= Courier.CapacitySeats;
}

public record Insertion(CourierRoute Route, List<PlanningStop> NewStops, RouteMetrics Before, RouteMetrics After)
{
    public double ExtraCost => PlanCost.Route(After) - PlanCost.Route(Before);
    public double ExtraMinutes => After.DriveMinutes - Before.DriveMinutes;
}

public static class StopInsertion
{
    public static Insertion? Best(CourierRoute route, PlanningStop stop, TravelMatrix matrix, PlanningSettings settings, bool allowViolations = false)
    {
        if (!route.CanCarry(stop)) return null;
        var before = RouteTimeline.Measure(route.Courier, route.Stops, matrix, settings);
        Insertion? best = null;
        for (var position = 0; position <= route.Stops.Count; position++)
        {
            var candidate = new List<PlanningStop>(route.Stops.Count + 1);
            candidate.AddRange(route.Stops);
            candidate.Insert(position, stop);
            var after = RouteTimeline.Measure(route.Courier, candidate, matrix, settings);
            if (after.Violations > before.Violations && !allowViolations) continue;
            if (best == null || after.Violations < best.After.Violations
                             || (after.Violations == best.After.Violations && PlanCost.Route(after) < PlanCost.Route(best.After) - 1e-9))
                best = new Insertion(route, candidate, before, after);
        }
        return best;
    }

    public static List<PlanningStop> InsertAll(List<CourierRoute> routes, IEnumerable<PlanningStop> stops, TravelMatrix matrix, PlanningSettings settings)
    {
        var left = stops.ToList();
        for (var placed = true; placed && left.Count > 0;)
        {
            placed = false;
            foreach (var stop in left.ToList())
            {
                var best = routes.Select(r => Best(r, stop, matrix, settings)).OfType<Insertion>().MinBy(i => i.ExtraCost);
                if (best != null) best.Route.Stops = best.NewStops;
                else if (!InsertWithEjection(routes, stop, matrix, settings))
                {
                    // Неможливе вікно одного клієнта не має блокувати доставку сусідові.
                    if (stop.Orders.Count == 1) continue;
                    left.AddRange(stop.Orders.Select(o => new PlanningStop(stop.Index, [o])));
                }
                left.Remove(stop);
                placed = true;
            }
        }
        return left;
    }

    private static bool InsertWithEjection(List<CourierRoute> routes, PlanningStop stop, TravelMatrix matrix, PlanningSettings settings)
    {
        foreach (var route in routes.Where(r => r.CanCarry(stop)))
        foreach (var ejected in route.Stops.ToList())
        {
            var violations = RouteTimeline.Measure(route.Courier, route.Stops, matrix, settings).Violations;
            var shortened = new CourierRoute(route.Courier) { Stops = route.Stops.Where(s => s != ejected).ToList() };
            if (Best(shortened, stop, matrix, settings) is not { } own || own.After.Violations > violations) continue;
            shortened.Stops = own.NewStops;
            var target = routes.Select(r => Best(r == route ? shortened : r, ejected, matrix, settings))
                .OfType<Insertion>().MinBy(i => i.ExtraCost);
            if (target == null) continue;

            route.Stops = shortened.Stops;
            if (target.Route == shortened) route.Stops = target.NewStops;
            else target.Route.Stops = target.NewStops;
            return true;
        }
        return false;
    }
}
