namespace RouteUa.Application.Planning;

public record AssignmentDecision(PlanningStop Stop, PlanningCourier Courier, double ExtraMinutes, bool SameBank, int CandidateCount,
    double WorkloadMinutes, PlanningCourier? Cheapest, double CheapestExtraMinutes, double CheapestWorkloadMinutes);

public record AssignmentResult(List<CourierRoute> Routes, List<PlanningStop> Unplaced, List<AssignmentDecision> Decisions);

// Штраф за навантаження: кур'єри їдуть паралельно, тож хвилина запланованої роботи «дорожчає» — інакше все дісталося б одному.
public static class CourierAssigner
{
    public const double SameBankBonus = 4;
    private const double WorkloadPenaltyPerMinute = 0.1;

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
            if (cheapest.ExtraMinutes > best.ExtraMinutes - 1) cheapest = best;
            decisions.Add(new AssignmentDecision(stop, best.Route.Courier, best.ExtraMinutes, best.Route.WorksOnBank(stop.RiverBank), options.Count,
                best.Before.WorkMinutes, cheapest == best ? null : cheapest.Route.Courier, cheapest.ExtraMinutes, cheapest.Before.WorkMinutes));
            best.Route.Stops = best.NewStops;

            double Score(Insertion o) => o.ExtraCost + o.Before.WorkMinutes * WorkloadPenaltyPerMinute
                                         - (o.Route.WorksOnBank(stop.RiverBank) ? SameBankBonus : 0);
        }

        return new AssignmentResult(routes, unplaced, decisions);
    }

    // Спершу ручні, повторні спроби й зупинки з обмеженнями (менше варіантів); решта — від найдальшої: далекі точки задають напрямок.
    public static List<PlanningStop> SortByPriority(IEnumerable<PlanningStop> stops, PlanningSettings settings, TravelMatrix matrix) =>
        stops.OrderBy(s => s.ForcedCourierId != null ? 0 : 1)
            .ThenBy(s => s.IsRetry ? 0 : 1)
            .ThenBy(s => s.HasWindow || ServiceTimeRules.NeedsLift(s, settings) ? 0 : 1)
            .ThenBy(s => s.WindowTo ?? TimeOnly.MaxValue)
            .ThenByDescending(s => matrix.Minutes[0, s.Index])
            .ThenBy(s => s.Index)
            .ToList();
}
