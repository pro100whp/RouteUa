using RouteUa.Domain.Constants;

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
    bool IsRetry = false);                               // повторна спроба невдалої доставки — розміщується першою

// Кур'єр з транспортом на цей день і його зміна.
public record PlanningCourier(
    int CourierId,
    string CourierName,
    int VehicleId,
    string VehicleName,
    decimal CapacityKg,
    int CapacitySeats,
    TimeOnly ShiftStart,
    TimeOnly ShiftEnd);

// Налаштування бізнесу, що впливають на план. BalanceMode — Economy або Balanced (див. WorkloadBalancer).
public record PlanningSettings(int LiftFloorThreshold, decimal LiftWeightThresholdKg, string BalanceMode = BalanceModes.Balanced)
{
    public bool BalanceWorkload => BalanceMode == BalanceModes.Balanced;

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
public class PlanningStop
{
    public PlanningStop(int index, List<PlanningOrder> orders)
    {
        Index = index;
        Orders = orders;
    }

    public int Index { get; }                         // індекс у матриці відстаней
    public List<PlanningOrder> Orders { get; }
    public PlanningOrder First => Orders[0];
    public int AddressId => First.AddressId;
    public string AddressText => First.AddressText;
    public GeoPoint Location => First.Location;
    public string RiverBank => First.RiverBank;
    public decimal WeightKg => Orders.Sum(o => o.WeightKg);
    public int Seats => Orders.Sum(o => o.Seats);
    public IReadOnlyList<TimeRange> Outages => First.Outages;
    public IReadOnlyList<TimeRange>? TomorrowOutages => First.TomorrowOutages;
    public bool IsRetry => Orders.Any(o => o.IsRetry);

    // Спільне вікно склеєних замовлень: найпізніше «з» і найраніше «до».
    public TimeOnly? WindowFrom => Orders.Max(o => o.WindowFrom);
    public TimeOnly? WindowTo => Orders.Where(o => o.WindowTo != null).Min(o => o.WindowTo);
    public bool HasWindow => WindowFrom != null || WindowTo != null;

    // Номери замовлень для текстів: «№3» або «№1, №2».
    public string OrderNumbers => string.Join(", ", Orders.Select(o => $"№{o.OrderId}"));
}

// --- Результат ---

// Розрахований час однієї зупинки в маршруті.
public record StopTiming(
    PlanningStop Stop,
    double ArrivalMinute,       // хвилини від початку доби
    double ServiceMinutes,
    double WaitMinutes,         // приїхали раніше за вікно — чекаємо
    double LegKm,               // від попередньої точки
    IReadOnlyList<double> OrderServiceMinutes,   // час на кожне замовлення зупинки (сума = ServiceMinutes)
    bool LiftWorks,             // світло є весь час візиту (ліфт, якщо він є, працює)
    bool NeedsLift,
    bool LiftWithoutPower,      // ПОРУШЕННЯ: потрібен ліфт, а світла немає (з запасом 15 хв до відключення) — так ставити не можна
    bool NoPowerWarning,        // лише інформація: ліфт не потрібен, але під час візиту світла немає
    bool WindowViolated);

// Маршрут кур'єра з порядком зупинок і часом.
public record PlannedRoute(PlanningCourier Courier, IReadOnlyList<StopTiming> Stops, double TotalKm, double StartMinute, double EndMinute)
{
    public double TotalMinutes => EndMinute - StartMinute;
    // Робочий час: дорога + обслуговування, без очікування вікон клієнтів (у вікні кур'єр може робити інші зупинки).
    public double WorkMinutes => TotalMinutes - Stops.Sum(s => s.WaitMinutes);
    public decimal LoadKg => Stops.Sum(s => s.Stop.WeightKg);
    public int LoadSeats => Stops.Sum(s => s.Stop.Seats);
}

// Зупинка, яку не вдалося розмістити (причина — для пояснення; Kind — Capacity або Postponed).
public record UnplacedStop(PlanningStop Stop, string Reason, string Kind);

// Текстове пояснення рішення. OrderId = null — пояснення до плану загалом.
public record PlanExplanation(string Kind, string Text, int? OrderId = null);

// Підсумкові метрики «до/після».
public record PlanMetrics(double NaiveKm, double NaiveMinutes, double OptimizedKm, double OptimizedMinutes);

public record PlanningResult(
    IReadOnlyList<PlannedRoute> Routes,
    IReadOnlyList<UnplacedStop> Unplaced,
    IReadOnlyList<PlanExplanation> Explanations,
    PlanMetrics Metrics);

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
    public const string Manual = "Manual";
    public const string Replan = "Replan";        // перепланування залишку дня (зупинку передано / не розміщено)
}
