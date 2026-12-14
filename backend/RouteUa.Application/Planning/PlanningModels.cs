namespace RouteUa.Application.Planning;

// Вхідні й вихідні дані алгоритму планування. Звичайні класи без БД:
// PlanningDataLoader заповнює їх з таблиць, RoutePlanner рахує, PlanningService зберігає результат.

// Точка на карті (широта, довгота в градусах).
public record GeoPoint(double Latitude, double Longitude);

// Проміжок часу протягом доби, наприклад відключення світла 14:00–16:00.
public record TimeRange(TimeOnly From, TimeOnly To)
{
    // Чи перетинається проміжок з інтервалом [fromMinute; toMinute) (хвилини від початку доби).
    public bool Overlaps(double fromMinute, double toMinute) =>
        fromMinute < To.ToTimeSpan().TotalMinutes && toMinute > From.ToTimeSpan().TotalMinutes;

    public override string ToString() => $"{From:HH\\:mm}–{To:HH\\:mm}";
}

// Одне замовлення для планування (вже з вагою, «місцями», поверхом і графіком світла будинку).
public record PlanningOrder(
    int OrderId,
    int AddressId,
    string AddressText,
    GeoPoint Location,
    string RiverBank,               // Left / Right
    int Floor,
    bool HasLift,
    decimal WeightKg,
    int Seats,                      // скільки «місць» займає (великі бутлі)
    TimeOnly? WindowFrom,
    TimeOnly? WindowTo,
    IReadOnlyList<TimeRange> Outages,
    IReadOnlyList<TimeRange>? TomorrowOutages = null,    // графік будинку на наступний день; null — невідомий
    bool IsRetry = false,                                // повторна спроба невдалої доставки — розміщується першою
    bool IgnoreLightRule = false,                        // диспетчер дозволив нести пішки, якщо немає світла
    int? ForcedCourierId = null,                         // диспетчер закріпив замовлення за цим кур'єром
    bool OutagesKnown = true);                           // false — графіка світла немає: правило ліфта не застосовано

// Кур'єр з транспортом на цей день і його зміна.
// TravelFactor — у скільки разів він їде повільніше за авто (велосипед — 1,5), матриця відстаней — для авто.
public record PlanningCourier(
    int CourierId,
    string CourierName,
    int VehicleId,
    string VehicleName,
    decimal CapacityKg,
    int CapacitySeats,
    TimeOnly ShiftStart,
    TimeOnly ShiftEnd,
    double TravelFactor = 1)
{
    public const double BicycleTravelFactor = 1.5;
    public double ShiftMinutes => (ShiftEnd - ShiftStart).TotalMinutes;
}

// Налаштування бізнесу, що впливають на план.
// BalancePriority — повзунок «менше км ↔ рівномірність», 0–100 (див. PlanCost).
public record PlanningSettings(int LiftFloorThreshold, decimal LiftWeightThresholdKg, int BalancePriority = 75)
{
    public static readonly TimeOnly DefaultShiftStart = new(9, 0);
    public static readonly TimeOnly DefaultShiftEnd = new(18, 0);
}

// Стан моста на день планування (лише підтверджені дорожні події). Severity = null — подій немає.
public record BridgeStatus(string Name, GeoPoint Location, string? Severity, string? EventDescription);

// Усе, що потрібно алгоритму. Індекс точки в матриці: 0 — склад, 1..N — зупинки (Stop.Index).
public record PlanningInput(
    GeoPoint Depot,
    IReadOnlyList<PlanningCourier> Couriers,
    IReadOnlyList<PlanningStop> Stops,
    PlanningSettings Settings);

// Зупинка = одне або кілька склеєних замовлень за однією адресою (див. StopMerger).
// Вага, місця й вікно рахуються один раз у конструкторі: алгоритм перебирає десятки тисяч варіантів маршруту.
public class PlanningStop
{
    public PlanningStop(int index, List<PlanningOrder> orders)
    {
        Index = index;
        Orders = orders;
        WeightKg = orders.Sum(o => o.WeightKg);
        Seats = orders.Sum(o => o.Seats);
        // Спільне вікно склеєних замовлень: найпізніше «з» і найраніше «до».
        WindowFrom = orders.Max(o => o.WindowFrom);
        WindowTo = orders.Where(o => o.WindowTo != null).Min(o => o.WindowTo);
        IsRetry = orders.Any(o => o.IsRetry);
    }

    public int Index { get; }                         // індекс у матриці відстаней
    public List<PlanningOrder> Orders { get; }
    public PlanningOrder First => Orders[0];
    public int AddressId => First.AddressId;
    public string AddressText => First.AddressText;
    public GeoPoint Location => First.Location;
    public string RiverBank => First.RiverBank;
    public decimal WeightKg { get; }
    public int Seats { get; }
    public IReadOnlyList<TimeRange> Outages => First.Outages;
    public IReadOnlyList<TimeRange>? TomorrowOutages => First.TomorrowOutages;
    public bool IsRetry { get; }
    public TimeOnly? WindowFrom { get; }
    public TimeOnly? WindowTo { get; }
    public bool HasWindow => WindowFrom != null || WindowTo != null;

