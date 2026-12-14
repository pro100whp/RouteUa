namespace RouteUa.Application.Planning;

// Усе, з чого складаються пояснення плану.
public record ExplainContext(
    IReadOnlyList<PlannedRoute> Routes,
    IReadOnlyList<AssignmentDecision> Decisions,
    IReadOnlyList<UnplacedStop> Unplaced,
    TravelMatrix Matrix,
    IReadOnlyList<BridgeStatus> Bridges,
    PlanMetrics Metrics,
    PlanningSettings Settings,
    BalanceSummary? Balance);   // null — режим «Економія», балансування не виконувалось

// Крок 5: пояснення рішень алгоритму («чому так») за шаблонами.
// Пояснення до зупинки має OrderId (перше замовлення зупинки), до плану загалом — OrderId = null.
public static class PlanExplainer
{
    public static List<PlanExplanation> Explain(ExplainContext context)
    {
        var result = new List<PlanExplanation>();
        result.AddRange(Summary(context));
        result.AddRange(BridgeEvents(context.Bridges));
        foreach (var route in context.Routes)
        {
            result.AddRange(Assignments(route, context));
            result.AddRange(BalanceMoves(route, context));
            result.AddRange(Crossings(route, context.Matrix));
            foreach (var timing in route.Stops)
            {
                if (Outage(timing) is { } outage) result.Add(outage);
                if (Window(timing) is { } window) result.Add(window);
                if (timing.ReloadBefore)
                    result.Add(new PlanExplanation(ExplanationKinds.Capacity,
                        $"{route.Courier.CourierName}: перед {Label(timing.Stop)} повертається на склад за новою партією — усе за один рейс не вміщується " +
                        $"(«{route.Courier.VehicleName}» — до {route.Courier.CapacityKg:0.#} кг / {route.Courier.CapacitySeats} місць).", timing.Stop.First.OrderId));
            }
        }
        foreach (var unplaced in context.Unplaced)
        {
            var orderId = unplaced.Stop.First.OrderId;
            result.Add(new PlanExplanation(unplaced.Kind, unplaced.Kind == ExplanationKinds.Outage
                ? $"{Label(unplaced.Stop)} не розміщено: {unplaced.Reason}."
                : $"{Label(unplaced.Stop)} запропоновано на завтра: {unplaced.Reason}.", orderId));
            result.AddRange((unplaced.Checks ?? []).Select(check => new PlanExplanation(ExplanationKinds.CourierCheck, $"{check}.", orderId)));
        }
        return result;
    }

    private static IEnumerable<PlanExplanation> Summary(ExplainContext context)
    {
        var m = context.Metrics;
        var saved = m.NaiveKm > 0 ? (m.NaiveKm - m.OptimizedKm) / m.NaiveKm * 100 : 0;
        yield return new PlanExplanation(ExplanationKinds.Summary,
            $"Оптимізований план: {m.OptimizedKm:0.#} км і {FormatDuration(m.OptimizedMinutes)} проти {m.NaiveKm:0.#} км і " +
            $"{FormatDuration(m.NaiveMinutes)} у наївному (за порядком надходження, порівну між кур'єрами) — економія {saved:0}% км.");
        if (!context.Matrix.IsRoadData)
            yield return new PlanExplanation(ExplanationKinds.Summary,
                "Сервіс маршрутів OSRM недоступний — відстані оцінено по прямій ×1,3 при середній швидкості 25 км/год.");
        yield return BalanceSummaryText(context);
    }

    private static IEnumerable<PlanExplanation> BridgeEvents(IEnumerable<BridgeStatus> bridges) =>
        bridges.Where(b => b.Severity != null).Select(b => new PlanExplanation(ExplanationKinds.RoadEvent,
            $"Враховано підтверджену подію: {b.Name} — {b.EventDescription}, серйозність {SeverityName(b.Severity)}: " +
            (b.Severity == "High"
                ? "міст вважається закритим, переїзди через Дніпро йдуть іншими мостами."
                : $"переїзд цим мостом повільніший (×{(b.Severity == "Medium" ? RiverCrossingRules.MediumSeverityMultiplier : RiverCrossingRules.LowSeverityMultiplier):0.#}).")));

