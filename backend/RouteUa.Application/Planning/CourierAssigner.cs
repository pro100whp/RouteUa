namespace RouteUa.Application.Planning;

// Чому зупинку віддано саме цьому кур'єру (для пояснення).
// Cheapest — кур'єр, у якого приріст у дорозі був би найменшим (якщо зупинку віддано іншому заради рівномірності).
public record AssignmentDecision(PlanningStop Stop, PlanningCourier Courier, double ExtraMinutes, bool SameBank, int CandidateCount,
    double WorkloadMinutes, PlanningCourier? Cheapest, double CheapestExtraMinutes, double CheapestWorkloadMinutes);

public record AssignmentResult(List<CourierRoute> Routes, List<PlanningStop> Unplaced, List<AssignmentDecision> Decisions);

// Крок 2: жадібний розподіл зупинок між кур'єрами.
// Зупинки беремо за пріоритетом (спершу з вікнами і «потрібен ліфт»), кожну ставимо в найдешевше місце
// серед усіх маршрутів, де не порушується жодне жорстке правило (див. StopInsertion).
// Бонус: кур'єр уже працює на тому ж березі — менше переїздів через Дніпро.
// Штраф за навантаження: кур'єри їдуть паралельно, тому кожна хвилина вже запланованої роботи кур'єра
// трохи «дорожчає» — інакше все дісталося б одному (для порожнього кур'єра приріст — цілий рейс зі складу).
public static class CourierAssigner
{
    public const double SameBankBonus = 4;
    private const double WorkloadPenaltyPerMinute = 0.1;   // зайве прибере PlanOptimizer, якщо вибрано «менше км»

    public static AssignmentResult Assign(PlanningInput input, TravelMatrix matrix)
    {
        var routes = input.Couriers.Select(c => new CourierRoute(c)).ToList();
        var unplaced = new List<PlanningStop>();
        var decisions = new List<AssignmentDecision>();

        foreach (var stop in SortByPriority(input.Stops, input.Settings, matrix))
        {
            // Призначене вручну конкретному кур'єру — лише йому, навіть якщо щось порушується (так вирішив диспетчер).
            var forced = stop.ForcedCourierId != null;
            var options = routes.Select(r => StopInsertion.Best(r, stop, matrix, input.Settings, allowViolations: forced))
                .OfType<Insertion>().ToList();
            if (options.Count == 0)
            {
                unplaced.Add(stop);
                continue;
            }

            var best = options.MinBy(Score)!;
            var cheapest = options.MinBy(o => o.ExtraMinutes)!;
            if (cheapest.ExtraMinutes > best.ExtraMinutes - 1) cheapest = best;   // різниця менша за хвилину — не варта пояснень
            decisions.Add(new AssignmentDecision(stop, best.Route.Courier, best.ExtraMinutes, best.Route.WorksOnBank(stop.RiverBank), options.Count,
                best.Before.WorkMinutes, cheapest == best ? null : cheapest.Route.Courier, cheapest.ExtraMinutes, cheapest.Before.WorkMinutes));
            best.Route.Stops = best.NewStops;

            double Score(Insertion o) => o.ExtraCost + o.Before.WorkMinutes * WorkloadPenaltyPerMinute
                                         - (o.Route.WorksOnBank(stop.RiverBank) ? SameBankBonus : 0);
        }

        return new AssignmentResult(routes, unplaced, decisions);
    }

    // Спершу призначені диспетчером, потім повторні спроби невдалих доставок (клієнт уже чекав), далі зупинки
    // з обмеженнями (вікно, ліфт) — у них менше варіантів; серед них — з ранішим кінцем вікна.
    // Решта — від найдальшої від складу: далекі точки «задають» напрямок маршруту, близькі легко вставити потім.
    // Останній ключ — індекс: за однакових даних порядок завжди той самий.
    public static List<PlanningStop> SortByPriority(IEnumerable<PlanningStop> stops, PlanningSettings settings, TravelMatrix matrix) =>
        stops.OrderBy(s => s.ForcedCourierId != null ? 0 : 1)
            .ThenBy(s => s.IsRetry ? 0 : 1)
            .ThenBy(s => s.HasWindow || ServiceTimeRules.NeedsLift(s, settings) ? 0 : 1)
            .ThenBy(s => s.WindowTo ?? TimeOnly.MaxValue)
            .ThenByDescending(s => matrix.Minutes[0, s.Index])
            .ThenBy(s => s.Index)
            .ToList();
}
