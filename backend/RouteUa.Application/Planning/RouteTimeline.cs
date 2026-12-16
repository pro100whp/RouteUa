namespace RouteUa.Application.Planning;

public readonly record struct RouteMetrics(double Km, double DriveMinutes, double ServiceMinutes, double WaitMinutes, double EndMinute, int Violations)
{
    public double WorkMinutes => DriveMinutes + ServiceMinutes;
}

public static class RouteTimeline
{
    private const int UnreachableViolations = 1_000_000;

    public static PlannedRoute Calculate(PlanningCourier courier, IReadOnlyList<PlanningStop> stops, TravelMatrix matrix, PlanningSettings settings)
    {
        var start = ToMinutes(courier.ShiftStart);
        var timings = new List<StopTiming>(stops.Count);
        var metrics = Walk(courier, stops, matrix, settings, start, timings);

        // Немає сенсу виїжджати рано й чекати під дверима: виїзд пізніше на час першого очікування.
        while (timings.FirstOrDefault(t => t.WaitMinutes > 0.01) is { } waiting && double.IsFinite(metrics.EndMinute))
        {
            var later = new List<StopTiming>(stops.Count);
            var laterMetrics = Walk(courier, stops, matrix, settings, start + waiting.WaitMinutes, later);
            if (laterMetrics.Violations > metrics.Violations || laterMetrics.EndMinute > metrics.EndMinute + 0.01
                || laterMetrics.WaitMinutes > metrics.WaitMinutes - 0.01) break;
            start += waiting.WaitMinutes;
            (metrics, timings) = (laterMetrics, later);
        }
        return new PlannedRoute(courier, timings, metrics.Km, start, metrics.EndMinute, metrics.Violations);
    }

    public static RouteMetrics Measure(PlanningCourier courier, IReadOnlyList<PlanningStop> stops, TravelMatrix matrix, PlanningSettings settings) =>
        Walk(courier, stops, matrix, settings, ToMinutes(courier.ShiftStart), null);

    // Порушення рахуємо «з вагою» (хвилини, кг), щоб бачити, коли варіант робить наявне порушення ще гіршим.
    private static RouteMetrics Walk(PlanningCourier courier, IReadOnlyList<PlanningStop> stops, TravelMatrix matrix, PlanningSettings settings,
        double start, List<StopTiming>? timings)
    {
        if (stops.Count == 0) return new RouteMetrics(0, 0, 0, 0, start, 0);
        var reloads = TripSplitter.Reloads(courier, stops, matrix);
        double now = start, km = 0, drive = 0, service = 0, waiting = 0;
        var violations = 0;
        var previousIndex = matrix.StartIndex;
        PlanningStop? previous = null;

        for (var i = 0; i < stops.Count; i++)
        {
            var stop = stops[i];
            var reload = reloads != null && reloads[i];
            double legKm, legMinutes;
            if (reload)
            {
                legKm = matrix.Km[previousIndex, 0] + matrix.Km[0, stop.Index];
                legMinutes = (matrix.Minutes[previousIndex, 0] + matrix.Minutes[0, stop.Index]) * courier.TravelFactor;
                now += TripSplitter.ReloadMinutes;
                service += TripSplitter.ReloadMinutes;
            }
            else
            {
                legKm = matrix.Km[previousIndex, stop.Index];
                legMinutes = matrix.Minutes[previousIndex, stop.Index] * courier.TravelFactor;
            }
            km += legKm;
            drive += legMinutes;
            if (double.IsInfinity(legMinutes)) violations += UnreachableViolations;

            var continuesPrevious = previous?.AddressId == stop.AddressId && !reload;
            var needsLift = ServiceTimeRules.NeedsLift(stop, settings);
            var withLift = ServiceTimeRules.ServiceMinutes(stop, liftWorks: true, continuesPrevious);
            var (arrival, waitsForLight) = EarliestVisit(stop, now + legMinutes, withLift, needsLift, ToMinutes(courier.ShiftEnd));
            var wait = double.IsInfinity(arrival) ? 0 : arrival - (now + legMinutes);

            var liftWorks = !ServiceTimeRules.HasOutage(stop, arrival, arrival + withLift);
            var liftWithoutPower = needsLift && OutageRules.LiftBlocked(stop.Outages, arrival, arrival + withLift);
            var lateMinutes = stop.WindowTo is { } to ? arrival - ToMinutes(to) : 0;
            var serviceMinutes = ServiceTimeRules.ServiceMinutes(stop, liftWorks, continuesPrevious);

            if (lateMinutes > 0 && double.IsFinite(lateMinutes)) violations += (int)Math.Ceiling(lateMinutes);
            if (liftWithoutPower && !stop.IgnoreLightRule) violations += 10;
            if (stop.WeightKg > courier.CapacityKg || stop.Seats > courier.CapacitySeats)
                violations += 10 + (int)Math.Ceiling(Math.Max(0, stop.WeightKg - courier.CapacityKg));

            timings?.Add(new StopTiming(stop, arrival, serviceMinutes, wait, waitsForLight, legKm, reload,
                ServiceTimeRules.OrderServiceMinutes(stop, liftWorks, continuesPrevious), liftWorks,
                needsLift, liftWithoutPower, NoPowerWarning: !needsLift && !liftWorks, WindowViolated: lateMinutes > 0));

            waiting += wait;
            service += serviceMinutes;
            now = arrival + serviceMinutes;
            previousIndex = stop.Index;
            previous = stop;
        }

        km += matrix.Km[previousIndex, 0];
        var back = matrix.Minutes[previousIndex, 0] * courier.TravelFactor;
        drive += back;
        now += back;
        var overtime = now - ToMinutes(courier.ShiftEnd);
        if (overtime > 0) violations += double.IsInfinity(overtime) ? UnreachableViolations : (int)Math.Ceiling(overtime);
        return new RouteMetrics(km, drive, service, waiting, now, violations);
    }

    // Світла до кінця вікна немає — повертаємо час без очікування: правило порушиться, і алгоритм сюди не поставить.
    private static (double Arrival, bool WaitsForLight) EarliestVisit(PlanningStop stop, double arrival, double serviceMinutes, bool needsLift, double shiftEnd)
    {
        var from = stop.WindowFrom is { } windowFrom ? Math.Max(arrival, ToMinutes(windowFrom)) : arrival;
        if (!needsLift || stop.IgnoreLightRule || stop.Outages.Count == 0) return (from, false);

        var time = from;
        for (var moved = true; moved;)
        {
            moved = false;
            foreach (var outage in stop.Outages)
                if (outage.Overlaps(time, time + serviceMinutes + OutageRules.PowerMarginMinutes))
                {
                    time = ToMinutes(outage.To);
                    moved = true;
                }
        }
        var latest = stop.WindowTo is { } windowTo ? Math.Min(ToMinutes(windowTo), shiftEnd) : shiftEnd;
        return time <= latest ? (time, time > from) : (from, false);
    }

    public static double ToMinutes(TimeOnly time) => time.ToTimeSpan().TotalMinutes;

    public static string FormatMinute(double minute) =>
        double.IsInfinity(minute) ? "—" : TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(Math.Min(minute, 24 * 60 - 1))).ToString("HH:mm");
}
