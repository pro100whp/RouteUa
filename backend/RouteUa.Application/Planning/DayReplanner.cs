namespace RouteUa.Application.Planning;

// Кур'єр, який продовжує день: звідки (індекс точки в матриці) і з якого часу (Courier.ShiftStart = «зараз»).
public record ReplanCourier(PlanningCourier Courier, int StartIndex, string StartDescription);

// Недоставлена зупинка і кур'єр, у маршруті якого вона зараз.
public record ReplanStop(PlanningStop Stop, int CurrentCourierId);

// Вхід: доступні кур'єри, недоставлені зупинки, імена всіх кур'єрів плану (і тих, хто вибув — для пояснень).
public record ReplanInput(
    IReadOnlyList<ReplanCourier> Couriers,
    IReadOnlyList<ReplanStop> Stops,
    IReadOnlyDictionary<int, string> CourierNames,
    PlanningSettings Settings);

// Зупинку передано іншому кур'єру (Reason — чому: «Олег вибув сьогодні», «через міст Патона перекрито…»).
public record ReplanMove(PlanningStop Stop, int FromCourierId, int ToCourierId, string Reason);

public record ReplanResult(
    IReadOnlyList<PlannedRoute> Routes,          // нові маршрути доступних кур'єрів (лише недоставлені зупинки)
    IReadOnlyList<ReplanMove> Moves,
    IReadOnlyList<UnplacedStop> Unplaced,        // нікому не вдалося віддати — вирішує диспетчер
    IReadOnlyList<PlanExplanation> Explanations);

// Перепланування залишку дня (чиста функція — без БД).
// Виконані зупинки сюди взагалі не потрапляють, тож змінитися не можуть.
// 1) Кожен доступний кур'єр лишає собі свої недоставлені зупинки; порядок — заново (його стартова точка і час «зараз»,
//    нові дорожні події вже в матриці).
// 2) Зупинки, які кур'єр тепер не встигає (подія на мості, вікно клієнта, кінець зміни, ліфт без світла),
//    і зупинки кур'єрів, які вибули, — «осиротілі».
// 3) Осиротілі вставляємо туди, де вони не додають проблем (найменший приріст часу маршруту).
//    Не вийшло: своя зупинка лишається в кур'єра з попередженням, зупинка кур'єра, який вибув, — «не розміщено».
public static class DayReplanner
{
    public static ReplanResult Replan(ReplanInput input, TravelMatrix matrix)
    {
        var settings = input.Settings;
        var routes = input.Couriers.ToDictionary(c => c.Courier.CourierId, c => new CourierRoute(c.Courier));
        var matrices = input.Couriers.ToDictionary(c => c.Courier.CourierId, c => matrix.WithStart(c.StartIndex));
        var orphans = new List<(PlanningStop Stop, int From, string Reason)>();
        var explanations = new List<PlanExplanation>();

        foreach (var stop in input.Stops)
        {
            if (routes.TryGetValue(stop.CurrentCourierId, out var own)) own.Stops.Add(stop.Stop);
            else orphans.Add((stop.Stop, stop.CurrentCourierId, $"{Name(input, stop.CurrentCourierId)} вибув сьогодні"));
        }

        // Крок 1–2: новий порядок і зупинки, які кур'єр більше не встигає.
        foreach (var route in routes.Values)
        {
            var m = matrices[route.Courier.CourierId];
            route.Stops = RoutePlanner.ChooseOrder(route, m, settings);
            while (FirstProblem(route, m, settings) is { } problem)
            {
                route.Stops = route.Stops.Where(s => s != problem.Stop).ToList();
                orphans.Add((problem.Stop, route.Courier.CourierId, problem.Reason));
            }
        }

        // Крок 3: осиротілі — спершу повторні спроби і зупинки з вікнами (як у звичайному плануванні).
        var moves = new List<ReplanMove>();
        var unplaced = new List<UnplacedStop>();
        var priority = CourierAssigner.SortByPriority(orphans.Select(o => o.Stop), settings, matrix);
        foreach (var orphan in orphans.OrderBy(o => priority.IndexOf(o.Stop)))
        {
            var best = BestInsertion(routes.Values, matrices, orphan.Stop, settings, preferredCourierId: orphan.From);
            if (best != null)
            {
                best.Value.Route.Stops = best.Value.Stops;
                var to = best.Value.Route.Courier.CourierId;
                if (to != orphan.From)
                {
                    moves.Add(new ReplanMove(orphan.Stop, orphan.From, to, orphan.Reason));
                    explanations.Add(new PlanExplanation(ExplanationKinds.Replan,
                        $"{orphan.Stop.OrderNumbers}: передано від {Name(input, orphan.From)} до {Name(input, to)} — {orphan.Reason}.",
                        orphan.Stop.First.OrderId));
                }
                continue;
            }

            if (routes.TryGetValue(orphan.From, out var own))
            {
                // Інші теж не встигають — лишаємо у свого кур'єра в найдешевшому місці, з попередженням.
                var m = matrices[orphan.From];
                var (position, _) = RouteOrdering.CheapestInsertion(own.Stops, orphan.Stop, m);
                own.Stops.Insert(position, orphan.Stop);
                explanations.Add(new PlanExplanation(ExplanationKinds.Replan,
                    $"{orphan.Stop.OrderNumbers}: лишається в маршруті {Name(input, orphan.From)}, хоча {orphan.Reason} — інші кур'єри теж не встигають.",
                    orphan.Stop.First.OrderId));
            }
            else
            {
                var reason = $"{orphan.Reason}, а інші кур'єри не встигають або не мають місця";
                unplaced.Add(new UnplacedStop(orphan.Stop, reason, ExplanationKinds.Replan));
                explanations.Add(new PlanExplanation(ExplanationKinds.Replan,
                    $"{orphan.Stop.OrderNumbers}: не розміщено — {reason}. Потребує рішення диспетчера.", orphan.Stop.First.OrderId));
            }
        }

        var planned = routes.Values
            .Select(r => RouteTimeline.Calculate(r.Courier, r.Stops, matrices[r.Courier.CourierId], settings))
            .ToList();
        return new ReplanResult(planned, moves, unplaced, explanations);
    }

