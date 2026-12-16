namespace RouteUa.Application.Dtos;

public record DatabaseHealthDto(string Status, int? OrdersCount, string? Error);
