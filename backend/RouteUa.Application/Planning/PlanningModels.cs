namespace RouteUa.Application.Planning;

public record GeoPoint(double Latitude, double Longitude);

public record TimeRange(TimeOnly From, TimeOnly To)
{
    public bool Overlaps(double fromMinute, double toMinute) =>
        fromMinute < To.ToTimeSpan().TotalMinutes && toMinute > From.ToTimeSpan().TotalMinutes;

    public override string ToString() => $"{From:HH\\:mm}–{To:HH\\:mm}";
}

public record PlanningOrder(
    int OrderId,
    int AddressId,
    string AddressText,
    GeoPoint Location,
    string RiverBank,
    int Floor,
    bool HasLift,
    decimal WeightKg,
    int Seats,
    TimeOnly? WindowFrom,
    TimeOnly? WindowTo,
    IReadOnlyList<TimeRange> Outages,
    IReadOnlyList<TimeRange>? TomorrowOutages = null,
    bool IsRetry = false,
    bool IgnoreLightRule = false,
    int? ForcedCourierId = null,
    bool OutagesKnown = true);

// Матриця відстаней — для авто; TravelFactor — у скільки разів кур'єр їде повільніше (велосипед — 1,5).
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

public record PlanningSettings(int LiftFloorThreshold, decimal LiftWeightThresholdKg, int BalancePriority = 75)
{
    public static readonly TimeOnly DefaultShiftStart = new(9, 0);
    public static readonly TimeOnly DefaultShiftEnd = new(18, 0);
}

public record BridgeStatus(string Name, GeoPoint Location, string? Severity, string? EventDescription);

public record PlanningInput(
    GeoPoint Depot,
    IReadOnlyList<PlanningCourier> Couriers,
    IReadOnlyList<PlanningStop> Stops,
    PlanningSettings Settings);

// Вага, місця й вікно рахуються один раз: алгоритм перебирає десятки тисяч варіантів маршруту.
public class PlanningStop
{
    public PlanningStop(int index, List<PlanningOrder> orders)
    {
        Index = index;
        Orders = orders;
        WeightKg = orders.Sum(o => o.WeightKg);
        Seats = orders.Sum(o => o.Seats);
        WindowFrom = orders.Max(o => o.WindowFrom);
        WindowTo = orders.Where(o => o.WindowTo != null).Min(o => o.WindowTo);
        IsRetry = orders.Any(o => o.IsRetry);
    }

    public int Index { get; }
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

    public bool IgnoreLightRule => First.IgnoreLightRule;
    public int? ForcedCourierId => First.ForcedCourierId;

    public string OrderNumbers => string.Join(", ", Orders.Select(o => $"№{o.OrderId}"));
}

public record StopTiming(
    PlanningStop Stop,
    double ArrivalMinute,
    double ServiceMinutes,
    double WaitMinutes,
    bool WaitsForLight,
    double LegKm,
    bool ReloadBefore,
    IReadOnlyList<double> OrderServiceMinutes,
    bool LiftWorks,
    bool NeedsLift,
    bool LiftWithoutPower,
    bool NoPowerWarning,
    bool WindowViolated);

public record PlannedRoute(PlanningCourier Courier, IReadOnlyList<StopTiming> Stops, double TotalKm, double StartMinute, double EndMinute, int Violations)
{
    public double TotalMinutes => EndMinute - StartMinute;
    public double WaitMinutes => Stops.Sum(s => s.WaitMinutes);
    public double WorkMinutes => TotalMinutes - WaitMinutes;
    public double Utilization => Courier.ShiftMinutes > 0 ? WorkMinutes / Courier.ShiftMinutes : 0;
    public int Trips => Stops.Count == 0 ? 0 : 1 + Stops.Count(s => s.ReloadBefore);
}

public record UnplacedStop(PlanningStop Stop, string Reason, string Kind, IReadOnlyList<CourierCheck>? Checks = null);

public record CourierCheck(PlanningCourier Courier, string Reason);

public record PlanExplanation(string Kind, string Text, int? OrderId = null, int? CourierId = null);

public record PlanMetrics(double NaiveKm, double NaiveMinutes, double OptimizedKm, double OptimizedMinutes);

public record PlanningResult(
    IReadOnlyList<PlannedRoute> Routes,
    IReadOnlyList<UnplacedStop> Unplaced,
    IReadOnlyList<PlanExplanation> Explanations,
    PlanMetrics Metrics,
    BalanceSummary Balance,
    string? SpreadReason);

public static class ExplanationKinds
{
    public const string Summary = "Summary";
    public const string Assignment = "Assignment";
    public const string RoadEvent = "RoadEvent";
    public const string Outage = "Outage";
    public const string Window = "Window";
    public const string Capacity = "Capacity";
    public const string Postponed = "Postponed";
    public const string Balance = "Balance";
    public const string CourierCheck = "CourierCheck";
    public const string Idle = "Idle";
    public const string IdleImpossible = "IdleImpossible";
    public const string Manual = "Manual";
    public const string Replan = "Replan";
}
