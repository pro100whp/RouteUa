namespace RouteUa.Application.Planning;

// Перенесення зупинки між кур'єрами заради рівномірності (для пояснення): ціна в км і розкид завантаження до/після.
public record BalanceMove(PlanningStop Stop, PlanningCourier FromCourier, PlanningCourier ToCourier, double ExtraKm, double SpreadBefore, double SpreadAfter);

// Підсумок вирівнювання: план «мінімум км» (до) і кінцевий план (після). Spread — розкид завантаження, % зміни.
public record BalanceSummary(double SpreadBefore, double SpreadAfter, double KmBefore, double KmAfter, List<BalanceMove> Moves);

// Локальний пошук між маршрутами. На кожному кроці пробуємо всі ходи:
//   Relocate — перенести одну зупинку до іншого кур'єра (в будь-яке місце його маршруту);
//   Swap     — обміняти дві зупинки двох кур'єрів;
//   2-opt*   — обміняти «хвости» двох маршрутів;
// беремо той, що найбільше зменшує ціну плану (PlanCost), потім упорядковуємо змінені маршрути (2-opt усередині).
// Ходи, які додають порушення жорстких правил, відкидаються. Коли покращень немає — «струшування»:
// прибираємо кілька зупинок і розставляємо заново найкращим чином; вийшло гірше — повертаємо як було.
// Усе детерміноване: однакові дані → однаковий план. Випадкові числа — з фіксованим зерном, а час роботи
// обмежено КІЛЬКІСТЮ перевірених варіантів (до ~2 с), а не годинником: інакше на повільнішому ПК план був би іншим.
public class PlanOptimizer
{
    private const int MaxEvaluations = 400_000;
    private const int ShakeRounds = 150;
    private const double MinGain = 0.01;

    private readonly TravelMatrix _matrix;
    private readonly PlanningSettings _settings;
    private readonly double _lambda;
    private readonly List<CourierRoute> _routes;
    private readonly bool[] _counted;        // чи враховувати кур'єра в рівномірності (є хоч одна зупинка, яку він міг би взяти)
    private RouteMetrics[] _metrics;
    private int _evaluations;

    public List<BalanceMove> Moves { get; } = [];

    public PlanOptimizer(List<CourierRoute> routes, IReadOnlyList<PlanningStop> allStops, TravelMatrix matrix, PlanningSettings settings, double lambda)
    {
        _routes = routes;
        _matrix = matrix;
        _settings = settings;
        _lambda = lambda;
        _metrics = routes.Select(r => Measure(r, r.Stops)).ToArray();
        _counted = routes.Select(r => r.Stops.Count > 0 || CanServeAny(r.Courier, allStops, matrix, settings)).ToArray();
    }

    // Чи є серед замовлень дня хоч одне, яке кур'єр міг би доставити (інакше він не псує показник рівномірності).
    public static bool CanServeAny(PlanningCourier courier, IEnumerable<PlanningStop> stops, TravelMatrix matrix, PlanningSettings settings)
    {
        var empty = new CourierRoute(courier);
        return stops.Any(s => empty.CanCarry(s) && RouteTimeline.Measure(courier, [s], matrix, settings).Violations == 0);
    }

    public double Km => _metrics.Sum(m => m.Km);
    public double Spread => PlanCost.Spread(Utilizations(_metrics));

    public void Run()
    {
        ImproveUntilStuck();
        var random = new Random(12);
        for (var round = 0; round < ShakeRounds && _evaluations < MaxEvaluations; round++) Shake(random);
    }

    private record Move(int A, int B, List<PlanningStop> StopsA, List<PlanningStop> StopsB, RouteMetrics MetricsA, RouteMetrics MetricsB, double Cost);

    private void ImproveUntilStuck()
    {
        while (_evaluations < MaxEvaluations && FindBestMove() is { } move)
        {
            var before = Snapshot();
            SetRoute(move.A, move.StopsA, move.MetricsA);
            SetRoute(move.B, move.StopsB, move.MetricsB);
            PolishOrder(move.A);
            PolishOrder(move.B);
            LogMoves(before);
        }
    }

