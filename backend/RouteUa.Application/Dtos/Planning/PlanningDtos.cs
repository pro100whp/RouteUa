using System.ComponentModel.DataAnnotations;
using RouteUa.Application.Dtos.Courier;
using RouteUa.Application.Dtos.Orders;
using RouteUa.Application.Dtos.Outages;

namespace RouteUa.Application.Dtos.Planning;

public record CourierShiftDto(int CourierId, string CourierName, bool IsWorking, TimeOnly StartTime, TimeOnly EndTime, int? VehicleId, bool IsCustom);

public class CourierShiftSaveDto
{
    [Range(1, int.MaxValue, ErrorMessage = "Виберіть кур'єра")]
    public int CourierId { get; set; }

    public bool IsWorking { get; set; }

    [Required(ErrorMessage = "Вкажіть початок зміни")]
    public TimeOnly? StartTime { get; set; }

    [Required(ErrorMessage = "Вкажіть кінець зміни")]
    public TimeOnly? EndTime { get; set; }

    public int? VehicleId { get; set; }
}

public class PlaceOrderDto
{
    public int? CourierId { get; set; }

    [Range(1, 500, ErrorMessage = "Позиція — від 1")]
    public int? Position { get; set; }

    public bool AtEnd { get; set; }
    public bool IgnoreLight { get; set; }
    public bool Force { get; set; }
}

public class PlaceManyDto
{
    [MinLength(1, ErrorMessage = "Виберіть хоча б одне замовлення")]
    public List<int> OrderIds { get; set; } = [];

    public bool IgnoreLight { get; set; }
}

public class OrderWindowDto
{
    public TimeOnly? From { get; set; }
    public TimeOnly? To { get; set; }
}

public class MoveToDateDto
{
    [MinLength(1, ErrorMessage = "Виберіть хоча б одне замовлення")]
    public List<int> OrderIds { get; set; } = [];

    [Required(ErrorMessage = "Вкажіть нову дату доставки")]
    public DateOnly? NewDate { get; set; }
}

public record PlanEditResultDto(string Message, PlanningDayDto Day);

public record PlanOptionsDto(List<OrderOptionsDto> Orders);

public record OrderOptionsDto(int OrderId, List<CourierOptionDto> Couriers, string? EarlierBlocked, string? LaterBlocked,
    string? OnFoot, TimeOnly? HintFrom, TimeOnly? HintTo, string? WindowHint, string? Tomorrow);

public record CourierOptionDto(int CourierId, string CourierName, bool Fits, string Text);

public record PlanningDayDto(
    DateOnly Date,
    DepotDto Depot,
    List<OrderListItemDto> Orders,
    RoutePlanDto? Plan,
    List<RoadEventMapDto> RoadEvents,
    List<OrderPowerDto> Power,
    OutageStatusDto Light,
    List<ManualDecisionDto> Decisions);

public record ManualDecisionDto(int OrderId, int? ForcedCourierId, bool IgnoreLightRule, bool ExcludedFromPlan);

public record OrderPowerDto(int OrderId, bool NeedsLift, List<string> Outages, bool IsUnknown);

public record DepotDto(string Address, decimal Latitude, decimal Longitude);

public record RoutePlanDto(
    int Id,
    string Status,
    DateTime CreatedAt,
    decimal? NaiveKm,
    decimal? OptimizedKm,
    int? NaiveMinutes,
    int? OptimizedMinutes,
    decimal? SavedKmPercent,
    decimal? SavedFuelUah,
    string? SavingNote,
    string? UndoAction,
    PlanBalanceDto Balance,
    List<PlanRouteDto> Routes,
    List<IdleCourierDto> IdleCouriers,
    List<int> UnplacedOrderIds,
    List<PlanExplanationDto> Explanations,
    bool CanRecall);

public record PlanBalanceDto(int AveragePercent, int SpreadPercent, decimal? EconomyKm, int? EconomySpreadPercent, decimal? PriceKm, string? Warning);

public record IdleCourierDto(int CourierId, string CourierName, string VehicleName, decimal CapacityKg, int CapacitySeats,
    TimeOnly ShiftStart, TimeOnly ShiftEnd, string Reason, bool CanServe);

public record PlanRouteDto(
    int Id,
    int CourierId,
    string CourierName,
    string VehicleName,
    decimal CapacityKg,
    int CapacitySeats,
    decimal LoadKg,
    int LoadSeats,
    int LoadPercent,
    DateTime? PlannedStart,
    DateTime? PlannedEnd,
    decimal? PlannedKm,
    TimeOnly ShiftStart,
    TimeOnly ShiftEnd,
    int ShiftUsagePercent,
    int WaitMinutes,
    int Trips,
    DateTime? ActualStart,
    DateTime? ActualEnd,
    CourierPositionDto? LastPosition,
    List<PlanStopDto> Stops,
    string? DropNote);

public record PlanStopDto(
    int Id,
    int Sequence,
    int OrderId,
    string CustomerName,
    string CustomerPhone,
    string AddressText,
    decimal Latitude,
    decimal Longitude,
    DateTime? PlannedArrival,
    int ServiceMinutes,
    bool NeedsLift,
    bool NoPowerWarning,
    TimeOnly? WindowFrom,
    TimeOnly? WindowTo,
    decimal WeightKg,
    int Floor,
    string? StatusCode,
    DateTime? ActualArrival,
    int WaitMinutes,
    bool ReloadBefore,
    string? ManualNote);

public record PlanExplanationDto(int Id, string Kind, string Text, int? RouteStopId, int? OrderId, int? CourierId);

public record RoadEventMapDto(int Id, string TypeName, string LocationText, string Severity, decimal Latitude, decimal Longitude, string Source);

public record RouteLineDto(List<double[]> Points, bool IsRoad);

public class ReplanDto
{
    public List<int> DroppedCourierIds { get; set; } = [];

    public string? DropReason { get; set; }
}

public class DropCourierDto
{
    [Required(ErrorMessage = "Виберіть причину"), StringLength(200, ErrorMessage = "Причина — до 200 символів")]
    public string Reason { get; set; } = "";

    public bool Replan { get; set; }
}
