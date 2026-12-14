namespace RouteUa.Application.Planning;

// Чому кур'єр без маршруту і чому розкид завантаження великий — людською мовою (для «Планування» і пояснень).
public static class WorkloadReport
{
    public const double SpreadWarningPercent = 20;

    public static string IdleReason(CourierRoute idle, IReadOnlyList<PlanningStop> stops, TravelMatrix matrix, PlanningSettings settings)
    {
        var courier = idle.Courier;
        if (!stops.Any(idle.CanCarry)) return $"усі замовлення завеликі для «{courier.VehicleName}» (до {courier.CapacityKg:0.#} кг / {courier.CapacitySeats} місць)";
        if (!PlanOptimizer.CanServeAny(courier, stops, matrix, settings))
            return $"у зміну {courier.ShiftStart:HH\\:mm}–{courier.ShiftEnd:HH\\:mm} не вміщується жодне замовлення — заважають вікна клієнтів, світло або відстань";
        return settings.BalancePriority == 0
            ? "інші кур'єри розвезуть усе з меншим пробігом (у налаштуваннях вибрано «менше км»)"
            : "усі замовлення вигідніше розподілити між іншими — окремий виїзд дав би забагато зайвих кілометрів";
    }

    // Чому не вдалося вирівняти: дивимось, що заважає найменш завантаженому взяти зупинки найбільш завантаженого.
    public static string SpreadReason(List<CourierRoute> routes, IReadOnlyList<PlanningStop> stops, TravelMatrix matrix, PlanningSettings settings)
    {
        if (settings.BalancePriority == 0) return "у налаштуваннях вибрано «менше км», а не рівномірність";
        var counted = routes.Where(r => r.Stops.Count > 0 || PlanOptimizer.CanServeAny(r.Courier, stops, matrix, settings))
            .OrderBy(r => Utilization(r, matrix, settings)).ToList();
        if (counted.Count < 2) return "працює лише один кур'єр";
        var (low, high) = (counted[0], counted[^1]);
        var tooBig = high.Stops.Count(s => !low.CanCarry(s));
        var blocked = high.Stops.Count(s => low.CanCarry(s) && StopInsertion.Best(low, s, matrix, settings) == null);
        var name = low.Courier.CourierName;
        if (tooBig * 2 >= high.Stops.Count) return $"більшість замовлень завеликі для «{low.Courier.VehicleName}» ({name})";
        if ((tooBig + blocked) * 2 >= high.Stops.Count)
            return $"вікна клієнтів і графік світла не дають передати зупинки кур'єру {name} (зміна {low.Courier.ShiftStart:HH\\:mm}–{low.Courier.ShiftEnd:HH\\:mm})";
        return "подальше вирівнювання коштувало б забагато зайвих кілометрів";
    }

    private static double Utilization(CourierRoute route, TravelMatrix matrix, PlanningSettings settings) =>
        RouteTimeline.Measure(route.Courier, route.Stops, matrix, settings).WorkMinutes / Math.Max(1, route.Courier.ShiftMinutes);
}
