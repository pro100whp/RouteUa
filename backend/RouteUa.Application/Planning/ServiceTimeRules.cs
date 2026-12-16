namespace RouteUa.Application.Planning;

public static class ServiceTimeRules
{
    public const double BaseServiceMinutes = 5;
    public const double ExtraOrderMinutes = 2;
    public const double MinutesPerFloorOnFoot = 1;

    // Якщо ліфта в будинку немає взагалі, правило не діє: несуть пішки за будь-яких умов.
    public static bool NeedsLift(PlanningOrder order, PlanningSettings settings) =>
        order.HasLift && order.Floor >= settings.LiftFloorThreshold && order.WeightKg >= settings.LiftWeightThresholdKg;

    public static bool NeedsLift(PlanningStop stop, PlanningSettings settings)
    {
        foreach (var order in stop.Orders)
            if (NeedsLift(order, settings)) return true;
        return false;
    }

    public static bool HasOutage(PlanningStop stop, double fromMinute, double toMinute) =>
        stop.Outages.Any(o => o.Overlaps(fromMinute, toMinute));

    // continuesPrevious — попередня зупинка в тому ж будинку, базові 5 хв уже враховані.
    public static double ServiceMinutes(PlanningStop stop, bool liftWorks, bool continuesPrevious = false)
    {
        var total = 0.0;
        for (var i = 0; i < stop.Orders.Count; i++) total += OrderMinutes(stop.Orders[i], liftWorks, i == 0 && !continuesPrevious);
        return total;
    }

    public static List<double> OrderServiceMinutes(PlanningStop stop, bool liftWorks, bool continuesPrevious = false) =>
        stop.Orders.Select((order, i) => OrderMinutes(order, liftWorks, i == 0 && !continuesPrevious)).ToList();

    private static double OrderMinutes(PlanningOrder order, bool liftWorks, bool isFirstInVisit)
    {
        var walks = !order.HasLift || !liftWorks;
        return (isFirstInVisit ? BaseServiceMinutes : ExtraOrderMinutes) + (walks ? WalkingMinutes(order) : 0);
    }

    // Підйом пішки: перший поверх — без сходів.
    public static double WalkingMinutes(PlanningOrder order) => Math.Max(0, order.Floor - 1) * MinutesPerFloorOnFoot;
}
