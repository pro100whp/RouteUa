using System.ComponentModel.DataAnnotations;

namespace RouteUa.Application.Dtos.Reports;

// Фільтр звітів: період (включно), кур'єр і статус замовлення (необов'язкові).
public class ReportFilterDto : IValidatableObject
{
    // Найдовший період одного звіту — щоб випадково не вивантажити роки даних.
    private const int MaxPeriodDays = 366;


    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
    public int? CourierId { get; set; }
    public string? Status { get; set; }

    // Перевіряє сам ASP.NET до виклику сервісу: неправильний період → 400 з поясненням.
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (From == default || To == default) yield return new ValidationResult("Вкажіть період звіту (з — по).");
        else if (From > To) yield return new ValidationResult("Початок періоду пізніше за кінець.");
        else if (To.DayNumber - From.DayNumber >= MaxPeriodDays) yield return new ValidationResult("Період звіту — не довше року.");
    }
}

// ---------- Доставки ----------

public record DeliveriesReportDto(DeliverySummaryDto Summary, List<FailReasonCountDto> FailReasons, List<DeliveryDayDto> Days, List<DeliveryRowDto> Rows);

public record DeliverySummaryDto(int Total, int Delivered, int Failed, int OnTime, int Late, int Other);

public record FailReasonCountDto(string Reason, int Count);

// Точка графіка: доставки за день.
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
    bool? IsLate);              // null — ще не доставлено

// ---------- Кур'єри ----------

public record CouriersReportDto(List<CourierReportRowDto> Rows, CourierReportRowDto Total);

public record CourierReportRowDto(
    int? CourierId,
    string CourierName,
    int Routes,                 // завершених маршрутів
    decimal Km,
    decimal Hours,
    int Deliveries,
    int Failed,
    decimal Payout,
    int ShiftUsagePercent);     // фактичні години маршрутів / години змін

// ---------- Економія ----------

public record SavingsReportDto(List<SavingsRowDto> Rows, SavingsRowDto Total, decimal FuelPricePerLiter);

public record SavingsRowDto(
    DateOnly? Date,             // null — рядок «Разом»
    decimal NaiveKm,
    decimal OptimizedKm,
    decimal SavedKm,
    decimal? SavedPercent,
    decimal NaiveHours,
    decimal OptimizedHours,
    decimal SavedHours,
    decimal SavedFuelLiters,
    decimal SavedFuelUah);

// ---------- Вплив світла і доріг ----------

public record ImpactReportDto(List<ImpactRowDto> Rows, ImpactRowDto Total);

public record ImpactRowDto(
    DateOnly? Date,
    int MovedByOutage,          // замовлення, поставлені на інший час через відключення світла
    int NotPlacedByOutage,      // замовлення, не розміщені в день через світло (запропоновано інший день)
    int RoutesChangedByEvents,  // маршрути, де переїзд змінено через дорожні події
    int RoadEvents);            // враховані події на мостах

// ---------- Виплати кур'єрам ----------

public record PayoutsReportDto(List<PayoutRowDto> Rows, List<PayoutCourierTotalDto> Totals, decimal TotalAmount, decimal UnpaidAmount);

public record PayoutRowDto(int Id, DateOnly Date, int CourierId, string CourierName, decimal Km, int Deliveries, decimal Hours, int FloorsOnFoot,
    decimal Amount, bool IsPaid, DateTime? PaidAt);

public record PayoutCourierTotalDto(int CourierId, string CourierName, int Routes, decimal Amount, decimal Paid, decimal Unpaid);

// «Виплатити все»: нарахування кур'єра за період, які видно на сторінці.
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