    // Чому зупинку віддано саме цьому кур'єру (якщо пізніше її не переставили через вікно/світло).
    private static IEnumerable<PlanExplanation> Assignments(PlannedRoute route, ExplainContext context)
    {
        foreach (var timing in route.Stops)
        {
            var decision = context.Decisions.FirstOrDefault(d => d.Stop == timing.Stop && d.Courier == route.Courier);
            if (decision == null) continue;
            var bank = decision.SameBank ? $", кур'єр уже працює на {BankName(timing.Stop.RiverBank)} березі" : "";
            var reason = decision.CandidateCount == 1
                ? "єдиний кур'єр, у якого вистачає місця в транспорті й часу зміни"
                : decision.Cheapest == null
                    ? $"найменший приріст маршруту (+{Math.Max(0, decision.ExtraMinutes):0} хв){bank}"
                    : $"+{Math.Max(0, decision.ExtraMinutes):0} хв у дорозі{bank}; у {decision.Cheapest.CourierName} було б +{Math.Max(0, decision.CheapestExtraMinutes):0} хв, " +
                      $"але в нього вже {FormatDuration(decision.CheapestWorkloadMinutes)} роботи — навантаження розподіляємо рівномірно";
            yield return new PlanExplanation(ExplanationKinds.Assignment,
                $"{Label(timing.Stop)} → {route.Courier.CourierName}: {reason}.", timing.Stop.First.OrderId);
        }
    }

    // Підсумок кроку балансування: як змінилися найдовший маршрут і загальний пробіг.
    private static PlanExplanation BalanceSummaryText(ExplainContext context)
    {
        var balance = context.Balance;
        if (balance == null)
            return new PlanExplanation(ExplanationKinds.Balance,
                "Режим «Економія»: зупинки розподілено на мінімум кілометрів, вирівнювання навантаження між кур'єрами вимкнено.");
        if (balance.Moves.Count == 0)
            return new PlanExplanation(ExplanationKinds.Balance,
                $"Рівномірне навантаження: найдовший маршрут {FormatDuration(balance.LongestAfterMinutes)} — перенести зупинки на коротші маршрути " +
                $"без перевищення пробігу на {WorkloadBalancer.MaxExtraKmShare * 100:0}% чи виходу за зміну не вдалося.");

        var extraPercent = balance.KmBefore > 0 ? (balance.KmAfter - balance.KmBefore) / balance.KmBefore * 100 : 0;
        return new PlanExplanation(ExplanationKinds.Balance,
            $"Рівномірне навантаження: перенесено {balance.Moves.Count} зуп., найдовший маршрут скоротився з " +
            $"{FormatDuration(balance.LongestBeforeMinutes)} до {FormatDuration(balance.LongestAfterMinutes)}, " +
            $"пробіг {balance.KmBefore:0.#} → {balance.KmAfter:0.#} км ({extraPercent:+0.#;-0.#;0}%, допустимо до +{WorkloadBalancer.MaxExtraKmShare * 100:0}%).");
    }

    // Зупинки, які крок балансування передав цьому кур'єру (беремо останній перенос зупинки).
    private static IEnumerable<PlanExplanation> BalanceMoves(PlannedRoute route, ExplainContext context)
    {
        if (context.Balance == null) yield break;
        foreach (var timing in route.Stops)
        {
            var move = context.Balance.Moves.LastOrDefault(m => m.Stop == timing.Stop);
            if (move == null || move.ToCourier != route.Courier) continue;
            yield return new PlanExplanation(ExplanationKinds.Balance,
                $"{Label(timing.Stop)} → {route.Courier.CourierName}: передано від {move.FromCourier.CourierName} для рівномірного навантаження " +
                $"({move.ExtraKm:+0.0;-0.0;0} км).", timing.Stop.First.OrderId);
        }
    }

