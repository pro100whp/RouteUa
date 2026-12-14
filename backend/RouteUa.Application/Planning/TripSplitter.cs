namespace RouteUa.Application.Planning;

// Кілька рейсів: якщо вантаж маршруту більший за місткість транспорту (велосипед — 60 кг), кур'єр повертається
// на склад за новою партією. Порядок зупинок задає алгоритм або диспетчер, а тут вибираємо лише,
// ПЕРЕД якими зупинками заїхати на склад, щоб загальний крюк був найменшим.
// Динамічне програмування: best[j] — найдешевший спосіб розвезти перші j зупинок.
public static class TripSplitter
{
    public const double ReloadMinutes = 10;        // завантажити нову партію на складі
    private const double UnreachableMinutes = 1e6;

    // null — усе вміщується за один рейс (найчастіший випадок). Інакше: true — перед зупинкою i заїзд на склад.
    public static bool[]? Reloads(PlanningCourier courier, IReadOnlyList<PlanningStop> stops, TravelMatrix matrix)
    {
        var totalKg = 0m;
        var totalSeats = 0;
        foreach (var stop in stops)
        {
            totalKg += stop.WeightKg;
            totalSeats += stop.Seats;
        }
        if (totalKg <= courier.CapacityKg && totalSeats <= courier.CapacitySeats) return null;

        var n = stops.Count;
        var best = new double[n + 1];
        var tripStart = new int[n + 1];
        for (var end = 1; end <= n; end++)
        {
            best[end] = double.PositiveInfinity;
            var kg = 0m;
            var seats = 0;
            // Останній рейс — зупинки start..end-1. Одна завелика зупинка все одно їде окремим рейсом (це порушення видно в RouteTimeline).
            for (var start = end - 1; start >= 0; start--)
            {
                kg += stops[start].WeightKg;
                seats += stops[start].Seats;
                if (start < end - 1 && (kg > courier.CapacityKg || seats > courier.CapacitySeats)) break;
                var cost = best[start] + (start == 0 ? 0 : Detour(stops[start - 1].Index, stops[start].Index, matrix));
                if (cost < best[end])
                {
                    best[end] = cost;
                    tripStart[end] = start;
                }
            }
        }

        var reloads = new bool[n];
        for (var end = n; end > 0; end = tripStart[end])
            if (tripStart[end] > 0) reloads[tripStart[end]] = true;
        return reloads;
    }

    // Наскільки довше їхати через склад (точка 0), ніж напряму.
    private static double Detour(int from, int to, TravelMatrix matrix)
    {
        var minutes = matrix.Minutes[from, 0] + matrix.Minutes[0, to] - matrix.Minutes[from, to];
        return double.IsFinite(minutes) ? minutes + ReloadMinutes : UnreachableMinutes;
    }
}
