using System.ComponentModel.DataAnnotations;

namespace RouteUa.Application.Dtos.Orders;

public record OrderListItemDto(
    int Id, DateOnly DeliveryDate, TimeOnly? WindowFrom, TimeOnly? WindowTo,
    string CustomerName, string CustomerPhone, string Street, string House, string? Apartment, int Floor,
    bool HasLift, string? RiverBank, decimal TotalWeightKg, int TotalItems, decimal TotalPrice,
    string? StatusCode, string? StatusName, decimal Latitude, decimal Longitude,
    string Source, int RetryNumber);

public class OrderFilterDto
{
    public DateOnly? Date { get; set; }
    public string? Status { get; set; }
    public string? Bank { get; set; }
    public string? Search { get; set; }
    public bool AllDates { get; set; }
}

public record OrderDto(
    int Id, int CustomerId, string CustomerName, int CustomerAddressId, string AddressText,
    DateOnly DeliveryDate, TimeOnly? WindowFrom, TimeOnly? WindowTo, string? Comment, string Source,
    string StatusCode, string StatusName, bool CanEdit, List<OrderItemDto> Items,
    string? TrackingToken, int RetryNumber);

public record OrderItemDto(int ProductId, string ProductName, int Quantity, decimal UnitPrice, decimal UnitWeightKg);

public class OrderSaveDto
{
    [Range(1, int.MaxValue, ErrorMessage = "Виберіть адресу клієнта")]
    public int CustomerAddressId { get; set; }

    [Required(ErrorMessage = "Вкажіть дату доставки")]
    public DateOnly? DeliveryDate { get; set; }

    public TimeOnly? WindowFrom { get; set; }
    public TimeOnly? WindowTo { get; set; }

    [MaxLength(500, ErrorMessage = "Коментар — до 500 символів")]
    public string? Comment { get; set; }

    [MinLength(1, ErrorMessage = "Додайте хоча б один товар")]
    public List<OrderItemSaveDto> Items { get; set; } = [];
}

public class OrderItemSaveDto
{
    [Range(1, int.MaxValue, ErrorMessage = "Виберіть товар")]
    public int ProductId { get; set; }

    [Range(1, 10000, ErrorMessage = "Кількість має бути від 1 до 10000")]
    public int Quantity { get; set; }
}

public class OrderCancelDto
{
    [MaxLength(300, ErrorMessage = "Причина — до 300 символів")]
    public string? Reason { get; set; }
}

public record OrderStatusHistoryDto(string StatusCode, string StatusName, DateTime ChangedAt, string? ChangedBy, string? Reason);

public record AttentionOrderDto(int Id, DateOnly DeliveryDate, int CustomerId, string CustomerName, string CustomerPhone,
    int CustomerAddressId, string AddressText, TimeOnly? WindowFrom, TimeOnly? WindowTo, string? DispatcherNote,
    int AttemptsCount, List<DeliveryAttemptDto> Attempts);

public record DeliveryAttemptDto(int Number, int OrderId, DateOnly Date, string? CourierName, string Reason, string? Details);

public class OrderRetryDto
{
    [Required(ErrorMessage = "Вкажіть дату нової спроби")]
    public DateOnly? DeliveryDate { get; set; }

    public int? CustomerAddressId { get; set; }
    public TimeOnly? WindowFrom { get; set; }
    public TimeOnly? WindowTo { get; set; }
}

public class OrderNoteDto
{
    [MaxLength(500, ErrorMessage = "Нотатка — до 500 символів")]
    public string? Note { get; set; }
}