    private record Problem(PlanningStop Stop, string Reason);

    // Перша зупинка маршруту, яку кур'єр не встигає (або остання, якщо не встигає повернутися до кінця зміни).
    private static Problem? FirstProblem(CourierRoute route, TravelMatrix m, PlanningSettings settings)
    {
        if (route.Stops.Count == 0) return null;
        var timeline = RouteTimeline.Calculate(route.Courier, route.Stops, m, settings);
        var name = route.Courier.CourierName;
        for (var i = 0; i < timeline.Stops.Count; i++)
        {
            var timing = timeline.Stops[i];
            var previous = i == 0 ? 0 : timeline.Stops[i - 1].Stop.Index;
            var note = m.Notes[previous, timing.Stop.Index];
            if (double.IsInfinity(timing.ArrivalMinute))
                return new Problem(timing.Stop, $"{name}: немає проїзду ({note ?? "дорогу перекрито"})");
            if (timing.WindowViolated)
                return new Problem(timing.Stop, note != null
                    ? $"через {note} {name} не встигав у вікно клієнта ({Window(timing.Stop)})"
                    : $"{name} не встигав у вікно клієнта ({Window(timing.Stop)})");
            if (timing.LiftWithoutPower)
                return new Problem(timing.Stop, $"{name}: прибуття припадало на час без світла, а потрібен ліфт");
        }
        if (timeline.EndMinute > RouteTimeline.ToMinutes(route.Courier.ShiftEnd))
        {
            var last = timeline.Stops[^1];
            var previous = timeline.Stops.Count > 1 ? timeline.Stops[^2].Stop.Index : 0;
            var note = m.Notes[previous, last.Stop.Index];
            return new Problem(last.Stop, (note != null ? $"через {note} " : "")
                                          + $"{name} не встигав до кінця зміни ({route.Courier.ShiftEnd:HH\\:mm})");
        }
        return null;
    }

    // Найкраще місце серед усіх кур'єрів: вміщується в транспорт, не додає проблем, найменший приріст часу маршруту.
    // Свій кур'єр має невелику перевагу — щоб без потреби не перекидати зупинки.
    private static (CourierRoute Route, List<PlanningStop> Stops)? BestInsertion(IEnumerable<CourierRoute> routes,
        Dictionary<int, TravelMatrix> matrices, PlanningStop stop, PlanningSettings settings, int preferredCourierId)
    {
        const double ownCourierBonusMinutes = 5;
        (CourierRoute Route, List<PlanningStop> Stops, double Score)? best = null;
        foreach (var route in routes.Where(r => r.CanCarry(stop)))
        {
            var m = matrices[route.Courier.CourierId];
            var current = RouteTimeline.Calculate(route.Courier, route.Stops, m, settings);
            var problems = RouteTimeline.CountProblems(current);
            for (var position = 0; position <= route.Stops.Count; position++)
            {
                var candidate = route.Stops.ToList();
                candidate.Insert(position, stop);
                var timeline = RouteTimeline.Calculate(route.Courier, candidate, m, settings);
                if (double.IsInfinity(timeline.EndMinute) || RouteTimeline.CountProblems(timeline) > problems) continue;
                var score = timeline.EndMinute - current.EndMinute
                            - (route.Courier.CourierId == preferredCourierId ? ownCourierBonusMinutes : 0);
                if (best == null || score < best.Value.Score) best = (route, candidate, score);
            }
        }
        return best == null ? null : (best.Value.Route, best.Value.Stops);
    }

    private static string Name(ReplanInput input, int courierId) => input.CourierNames.GetValueOrDefault(courierId) ?? $"кур'єр №{courierId}";

    private static string Window(PlanningStop stop) => $"{stop.WindowFrom?.ToString("HH:mm") ?? "…"}–{stop.WindowTo?.ToString("HH:mm") ?? "…"}";
}
