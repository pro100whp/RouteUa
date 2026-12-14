using System.ComponentModel.DataAnnotations;

namespace RouteUa.Application.Dtos.Orders;

// Рядок таблиці замовлень (з уявлення vw_OrderDetails).
public record OrderListItemDto(
    int Id, DateOnly DeliveryDate, TimeOnly? WindowFrom, TimeOnly? WindowTo,
    string CustomerName, string CustomerPhone, string Street, string House, string? Apartment, int Floor,
    bool HasLift, string? RiverBank, decimal TotalWeightKg, int TotalItems, decimal TotalPrice,
    string? StatusCode, string? StatusName, decimal Latitude, decimal Longitude,
    string Source, int RetryNumber);   // Source: Manual, Import, Recurring (регулярне), Retry (повторна спроба №RetryNumber)

// Фільтри списку замовлень: GET /api/orders?date=&status=&bank=&search=
public class OrderFilterDto
{
    public DateOnly? Date { get; set; }
    public string? Status { get; set; }
    public string? Bank { get; set; }
    public string? Search { get; set; }
    public bool AllDates { get; set; }   // швидкий пошук (Ctrl+K): за всі дати, 10 найновіших
}

// Повне замовлення для форми редагування.
public record OrderDto(
    int Id, int CustomerId, string CustomerName, int CustomerAddressId, string AddressText,
    DateOnly DeliveryDate, TimeOnly? WindowFrom, TimeOnly? WindowTo, string? Comment, string Source,
    string StatusCode, string StatusName, bool CanEdit, List<OrderItemDto> Items,
    string? TrackingToken, int RetryNumber);   // TrackingToken — для посилання клієнту /t/{токен}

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

// Невдала доставка, з якою має вирішити диспетчер: повторні спроби вичерпано.
// AttemptsCount — скільки разів намагались доставити; Attempts — ті спроби, про які є записи (від першої до останньої).
public record AttentionOrderDto(int Id, DateOnly DeliveryDate, int CustomerId, string CustomerName, string CustomerPhone,
    int CustomerAddressId, string AddressText, TimeOnly? WindowFrom, TimeOnly? WindowTo, string? DispatcherNote,
    int AttemptsCount, List<DeliveryAttemptDto> Attempts);

// Одна спроба доставки: коли, хто віз і чому не вдалося (Details — коментар кур'єра).
public record DeliveryAttemptDto(int Number, int OrderId, DateOnly Date, string? CourierName, string Reason, string? Details);

// «Запланувати ще раз»: нова спроба на дату (поза лімітом автоматичних спроб).
// CustomerAddressId задано — диспетчер змінив адресу/вікно: беремо їх з форми; інакше — як було.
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