    // Ручні рішення диспетчера (однакові в усіх склеєних замовлень).
    public bool IgnoreLightRule => First.IgnoreLightRule;
    public int? ForcedCourierId => First.ForcedCourierId;

    // Номери замовлень для текстів: «№3» або «№1, №2».
    public string OrderNumbers => string.Join(", ", Orders.Select(o => $"№{o.OrderId}"));
}

// --- Результат ---

// Розрахований час однієї зупинки в маршруті.
public record StopTiming(
    PlanningStop Stop,
    double ArrivalMinute,       // хвилини від початку доби
    double ServiceMinutes,
    double WaitMinutes,         // приїхали раніше за вікно клієнта або до ввімкнення світла — чекаємо
    bool WaitsForLight,         // чекаємо саме на світло (ліфт)
    double LegKm,               // від попередньої точки (з заїздом на склад, якщо ReloadBefore)
    bool ReloadBefore,          // перед цією зупинкою — повернення на склад за новою партією (наступний рейс)
    IReadOnlyList<double> OrderServiceMinutes,   // час на кожне замовлення зупинки (сума = ServiceMinutes)
    bool LiftWorks,             // світло є весь час візиту (ліфт, якщо він є, працює)
    bool NeedsLift,
    bool LiftWithoutPower,      // потрібен ліфт, а світла немає (з запасом 15 хв до відключення); порушення, якщо диспетчер не дозволив
    bool NoPowerWarning,        // лише інформація: ліфт не потрібен, але під час візиту світла немає
    bool WindowViolated);

// Маршрут кур'єра з порядком зупинок і часом. Violations — скільки порушено жорстких правил (0 — усе гаразд).
public record PlannedRoute(PlanningCourier Courier, IReadOnlyList<StopTiming> Stops, double TotalKm, double StartMinute, double EndMinute, int Violations)
{
    public double TotalMinutes => EndMinute - StartMinute;
    public double WaitMinutes => Stops.Sum(s => s.WaitMinutes);
    // Робочий час: дорога + обслуговування (і завантаження на складі), без очікування.
    public double WorkMinutes => TotalMinutes - WaitMinutes;
    // Завантаження зміни — частка робочого часу від тривалості зміни кур'єра.
    public double Utilization => Courier.ShiftMinutes > 0 ? WorkMinutes / Courier.ShiftMinutes : 0;
    public int Trips => Stops.Count == 0 ? 0 : 1 + Stops.Count(s => s.ReloadBefore);
}

// Зупинка, яку не вдалося розмістити (причина — для пояснення; Kind — Capacity або Postponed).
// Checks — коротко, що саме не вийшло в кожного кур'єра.
public record UnplacedStop(PlanningStop Stop, string Reason, string Kind, IReadOnlyList<CourierCheck>? Checks = null);

public record CourierCheck(PlanningCourier Courier, string Reason);

// Текстове пояснення рішення. OrderId = null — пояснення до плану загалом.
// CourierId — пояснення про кур'єра (чому без маршруту, чому не підійшов для замовлення).
public record PlanExplanation(string Kind, string Text, int? OrderId = null, int? CourierId = null);

// Підсумкові метрики «до/після».
public record PlanMetrics(double NaiveKm, double NaiveMinutes, double OptimizedKm, double OptimizedMinutes);

public record PlanningResult(
    IReadOnlyList<PlannedRoute> Routes,
    IReadOnlyList<UnplacedStop> Unplaced,
    IReadOnlyList<PlanExplanation> Explanations,
    PlanMetrics Metrics,
    BalanceSummary Balance,
    string? SpreadReason);     // чому розкид завантаження більший за 20 % (null — усе гаразд)

// Види пояснень (поле RouteExplanations.Kind).
public static class ExplanationKinds
{
    public const string Summary = "Summary";
    public const string Assignment = "Assignment";
    public const string RoadEvent = "RoadEvent";
    public const string Outage = "Outage";
    public const string Window = "Window";
    public const string Capacity = "Capacity";
    public const string Postponed = "Postponed";
    public const string Balance = "Balance";      // зупинку передано іншому кур'єру для рівномірного навантаження
    public const string CourierCheck = "CourierCheck";   // чому нерозміщене замовлення не підійшло конкретному кур'єру
    public const string Idle = "Idle";            // чому кур'єр на зміні лишився без маршруту (хоча щось узяти міг би)
    public const string IdleImpossible = "IdleImpossible";   // те саме, але жодне замовлення йому не підходить — у розкид не входить
    public const string Manual = "Manual";
    public const string Replan = "Replan";        // перепланування залишку дня (зупинку передано / не розміщено)
}