    private Move? FindBestMove()
    {
        Move? best = null;
        var current = Cost();
        for (var a = 0; a < _routes.Count; a++)
        for (var b = 0; b < _routes.Count; b++)
        {
            if (a == b) continue;
            var (stopsA, stopsB) = (_routes[a].Stops, _routes[b].Stops);

            // Relocate: зупинка i з A — у кожне місце B.
            for (var i = 0; i < stopsA.Count; i++)
            {
                if (!_routes[b].CanCarry(stopsA[i])) continue;
                var without = Without(stopsA, i);
                var metricsA = Measure(_routes[a], without);
                for (var position = 0; position <= stopsB.Count; position++)
                    Consider(a, b, without, metricsA, With(stopsB, position, stopsA[i]));
            }
            if (a > b) continue;   // обміни симетричні

            // Swap: зупинка i з A ↔ зупинка j з B.
            for (var i = 0; i < stopsA.Count; i++)
            for (var j = 0; j < stopsB.Count; j++)
            {
                if (!_routes[b].CanCarry(stopsA[i]) || !_routes[a].CanCarry(stopsB[j])) continue;
                Consider(a, b, Replace(stopsA, i, stopsB[j]), null, Replace(stopsB, j, stopsA[i]));
            }

            // 2-opt*: A[0..i) + B[j..) і B[0..j) + A[i..).
            for (var i = 0; i <= stopsA.Count; i++)
            for (var j = 0; j <= stopsB.Count; j++)
            {
                if (i == stopsA.Count && j == stopsB.Count) continue;
                if (!stopsA.Skip(i).All(_routes[b].CanCarry) || !stopsB.Skip(j).All(_routes[a].CanCarry)) continue;
                Consider(a, b, [.. stopsA.Take(i), .. stopsB.Skip(j)], null, [.. stopsB.Take(j), .. stopsA.Skip(i)]);
            }
        }
        return best;

        void Consider(int a, int b, List<PlanningStop> newA, RouteMetrics? knownA, List<PlanningStop> newB)
        {
            var metricsA = knownA ?? Measure(_routes[a], newA);
            var metricsB = Measure(_routes[b], newB);
            if (metricsA.Violations + metricsB.Violations > _metrics[a].Violations + _metrics[b].Violations) return;
            var cost = CostWith(a, metricsA, b, metricsB);
            if (cost < (best?.Cost ?? current) - MinGain) best = new Move(a, b, newA, newB, metricsA, metricsB, cost);
        }
    }

    // «Струшування»: прибрати 2–5 зупинок (випадкову і найближчі до неї) і поставити кожну туди, де план найдешевший.
    private void Shake(Random random)
    {
        var all = _routes.SelectMany(r => r.Stops).ToList();
        if (all.Count < 3) return;
        var seed = all[random.Next(all.Count)];
        var removed = all.OrderBy(s => _matrix.Minutes[seed.Index, s.Index]).ThenBy(s => s.First.OrderId).Take(random.Next(2, 6)).ToList();

        var before = Snapshot();
        var (oldCost, oldViolations, oldMoves) = (Cost(), _metrics.Sum(m => m.Violations), Moves.Count);
        for (var r = 0; r < _routes.Count; r++)
            if (_routes[r].Stops.Any(removed.Contains))
            {
                var rest = _routes[r].Stops.Where(s => !removed.Contains(s)).ToList();
                SetRoute(r, rest, Measure(_routes[r], rest));
            }

        var placed = removed.OrderBy(_ => random.Next()).ToList().All(InsertCheapest);
        if (placed) ImproveUntilStuck();
        Moves.RemoveRange(oldMoves, Moves.Count - oldMoves);   // проміжні ходи не цікаві — запишемо різницю загалом

        if (placed && _metrics.Sum(m => m.Violations) <= oldViolations && Cost() < oldCost - MinGain)
        {
            LogMoves(before);
            return;
        }
        for (var r = 0; r < _routes.Count; r++) SetRoute(r, before.Stops[r], before.Metrics[r]);
    }

