namespace RouteUa.Application.Dtos.Tracking;

// Сторінка замовлення для клієнта: /t/{токен}, без входу. Токен випадковий (Orders.TrackingToken) — його не вгадати.
// Показуємо мінімум: номер, статус, ім'я кур'єра, вікно прибуття (ETA ± 15 хв) і скільки зупинок перед клієнтом.
// Телефонів, повної адреси й інших клієнтів тут немає.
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
    int? StopsBefore,            // незавершених зупинок перед клієнтом у маршруті кур'єра
    DateTime? DeliveredAt,       // київський час «Доставлено»
    DateOnly? NextAttemptDate);  // «Не вдалося» → дата повторної спроби, якщо вона є
