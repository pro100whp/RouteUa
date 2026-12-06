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
        var current = 0;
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
        var previous = 0;
        foreach (var stop in stops)
        {
            total += matrix.Minutes[previous, stop.Index];
            previous = stop.Index;
        }
        return total + matrix.Minutes[previous, 0];
    }

    // Найдешевше місце, куди вставити нову зупинку: (позиція, приріст часу в дорозі).
    public static (int Position, double ExtraMinutes) CheapestInsertion(IReadOnlyList<PlanningStop> stops, PlanningStop stop, TravelMatrix matrix)
    {
        var best = (Position: 0, ExtraMinutes: double.PositiveInfinity);
        for (var position = 0; position <= stops.Count; position++)
        {
            var before = position == 0 ? 0 : stops[position - 1].Index;
            var after = position == stops.Count ? 0 : stops[position].Index;
            var direct = matrix.IsReachable(before, after) ? matrix.Minutes[before, after] : 0;
            var extra = matrix.Minutes[before, stop.Index] + matrix.Minutes[stop.Index, after] - direct;
            if (extra < best.ExtraMinutes) best = (position, extra);
        }
        return best;
    }

    private static List<PlanningStop> Reverse(List<PlanningStop> stops, int from, int to)
    {
        var result = stops.ToList();
        result.Reverse(from, to - from + 1);
        return result;
    }
}