    private bool InsertCheapest(PlanningStop stop)
    {
        (int Route, List<PlanningStop> Stops, RouteMetrics Metrics, double Cost)? best = null;
        for (var r = 0; r < _routes.Count; r++)
        {
            if (!_routes[r].CanCarry(stop)) continue;
            for (var position = 0; position <= _routes[r].Stops.Count; position++)
            {
                var candidate = With(_routes[r].Stops, position, stop);
                var metrics = Measure(_routes[r], candidate);
                if (metrics.Violations > _metrics[r].Violations) continue;
                var cost = CostWith(r, metrics, r, metrics);
                if (best == null || cost < best.Value.Cost) best = (r, candidate, metrics, cost);
            }
        }
        if (best == null) return false;
        SetRoute(best.Value.Route, best.Value.Stops, best.Value.Metrics);
        return true;
    }

    // 2-opt усередині маршруту — лише якщо весь план від цього не дорожчає.
    private void PolishOrder(int route)
    {
        var improved = RouteOrdering.Improve(_routes[route].Courier, _routes[route].Stops, _matrix, _settings);
        var metrics = Measure(_routes[route], improved);
        if (metrics.Violations <= _metrics[route].Violations && CostWith(route, metrics, route, metrics) < Cost()) SetRoute(route, improved, metrics);
    }

    private record State(List<List<PlanningStop>> Stops, RouteMetrics[] Metrics);

    private State Snapshot() => new(_routes.Select(r => r.Stops).ToList(), _metrics.ToArray());

    // Які зупинки змінили кур'єра порівняно зі станом before — для пояснень.
    private void LogMoves(State before)
    {
        var kmBefore = before.Metrics.Sum(m => m.Km);
        var spreadBefore = PlanCost.Spread(Utilizations(before.Metrics));
        for (var to = 0; to < _routes.Count; to++)
            foreach (var stop in _routes[to].Stops)
            {
                var from = before.Stops.FindIndex(s => s.Contains(stop));
                if (from >= 0 && from != to)
                    Moves.Add(new BalanceMove(stop, _routes[from].Courier, _routes[to].Courier, Km - kmBefore, spreadBefore, Spread));
            }
    }

    private RouteMetrics Measure(CourierRoute route, List<PlanningStop> stops)
    {
        _evaluations++;
        return RouteTimeline.Measure(route.Courier, stops, _matrix, _settings);
    }

    private void SetRoute(int index, List<PlanningStop> stops, RouteMetrics metrics)
    {
        _routes[index].Stops = stops;
        _metrics[index] = metrics;
    }

    private double Cost()
    {
        var total = 0.0;
        foreach (var metrics in _metrics) total += PlanCost.Route(metrics);
        return _lambda > 0 ? total + _lambda * PlanCost.Unevenness(Utilizations(_metrics)) : total;
    }

    // Ціна плану, якби маршрути a і b стали такими.
    private double CostWith(int a, RouteMetrics metricsA, int b, RouteMetrics metricsB)
    {
        var (oldA, oldB) = (_metrics[a], _metrics[b]);
        _metrics[a] = metricsA;
        _metrics[b] = metricsB;
        var cost = Cost();
        _metrics[a] = oldA;
        _metrics[b] = oldB;
        return cost;
    }

    private List<double> Utilizations(RouteMetrics[] metrics)
    {
        var result = new List<double>(metrics.Length);
        for (var i = 0; i < metrics.Length; i++)
            if (_counted[i]) result.Add(metrics[i].WorkMinutes / Math.Max(1, _routes[i].Courier.ShiftMinutes));
        return result;
    }

    private static List<PlanningStop> Without(List<PlanningStop> stops, int index)
    {
        var result = stops.ToList();
        result.RemoveAt(index);
        return result;
    }

    private static List<PlanningStop> With(List<PlanningStop> stops, int position, PlanningStop stop)
    {
        var result = new List<PlanningStop>(stops.Count + 1);
        result.AddRange(stops);
        result.Insert(position, stop);
        return result;
    }

    private static List<PlanningStop> Replace(List<PlanningStop> stops, int index, PlanningStop stop)
    {
        var result = stops.ToList();
        result[index] = stop;
        return result;
    }
}
