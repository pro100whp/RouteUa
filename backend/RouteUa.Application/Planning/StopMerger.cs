namespace RouteUa.Application.Planning;

public static class StopMerger
{
    public static List<PlanningStop> Merge(IEnumerable<PlanningOrder> orders)
    {
        var groups = new List<List<PlanningOrder>>();
        foreach (var order in orders.OrderBy(o => o.OrderId))
        {
            var group = groups.FirstOrDefault(g => g[0].AddressId == order.AddressId && SameDecisions(g[0], order) && WindowsOverlap(g, order));
            if (group != null) group.Add(order);
            else groups.Add([order]);
        }

        // Індекси з 1: нуль у матриці відстаней зарезервовано для складу.
        return groups.Select((g, i) => new PlanningStop(i + 1, g)).ToList();
    }

    private static bool SameDecisions(PlanningOrder a, PlanningOrder b) =>
        a.ForcedCourierId == b.ForcedCourierId && a.IgnoreLightRule == b.IgnoreLightRule;

    private static bool WindowsOverlap(List<PlanningOrder> group, PlanningOrder order)
    {
        var from = group.Append(order).Max(o => o.WindowFrom) ?? TimeOnly.MinValue;
        var to = group.Append(order).Where(o => o.WindowTo != null).Min(o => o.WindowTo) ?? TimeOnly.MaxValue;
        return from < to;
    }
}
