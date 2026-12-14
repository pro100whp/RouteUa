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
    BalanceSummary Balance,
    string? SpreadReason,       // чому розкид завантаження більший за 20 % (null — усе гаразд)
    IReadOnlyList<(PlanningCourier Courier, bool CanServe, string Reason)> Idle);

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
            result.AddRange(TimeNotes(route, context.Matrix));
        }
        result.AddRange(context.Idle.Select(i => new PlanExplanation(i.CanServe ? ExplanationKinds.Idle : ExplanationKinds.IdleImpossible,
            $"{i.Courier.CourierName} («{i.Courier.VehicleName}») без маршруту: {i.Reason}.", CourierId: i.Courier.CourierId)));
        result.AddRange(context.Unplaced.SelectMany(UnplacedNotes));
        return result;
    }

    // Пояснення, прив'язані до часу маршруту: мости, світло, вікна, заїзди на склад. Після ручної правки їх рахуємо заново.
    public static List<PlanExplanation> TimeNotes(PlannedRoute route, TravelMatrix matrix)
    {
        var result = Crossings(route, matrix).ToList();
        foreach (var timing in route.Stops)
        {
            if (Outage(timing) is { } outage) result.Add(outage);
            if (Window(timing) is { } window) result.Add(window);
            if (timing.ReloadBefore)
                result.Add(new PlanExplanation(ExplanationKinds.Capacity,
                    $"{route.Courier.CourierName}: перед {Label(timing.Stop)} повертається на склад за новою партією — усе за один рейс не вміщується " +
                    $"(«{route.Courier.VehicleName}» — до {route.Courier.CapacityKg:0.#} кг / {route.Courier.CapacitySeats} місць).", timing.Stop.First.OrderId));
        }
        return result;
    }

    // Чому замовлення не розміщено: головна причина і перевірка кожного кур'єра. Запис — на кожне склеєне замовлення.
    public static IEnumerable<PlanExplanation> UnplacedNotes(UnplacedStop unplaced)
    {
        foreach (var orderId in unplaced.Stop.Orders.Select(o => o.OrderId))
        {
            yield return new PlanExplanation(unplaced.Kind, unplaced.Kind == ExplanationKinds.Outage
                ? $"{Label(unplaced.Stop)} не розміщено: {unplaced.Reason}."
                : $"{Label(unplaced.Stop)} запропоновано на завтра: {unplaced.Reason}.", orderId);
            foreach (var check in unplaced.Checks ?? [])
                yield return new PlanExplanation(ExplanationKinds.CourierCheck,
                    $"{check.Courier.CourierName}: {check.Reason}.", orderId, check.Courier.CourierId);
        }
    }

    private static IEnumerable<PlanExplanation> Summary(ExplainContext context)
    {
        var m = context.Metrics;
        var saved = m.NaiveKm > 0 ? (m.NaiveKm - m.OptimizedKm) / m.NaiveKm * 100 : 0;
        yield return new PlanExplanation(ExplanationKinds.Summary,
            $"Оптимізований план: {m.OptimizedKm:0.#} км і {FormatDuration(m.OptimizedMinutes)} проти {m.NaiveKm:0.#} км і " +
            $"{FormatDuration(m.NaiveMinutes)} без оптимізації (за порядком надходження, порівну між кур'єрами) — " +
            (saved >= 0 ? $"економія {saved:0}% км." : $"довший на {m.OptimizedKm - m.NaiveKm:0.#} км: {LongerBecause(context)}."));
        if (!context.Matrix.IsRoadData)
            yield return new PlanExplanation(ExplanationKinds.Summary,
                "Сервіс карт не відповів, тому відстані приблизні (по прямій із запасом 30%, 25 км/год). Щоб порахувати точно по дорогах, перебудуйте план трохи пізніше.");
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
            if (timing.Stop.ForcedCourierId != null)
            {
                yield return new PlanExplanation(ExplanationKinds.Manual,
                    $"{Label(timing.Stop)} → {route.Courier.CourierName}: так вирішив диспетчер (закріплено вручну).", timing.Stop.First.OrderId);
                continue;
            }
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

    // Чому оптимізований план довший за план без оптимізації: ціна рівномірності, решта — правила, яких той план не дотримується.
    private static string LongerBecause(ExplainContext context)
    {
        var balanceKm = Math.Max(0, context.Balance.KmAfter - context.Balance.KmBefore);
        var rulesKm = context.Metrics.OptimizedKm - context.Metrics.NaiveKm - balanceKm;
        if (rulesKm < 0.1) return $"це ціна рівномірності (+{balanceKm:0.#} км)";
        var rules = $"+{rulesKm:0.#} км — вікна клієнтів, світло й місткість, яких план без оптимізації не враховує";
        return balanceKm < 0.1 ? rules : $"+{balanceKm:0.#} км заради рівномірності, {rules}";
    }

    // Підсумок вирівнювання: розкид завантаження і пробіг до/після.
    private static PlanExplanation BalanceSummaryText(ExplainContext context)
    {
        var balance = context.Balance;
        var average = context.Routes.Count == 0 ? 0 : context.Routes.Average(r => r.Utilization) * 100;
        var now = $"середнє завантаження зміни {average:0}%, різниця між кур'єрами {balance.SpreadAfter:0}%";
        var text = context.Settings.BalancePriority == 0
            ? $"Вибрано «менше км»: {now}; вирівнювання вимкнено."
            : balance.Moves.Count == 0
                ? $"Рівномірність: {now} — переносити зупинки не знадобилося."
                : $"Рівномірність: {now} (у плані «мінімум км» було {balance.SpreadBefore:0}%); передано {balance.Moves.Count} зуп., " +
                  $"пробіг {balance.KmBefore:0.#} → {balance.KmAfter:0.#} км — ціна рівномірності {balance.KmAfter - balance.KmBefore:+0.#;-0.#;0} км.";
        if (context.SpreadReason != null) text += $" Різниця велика, бо {context.SpreadReason}.";
        return new PlanExplanation(ExplanationKinds.Balance, text);
    }

    // Зупинки, які вирівнювання передало цьому кур'єру.
    private static IEnumerable<PlanExplanation> BalanceMoves(PlannedRoute route, ExplainContext context) =>
        context.Balance.Moves.Where(m => m.ToCourier == route.Courier).Select(m => new PlanExplanation(ExplanationKinds.Balance,
            $"{Label(m.Stop)}: передано {m.FromCourier.CourierName} → {m.ToCourier.CourierName} " +
            (m.ExtraKm < 0   // день розкладено інакше: поруч із новими сусідами зупинка обходиться ще й дешевше
                ? $"— тут вона по дорозі (повернути назад — {-m.ExtraKm:+0.0} км, різниця завантаження {m.SpreadBefore:0}% замість {m.SpreadAfter:0}%)."
            : m.SpreadBefore >= m.SpreadAfter + 0.5
                ? $"для рівномірності ({m.ExtraKm:+0.0;-0.0;0} км, різниця завантаження {m.SpreadBefore:0}% → {m.SpreadAfter:0}%)."
                : $"разом з іншими зупинками цього району ({m.ExtraKm:+0.0;-0.0;0} км, різниця завантаження лишається {m.SpreadAfter:0}%)."), m.Stop.First.OrderId));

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
        if (timing.NeedsLift && !stop.First.OutagesKnown)
            return new PlanExplanation(ExplanationKinds.Outage,
                $"⚠️ {Label(stop)}: графік світла будинку невідомий — правило ліфта не застосовано. Уточніть у клієнта, чи буде світло.", stop.First.OrderId);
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
