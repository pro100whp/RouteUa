namespace RouteUa.Application.Planning;

// Крок 3: порядок зупинок у маршруті одного кур'єра.
// Спершу «найближчий сусід» (зі складу щоразу їдемо до найближчої ще не відвіданої точки),
// потім покращення 2-opt: розвертаємо відрізки маршруту, поки це скорочує загальний час у дорозі.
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

    // 2-opt: для кожної пари позицій (i, k) пробуємо розвернути відрізок i..k; залишаємо, якщо коротше.
    // Повторюємо, доки є покращення. Результат ніколи не гірший за вхід (перевіряє тест).
    // isAllowed — додаткова умова для варіанта (наприклад, «не порушує більше вікон клієнтів»).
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

    // Час у дорозі по колу: склад → зупинки по порядку → склад.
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

    // Порядок з урахуванням часу: вікна клієнтів, світло, місткість, кінець зміни.
    // Старт — кращий з двох варіантів (поточний або «найближчий сусід» + 2-opt), далі пробуємо переставити одну зупинку
    // або розвернути відрізок, доки є покращення. Порушень ніколи не стає більше, ніж було.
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
