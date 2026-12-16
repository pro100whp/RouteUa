namespace RouteUa.Application.Reports;

public record DeliveryFact(
    DateOnly Date,
    int OrderId,
    string CustomerName,
    string Address,
    string? CourierName,
    string StatusCode,
    string StatusName,
    string? StatusReason,
    TimeOnly? WindowFrom,
    TimeOnly? WindowTo,
    DateTime? PlannedArrival,
    DateTime? ActualArrival);

public record CourierRouteFact(
    int CourierId,
    string CourierName,
    DateOnly Date,
    bool IsCompleted,
    decimal Km,
    decimal Hours,
    int Deliveries,
    int Failed,
    decimal Payout,
    decimal ShiftHours);

public record PlanSavingFact(DateOnly Date, decimal NaiveKm, decimal OptimizedKm, int NaiveMinutes, int OptimizedMinutes, decimal FuelPer100Km);

public record ExplanationFact(DateOnly Date, string Kind, int? RouteStopId, int? RouteId, string Text);
