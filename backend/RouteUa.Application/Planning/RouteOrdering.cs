namespace RouteUa.Application.Planning;

public static class RouteOrdering
{
    public static List<PlanningStop> NearestNeighbour(IReadOnlyList<PlanningStop> stops, TravelMatrix matrix)
    {
        var left = stops.ToList();
        var result = new List<PlanningStop>();
        var current = matrix.StartIndex;
        while (left.Count > 0)
        {
            var next = left.MinBy(s => matrix.Minutes[current, s.Index])!;
            result.Add(next);
            left.Remove(next);
            current = next.Index;
        }
        return result;
    }

    public static List<PlanningStop> TwoOpt(IReadOnlyList<PlanningStop> stops, TravelMatrix matrix, Func<List<PlanningStop>, bool>? isAllowed = null)
    {
        var best = stops.ToList();
        var bestMinutes = TourMinutes(best, matrix);
        var improved = true;
        while (improved)
        {
            improved = false;
            for (var i = 0; i < best.Count - 1; i++)
            for (var k = i + 1; k < best.Count; k++)
            {
                var candidate = Reverse(best, i, k);
                var minutes = TourMinutes(candidate, matrix);
                if (minutes < bestMinutes - 0.01 && (isAllowed == null || isAllowed(candidate)))
                {
                    best = candidate;
                    bestMinutes = minutes;
                    improved = true;
                }
            }
        }
        return best;
    }

    public static double TourMinutes(IReadOnlyList<PlanningStop> stops, TravelMatrix matrix)
    {
        var total = 0.0;
        var previous = matrix.StartIndex;
        foreach (var stop in stops)
        {
            total += matrix.Minutes[previous, stop.Index];
            previous = stop.Index;
        }
        return total + matrix.Minutes[previous, 0];
    }

    public static List<PlanningStop> Improve(PlanningCourier courier, IReadOnlyList<PlanningStop> stops, TravelMatrix matrix, PlanningSettings settings)
    {
        var best = stops.ToList();
        if (best.Count < 2) return best;
        var bestMetrics = RouteTimeline.Measure(courier, best, matrix, settings);

        bool TryTake(List<PlanningStop> candidate)
        {
            var metrics = RouteTimeline.Measure(courier, candidate, matrix, settings);
            var better = metrics.Violations < bestMetrics.Violations
                         || (metrics.Violations == bestMetrics.Violations && PlanCost.Route(metrics) < PlanCost.Route(bestMetrics) - 1e-6);
            if (better) (best, bestMetrics) = (candidate, metrics);
            return better;
        }

        TryTake(TwoOpt(NearestNeighbour(stops, matrix), matrix));
        for (var improved = true; improved;)
        {
            improved = false;
            for (var i = 0; i < best.Count; i++)
            for (var k = 0; k < best.Count; k++)
            {
                if (i < k) improved |= TryTake(Reverse(best, i, k));
                if (i != k) improved |= TryTake(Move(best, i, k));
            }
        }
        return best;
    }

    private static List<PlanningStop> Move(List<PlanningStop> stops, int from, int to)
    {
        var result = stops.ToList();
        var stop = result[from];
        result.RemoveAt(from);
        result.Insert(to, stop);
        return result;
    }

    private static List<PlanningStop> Reverse(List<PlanningStop> stops, int from, int to)
    {
        var result = stops.ToList();
        result.Reverse(from, to - from + 1);
        return result;
    }
}
