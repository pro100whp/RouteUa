namespace RouteUa.Application.Planning;

// «Наївний» план для метрики «до/після»: так, як роздали б замовлення без системи —
// за порядком надходження (номером замовлення) і порівну між кур'єрами, без оптимізації порядку.
public static class NaivePlan
{
    public static (double Km, double Minutes) Measure(
        IReadOnlyList<PlanningStop> stops, IReadOnlyList<PlanningCourier> couriers, TravelMatrix matrix, PlanningSettings settings)
    {
        if (stops.Count == 0 || couriers.Count == 0) return (0, 0);

        var ordered = stops.OrderBy(s => s.Orders.Min(o => o.OrderId)).ToList();
        var perCourier = (int)Math.Ceiling(ordered.Count / (double)couriers.Count);
        var km = 0.0;
        var minutes = 0.0;
        for (var i = 0; i < couriers.Count; i++)
        {
            var part = ordered.Skip(i * perCourier).Take(perCourier).ToList();
            if (part.Count == 0) continue;
            var route = RouteTimeline.Calculate(couriers[i], part, matrix, settings);
            km += route.TotalKm;
            minutes += route.WorkMinutes;
        }
        return (km, minutes);
    }
}
