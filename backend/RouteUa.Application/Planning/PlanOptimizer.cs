namespace RouteUa.Application.Planning;

// Перенесення зупинки між кур'єрами заради рівномірності (для пояснення): скільки км це додало і яким був би розкид
// завантаження (SpreadBefore), якби зупинку повернути попередньому кур'єру.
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
    private const int FreshStarts = 10;
    private const double MinGain = 0.01;

    private readonly TravelMatrix _matrix;
    private readonly PlanningSettings _settings;
    private readonly double _lambda;
    private readonly List<CourierRoute> _routes;
    private readonly bool[] _counted;        // чи враховувати кур'єра в рівномірності (є хоч одна зупинка, яку він міг би взяти)
    private RouteMetrics[] _metrics;
    private int _evaluations;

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
        if (_lambda > 0) TryFreshStarts(random);
        for (var round = 0; round < ShakeRounds && _evaluations < MaxEvaluations; round++) Shake(random);
    }

    // План «мінімум км» часто тримає всю роботу в одного кур'єра, і окремими ходами звідти до рівномірного не дійти:
    // перша передана зупинка лише додає км, бо решта все одно простоює. Тому ще кілька разів розкладаємо день з нуля:
    // спершу кожному кур'єру — по одній зупинці якнайдалі одна від одної, решту — туди, де весь план з урахуванням
    // рівномірності найдешевший. Лишаємо найдешевший із планів.
    private void TryFreshStarts(Random random)
    {
        var stops = _routes.SelectMany(r => r.Stops).ToList();
        if (stops.Count < 2) return;
        var violations = _metrics.Sum(m => m.Violations);
        for (var start = 0; start < FreshStarts; start++)
        {
            var (before, oldCost) = (Snapshot(), Cost());
            for (var r = 0; r < _routes.Count; r++) SetRoute(r, [], Measure(_routes[r], []));
            var seeds = SeedRoutes(stops, random);
            var placed = stops.Except(seeds).OrderBy(_ => random.Next()).ToList().All(InsertCheapest);
            if (placed) ImproveUntilStuck();
            if (!placed || _metrics.Sum(m => m.Violations) > violations || Cost() >= oldCost - MinGain) Restore(before);
        }
    }

    // Перша зупинка для кожного кур'єра: найдальша від уже розданих (перша — випадкова), яку він може взяти без порушень.
    private List<PlanningStop> SeedRoutes(List<PlanningStop> stops, Random random)
    {
        var seeds = new List<PlanningStop>();
        var first = stops[random.Next(stops.Count)];
        for (var r = 0; r < _routes.Count; r++)
        {
            if (!_counted[r]) continue;
            var seed = stops.Except(seeds)
                .Where(s => _routes[r].CanCarry(s) && Measure(_routes[r], [s]).Violations == 0)
                .OrderByDescending(s => seeds.Count == 0 ? (s == first ? 1 : 0) : seeds.Min(x => _matrix.Minutes[x.Index, s.Index]))
                .FirstOrDefault();
            if (seed == null) continue;
            SetRoute(r, [seed], Measure(_routes[r], [seed]));
            seeds.Add(seed);
        }
        return seeds;
    }

    private record Move(int A, int B, List<PlanningStop> StopsA, List<PlanningStop> StopsB, RouteMetrics MetricsA, RouteMetrics MetricsB, double Cost);

    private void ImproveUntilStuck()
    {
        while (_evaluations < MaxEvaluations && FindBestMove() is { } move)
        {
            SetRoute(move.A, move.StopsA, move.MetricsA);
            SetRoute(move.B, move.StopsB, move.MetricsB);
            PolishOrder(move.A);
            PolishOrder(move.B);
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
        var (oldCost, oldViolations) = (Cost(), _metrics.Sum(m => m.Violations));
        for (var r = 0; r < _routes.Count; r++)
            if (_routes[r].Stops.Any(removed.Contains))
            {
                var rest = _routes[r].Stops.Where(s => !removed.Contains(s)).ToList();
                SetRoute(r, rest, Measure(_routes[r], rest));
            }

        var placed = removed.OrderBy(_ => random.Next()).ToList().All(InsertCheapest);
        if (placed) ImproveUntilStuck();
        if (placed && _metrics.Sum(m => m.Violations) <= oldViolations && Cost() < oldCost - MinGain) return;
        Restore(before);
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

    private void Restore(State state)
    {
        for (var r = 0; r < _routes.Count; r++) SetRoute(r, state.Stops[r], state.Metrics[r]);
    }

    // Які зупинки змінили кур'єра порівняно з планом before і що дало кожне перенесення:
    // порівнюємо з тим самим планом, де ця зупинка повернулась до попереднього кур'єра (у найкраще місце).
    public List<BalanceMove> MovesSince(Dictionary<PlanningStop, PlanningCourier> before)
    {
        var moves = new List<BalanceMove>();
        for (var to = 0; to < _routes.Count; to++)
            foreach (var stop in _routes[to].Stops)
            {
                if (!before.TryGetValue(stop, out var first) || first == _routes[to].Courier) continue;
                var from = _routes.FindIndex(r => r.Courier == first);
                if (StopInsertion.Best(_routes[from], stop, _matrix, _settings, allowViolations: true) is not { } back) continue;
                var metrics = _metrics.ToArray();
                metrics[to] = Measure(_routes[to], _routes[to].Stops.Where(s => s != stop).ToList());
                metrics[from] = back.After;
                moves.Add(new BalanceMove(stop, first, _routes[to].Courier, Km - metrics.Sum(m => m.Km), PlanCost.Spread(Utilizations(metrics)), Spread));
            }
        return moves;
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
