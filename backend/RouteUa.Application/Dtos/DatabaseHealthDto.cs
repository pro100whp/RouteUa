namespace RouteUa.Application.Dtos;

// Результат перевірки БД для GET /api/health/db.
// Status: "ok" або "error"; OrdersCount — лише коли з'єднання є; Error — текст для користувача.
public record DatabaseHealthDto(string Status, int? OrdersCount, string? Error);
