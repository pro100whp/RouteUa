namespace RouteUa.Application.Reports;

// «Сирі» дані для звітів, як їх читає ReportService з БД. Розрахунки над ними — чисті функції (ReportCalculator).

// Замовлення за період: статус, хто віз, план і факт прибуття. Час прибуття — київський (як у RouteStops).
public record DeliveryFact(
    DateOnly Date,
    int OrderId,
    string CustomerName,
    string Address,
    string? CourierName,
    string StatusCode,
    string StatusName,
    string? StatusReason,       // причина останнього «Не вдалося» з історії статусів
    TimeOnly? WindowFrom,
    TimeOnly? WindowTo,
    DateTime? PlannedArrival,
    DateTime? ActualArrival);

// Маршрут кур'єра за день. Km / Hours / Deliveries / Payout — з CourierPayouts (лише завершені маршрути).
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
    decimal ShiftHours);        // тривалість зміни кур'єра цього дня

// План маршрутів за день: наївний і оптимізований варіант (vw_PlanSavings + хвилини з RoutePlans).
// FuelPer100Km — середня витрата машин плану (наївний план їде тими самими машинами).
public record PlanSavingFact(DateOnly Date, decimal NaiveKm, decimal OptimizedKm, int NaiveMinutes, int OptimizedMinutes, decimal FuelPer100Km);

// Пояснення алгоритму (RouteExplanations). RouteStopId / RouteId = null — пояснення до плану загалом.
public record ExplanationFact(DateOnly Date, string Kind, int? RouteStopId, int? RouteId, string Text);
