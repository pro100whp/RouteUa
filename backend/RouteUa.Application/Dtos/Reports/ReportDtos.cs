using System.ComponentModel.DataAnnotations;

namespace RouteUa.Application.Dtos.Reports;

public class ReportFilterDto : IValidatableObject
{
    private const int MaxPeriodDays = 366;


    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
    public int? CourierId { get; set; }
    public string? Status { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (From == default || To == default) yield return new ValidationResult("Вкажіть період звіту (з — по).");
        else if (From > To) yield return new ValidationResult("Початок періоду пізніше за кінець.");
        else if (To.DayNumber - From.DayNumber >= MaxPeriodDays) yield return new ValidationResult("Період звіту — не довше року.");
    }
}

public record DeliveriesReportDto(DeliverySummaryDto Summary, List<FailReasonCountDto> FailReasons, List<DeliveryDayDto> Days, List<DeliveryRowDto> Rows);

public record DeliverySummaryDto(int Total, int Delivered, int Failed, int OnTime, int Late, int Other);

public record FailReasonCountDto(string Reason, int Count);

public record DeliveryDayDto(DateOnly Date, int OnTime, int Late, int Failed);

public record DeliveryRowDto(
    DateOnly Date,
    int OrderId,
    string CustomerName,
    string Address,
    string? CourierName,
    string StatusCode,
    string StatusName,
    string? FailReason,
    TimeOnly? WindowFrom,
    TimeOnly? WindowTo,
    DateTime? PlannedArrival,
    DateTime? ActualArrival,
    bool? IsLate);

public record CouriersReportDto(List<CourierReportRowDto> Rows, CourierReportRowDto Total);

public record CourierReportRowDto(
    int? CourierId,
    string CourierName,
    int Routes,
    decimal Km,
    decimal Hours,
    int Deliveries,
    int Failed,
    decimal Payout,
    int ShiftUsagePercent);

public record SavingsReportDto(List<SavingsRowDto> Rows, SavingsRowDto Total, decimal FuelPricePerLiter);

public record SavingsRowDto(
    DateOnly? Date,
    decimal NaiveKm,
    decimal OptimizedKm,
    decimal SavedKm,
    decimal? SavedPercent,
    decimal NaiveHours,
    decimal OptimizedHours,
    decimal SavedHours,
    decimal SavedFuelLiters,
    decimal SavedFuelUah);

public record ImpactReportDto(List<ImpactRowDto> Rows, ImpactRowDto Total);

public record ImpactRowDto(
    DateOnly? Date,
    int MovedByOutage,
    int NotPlacedByOutage,
    int RoutesChangedByEvents,
    int RoadEvents);

public record PayoutsReportDto(List<PayoutRowDto> Rows, List<PayoutCourierTotalDto> Totals, decimal TotalAmount, decimal UnpaidAmount);

public record PayoutRowDto(int Id, DateOnly Date, int CourierId, string CourierName, decimal Km, int Deliveries, decimal Hours, int FloorsOnFoot,
    decimal Amount, bool IsPaid, DateTime? PaidAt);

public record PayoutCourierTotalDto(int CourierId, string CourierName, int Routes, decimal Amount, decimal Paid, decimal Unpaid);

public class PayoutsPayDto
{
    [MinLength(1, ErrorMessage = "Немає нарахувань, які можна виплатити.")]
    public List<int> Ids { get; set; } = [];
}

public record PayoutsPaidDto(int Count, decimal Amount);

public class PayoutPaidDto
{
    public bool IsPaid { get; set; }
}
