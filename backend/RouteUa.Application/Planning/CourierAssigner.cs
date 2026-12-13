namespace RouteUa.Application.Planning;

// Маршрут кур'єра під час побудови плану (список зупинок змінюється).
public class CourierRoute(PlanningCourier courier)
{
    public PlanningCourier Courier { get; } = courier;
    public List<PlanningStop> Stops { get; set; } = [];
    public decimal LoadKg => Stops.Sum(s => s.WeightKg);
    public int LoadSeats => Stops.Sum(s => s.Seats);

    // Чи вміститься ще одна зупинка в транспорт (за вагою і за місцями).
    public bool CanCarry(PlanningStop stop) =>
        LoadKg + stop.WeightKg <= Courier.CapacityKg && LoadSeats + stop.Seats <= Courier.CapacitySeats;

    public bool WorksOnBank(string bank) => Stops.Any(s => s.RiverBank == bank);
}

// Чому зупинку віддано саме цьому кур'єру (для пояснення).
// Cheapest — кур'єр, у якого приріст у дорозі був би найменшим (якщо зупинку віддано іншому заради рівномірності).
public record AssignmentDecision(PlanningStop Stop, PlanningCourier Courier, double ExtraMinutes, bool SameBank, int CandidateCount,
    double WorkloadMinutes, PlanningCourier? Cheapest, double CheapestExtraMinutes, double CheapestWorkloadMinutes);

public record AssignmentResult(List<CourierRoute> Routes, List<UnplacedStop> Unplaced, List<AssignmentDecision> Decisions);

// Крок 2: жадібний розподіл зупинок між кур'єрами.
// Зупинки беремо за пріоритетом (спершу з вікнами і «потрібен ліфт»), кожну віддаємо кур'єру,
// у якого вона додає найменше часу в дорозі, якщо вміщається в транспорт і зміну
// і жодна зупинка «потрібен ліфт» не потрапляє на час без світла (жорстке правило, див. OutageRules).
// Бонус: кур'єр уже працює на тому ж березі — менше переїздів через Дніпро.
// Штраф за навантаження: кур'єри їдуть паралельно, тому кожна хвилина вже запланованої роботи кур'єра
// трохи «дорожчає» — інакше все дісталося б одному (для порожнього кур'єра приріст — цілий рейс зі складу).
public static class CourierAssigner
{
    public const double SameBankBonusMinutes = 10;
    public const double WorkloadPenaltyPerMinute = 0.25;

    public static AssignmentResult Assign(PlanningInput input, TravelMatrix matrix)
    {
        var routes = input.Couriers.Select(c => new CourierRoute(c)).ToList();
        var unplaced = new List<UnplacedStop>();
        var decisions = new List<AssignmentDecision>();

        foreach (var stop in SortByPriority(input.Stops, input.Settings, matrix))
        {
            var options = routes.Where(r => r.CanCarry(stop))
                .Select(r => BestInsertion(r, stop, matrix, input.Settings))
                .OfType<InsertOption>()
                .ToList();

            if (options.Count == 0)
            {
                unplaced.Add(UnplacedReasons.Explain(stop, routes, matrix, input.Settings));
                continue;
            }

            var best = options.MinBy(o => o.Score)!;
            var cheapest = options.MinBy(o => o.ExtraMinutes)!;
            best.Route.Stops = best.NewStops;
            decisions.Add(new AssignmentDecision(stop, best.Route.Courier, best.ExtraMinutes, best.SameBank, options.Count,
                best.WorkloadMinutes, cheapest == best ? null : cheapest.Route.Courier, cheapest.ExtraMinutes, cheapest.WorkloadMinutes));
        }

        return new AssignmentResult(routes, unplaced, decisions);
    }

    // Спершу повторні спроби невдалих доставок (клієнт уже чекав), далі зупинки з обмеженнями (вікно, ліфт) —
    // у них менше варіантів; серед них — з ранішим кінцем вікна.
    // Решта — від найдальшої від складу: далекі точки «задають» напрямок маршруту, близькі легко вставити потім.
    public static List<PlanningStop> SortByPriority(IEnumerable<PlanningStop> stops, PlanningSettings settings, TravelMatrix matrix) =>
        stops.OrderBy(s => s.IsRetry ? 0 : 1)
            .ThenBy(s => s.HasWindow || ServiceTimeRules.NeedsLift(s, settings) ? 0 : 1)
            .ThenBy(s => s.WindowTo ?? TimeOnly.MaxValue)
            .ThenByDescending(s => matrix.Minutes[0, s.Index])
            .ToList();

    private record InsertOption(CourierRoute Route, List<PlanningStop> NewStops, double ExtraMinutes, bool SameBank, double WorkloadMinutes, double Score);

    // Найкраща позиція для зупинки в маршруті кур'єра або null, якщо не вміщається в зміну / ламає вікна інших.
    private static InsertOption? BestInsertion(CourierRoute route, PlanningStop stop, TravelMatrix matrix, PlanningSettings settings)
    {
        var current = RouteTimeline.Calculate(route.Courier, route.Stops, matrix, settings);
        var shiftEnd = RouteTimeline.ToMinutes(route.Courier.ShiftEnd);
        var sameBank = route.WorksOnBank(stop.RiverBank);
        InsertOption? best = null;

        for (var position = 0; position <= route.Stops.Count; position++)
        {
            var candidate = route.Stops.ToList();
            candidate.Insert(position, stop);
            var timeline = RouteTimeline.Calculate(route.Courier, candidate, matrix, settings);
            if (double.IsInfinity(timeline.EndMinute) || timeline.EndMinute > shiftEnd) continue;
            if (WindowViolations(timeline) > WindowViolations(current)) continue;
            // Жорстке правило світла: не можна ставити (чи зсувати) «потрібен ліфт» у час без світла.
            if (LiftViolations(timeline) > LiftViolations(current)) continue;

            var extra = RouteOrdering.TourMinutes(candidate, matrix) - RouteOrdering.TourMinutes(route.Stops, matrix);
            var score = extra - (sameBank ? SameBankBonusMinutes : 0) + current.WorkMinutes * WorkloadPenaltyPerMinute;
            if (best == null || score < best.Score) best = new InsertOption(route, candidate, extra, sameBank, current.WorkMinutes, score);
        }
        return best;
    }

    private static int WindowViolations(PlannedRoute route) => route.Stops.Count(s => s.WindowViolated);

    private static int LiftViolations(PlannedRoute route) => route.Stops.Count(s => s.LiftWithoutPower);
}
