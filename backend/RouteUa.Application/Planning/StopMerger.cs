namespace RouteUa.Application.Planning;

// Крок 1 алгоритму: склеює замовлення на одну адресу (будинок) в одну зупинку —
// кур'єр паркується один раз і розносить усе за один захід.
// Замовлення не склеюються, якщо їхні вікна доставки не перетинаються (тоді це різні візити).
public static class StopMerger
{
    public static List<PlanningStop> Merge(IEnumerable<PlanningOrder> orders)
    {
        var groups = new List<List<PlanningOrder>>();
        foreach (var order in orders.OrderBy(o => o.OrderId))
        {
            var group = groups.FirstOrDefault(g => g[0].AddressId == order.AddressId && WindowsOverlap(g, order));
            if (group != null) group.Add(order);
            else groups.Add([order]);
        }

        // Індекси з 1: нуль у матриці відстаней зарезервовано для складу.
        return groups.Select((g, i) => new PlanningStop(i + 1, g)).ToList();
    }

    // Чи має замовлення спільний час з усіма вже склеєними (без вікна — підходить до будь-якого).
    private static bool WindowsOverlap(List<PlanningOrder> group, PlanningOrder order)
    {
        var from = group.Append(order).Max(o => o.WindowFrom) ?? TimeOnly.MinValue;
        var to = group.Append(order).Where(o => o.WindowTo != null).Min(o => o.WindowTo) ?? TimeOnly.MaxValue;
        return from < to;
    }
}
