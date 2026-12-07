namespace RouteUa.Application.Planning;

// Крок 4: час прибуття (ETA) на кожну зупинку маршруту в заданому порядку.
// ETA = виїзд зі складу на початку зміни + час у дорозі + обслуговування попередніх зупинок
// (+ очікування, якщо приїхали раніше за вікно клієнта). Наприкінці кур'єр повертається на склад.
public static class RouteTimeline
{
    public static PlannedRoute Calculate(PlanningCourier courier, IReadOnlyList<PlanningStop> stops, TravelMatrix matrix, PlanningSettings settings)
    {
        var start = ToMinutes(courier.ShiftStart);
        var now = start;
        var totalKm = 0.0;
        var previousIndex = 0;
        PlanningStop? previous = null;
        var timings = new List<StopTiming>();

        foreach (var stop in stops)
        {
            var timing = Visit(stop, previous, now + matrix.Minutes[previousIndex, stop.Index], matrix.Km[previousIndex, stop.Index], settings);
            timings.Add(timing);
            now = timing.ArrivalMinute + timing.ServiceMinutes;
            totalKm += timing.LegKm;
            previousIndex = stop.Index;
            previous = stop;
        }

        now += matrix.Minutes[previousIndex, 0];
        totalKm += matrix.Km[previousIndex, 0];

        // Перша зупинка з вікном пізніше за початок зміни: немає сенсу виїжджати рано й чекати під дверима —
        // кур'єр виїжджає пізніше. Час прибуття на всі зупинки від цього не змінюється, лише тривалість маршруту.
        if (timings.Count > 0 && timings[0].WaitMinutes > 0)
        {
            start += timings[0].WaitMinutes;
            timings[0] = timings[0] with { WaitMinutes = 0 };
        }
        return new PlannedRoute(courier, timings, totalKm, start, now);
    }

    private static StopTiming Visit(PlanningStop stop, PlanningStop? previous, double arrival, double legKm, PlanningSettings settings)
    {
        // Раніше за вікно — чекаємо його початку.
        var wait = 0.0;
        if (stop.WindowFrom is { } from && arrival < ToMinutes(from))
        {
            wait = ToMinutes(from) - arrival;
            arrival += wait;
        }

        // Ліфт працює, якщо за графіком є світло весь час, поки кур'єр у будинку.
        var continuesPrevious = previous?.AddressId == stop.AddressId;
        var visitEnd = arrival + ServiceTimeRules.ServiceMinutes(stop, liftWorks: true, continuesPrevious);
        var liftWorks = !ServiceTimeRules.HasOutage(stop, arrival, visitEnd);
        var needsLift = ServiceTimeRules.NeedsLift(stop, settings);
        var windowViolated = stop.WindowTo is { } to && arrival > ToMinutes(to);
        // Жорстке правило: «потрібен ліфт» — лише зі світлом і з запасом 15 хв до відключення.
        var liftWithoutPower = needsLift && OutageRules.LiftBlocked(stop.Outages, arrival, visitEnd);

        var orderMinutes = ServiceTimeRules.OrderServiceMinutes(stop, liftWorks, continuesPrevious);
        return new StopTiming(stop, arrival, orderMinutes.Sum(), wait, legKm, orderMinutes, liftWorks,
            needsLift, liftWithoutPower, NoPowerWarning: !needsLift && !liftWorks, windowViolated);
    }

    // Скільки «проблем» у маршруті: порушені вікна, ліфт без світла, вихід за зміну.
    // Менше — краще; так порівнюємо варіанти порядку зупинок. NoPowerWarning — лише інформація, не проблема.
    public static int CountProblems(PlannedRoute route) =>
        route.Stops.Count(s => s.WindowViolated) + route.Stops.Count(s => s.LiftWithoutPower)
        + (route.EndMinute > ToMinutes(route.Courier.ShiftEnd) ? 1 : 0);

    public static double ToMinutes(TimeOnly time) => time.ToTimeSpan().TotalMinutes;

    public static string FormatMinute(double minute) =>
        double.IsInfinity(minute) ? "—" : TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(Math.Min(minute, 24 * 60 - 1))).ToString("HH:mm");
}