    // Переїзди, на які вплинули події на мостах.
    private static IEnumerable<PlanExplanation> Crossings(PlannedRoute route, TravelMatrix matrix)
    {
        var previous = 0;
        foreach (var timing in route.Stops)
        {
            if (matrix.Notes[previous, timing.Stop.Index] is { } note)
                yield return new PlanExplanation(ExplanationKinds.RoadEvent,
                    $"{route.Courier.CourierName}, переїзд до {Label(timing.Stop)}: {note}.", timing.Stop.First.OrderId);
            previous = timing.Stop.Index;
        }
    }

    // Світло: для «потрібен ліфт» — чому саме цей час (жорстке правило, запас 15 хв);
    // для решти — лише інформація, що під час візиту світла немає.
    private static PlanExplanation? Outage(StopTiming timing)
    {
        var stop = timing.Stop;
        if (stop.Outages.Count == 0) return null;

        var eta = RouteTimeline.FormatMinute(timing.ArrivalMinute);
        var ranges = string.Join(", ", stop.Outages);
        if (!timing.NeedsLift)
            return timing.NoPowerWarning
                ? new PlanExplanation(ExplanationKinds.Outage,
                    $"ℹ️ {Label(stop)}: о {eta} світла немає ({ranges}), але ліфт не потрібен (легке замовлення, низький поверх або будинок без ліфта).",
                    stop.First.OrderId)
                : null;

        var heavy = stop.Orders.OrderByDescending(o => o.Floor).First();
        var label = $"{stop.OrderNumbers} ({heavy.Floor} поверх, {stop.WeightKg:0.#} кг)";
        var margin = $"з запасом {OutageRules.PowerMarginMinutes:0} хв до відключення";
        var text = timing.LiftWithoutPower
            ? $"⚠️ {label}: прибуття о {eta}, світла немає ({ranges}) — кур'єр нестиме пішки. Включено диспетчером всупереч правилу світла."
            : timing.WaitsForLight
            ? $"{label} поставлено на {eta}: {ranges} за адресою немає світла, потрібен ліфт — кур'єр чекає ввімкнення ({margin})."
            : $"{label}: прибуття о {eta}, світло вимикають {ranges} — ліфт працюватиме ({margin}).";
        return new PlanExplanation(ExplanationKinds.Outage, text, stop.First.OrderId);
    }

    private static PlanExplanation? Window(StopTiming timing)
    {
        var stop = timing.Stop;
        if (!stop.HasWindow) return null;

        var window = UnplacedReasons.FormatWindow(stop);
        var eta = RouteTimeline.FormatMinute(timing.ArrivalMinute);
        string? text = null;
        if (timing.WindowViolated)
            text = $"⚠️ {Label(stop)}: вікно клієнта {window}, прибуття о {eta} — вкластися не вдалося.";
        else if (timing.WaitMinutes >= 1 && !timing.WaitsForLight)
            text = $"{Label(stop)}: кур'єр приїде раніше й чекатиме {timing.WaitMinutes:0} хв — доставка о {eta}, на початок вікна клієнта {window}.";
        return text == null ? null : new PlanExplanation(ExplanationKinds.Window, text, stop.First.OrderId);
    }

    // «№17 (вулиця Ревуцького, 7)»
    public static string Label(PlanningStop stop) => $"{stop.OrderNumbers} ({stop.AddressText})";

    public static string FormatDuration(double minutes) =>
        double.IsInfinity(minutes) ? "—" : $"{(int)(minutes / 60)} год {(int)(minutes % 60)} хв";

    private static string BankName(string bank) => bank == "Left" ? "лівому" : "правому";

    private static string SeverityName(string? severity) => severity switch
    {
        "High" => "висока",
        "Medium" => "середня",
        _ => "низька",
    };
}
