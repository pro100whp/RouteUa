namespace RouteUa.Application.Dtos.Tracking;

// Токен випадковий — його не вгадати; тому тут немає телефонів, повної адреси й інших клієнтів.
public record TrackingDto(
    int OrderId,
    string BusinessName,
    string? BusinessPhone,
    DateOnly DeliveryDate,
    string StatusCode,
    string StatusName,
    string? CourierName,
    TimeOnly? EtaFrom,
    TimeOnly? EtaTo,
    int? StopsBefore,
    DateTime? DeliveredAt,
    DateOnly? NextAttemptDate);
