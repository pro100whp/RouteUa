using System.ComponentModel.DataAnnotations;
using RouteUa.Application.Dtos.Orders;

namespace RouteUa.Application.Dtos.RecurringOrders;

// Рядок сторінки «Регулярні замовлення». WeekDays — 1 (пн) … 7 (нд); ScheduleText — «пн, ср, пт»; NextDate — найближча доставка.
public record RecurringOrderDto(
    int Id, int CustomerId, string CustomerName, int CustomerAddressId, string AddressText,
    string Frequency, int? IntervalDays, List<int> WeekDays, DateOnly StartDate,
    TimeOnly? WindowFrom, TimeOnly? WindowTo, string? Comment, bool IsActive,
    DateOnly? LastGeneratedDate, DateOnly? NextDate, string ScheduleText, int OrdersCount,
    List<RecurringOrderItemDto> Items);

public record RecurringOrderItemDto(int ProductId, string ProductName, int Quantity);

public class RecurringOrderSaveDto
{
    [Range(1, int.MaxValue, ErrorMessage = "Виберіть адресу клієнта")]
    public int CustomerAddressId { get; set; }

    [Required(ErrorMessage = "Виберіть періодичність")]
    public string? Frequency { get; set; }

    [Range(1, 365, ErrorMessage = "Інтервал — від 1 до 365 днів")]
    public int? IntervalDays { get; set; }

    public List<int> WeekDays { get; set; } = [];

    [Required(ErrorMessage = "Вкажіть дату початку")]
    public DateOnly? StartDate { get; set; }

    public TimeOnly? WindowFrom { get; set; }
    public TimeOnly? WindowTo { get; set; }

    [MaxLength(500, ErrorMessage = "Коментар — до 500 символів")]
    public string? Comment { get; set; }

    public bool IsActive { get; set; } = true;

    [MinLength(1, ErrorMessage = "Додайте хоча б один товар")]
    public List<OrderItemSaveDto> Items { get; set; } = [];
}

public class RecurringOrderActiveDto
{
    public bool IsActive { get; set; }
}

// Результат створення замовлень із шаблонів на дату.
// Customers — для кого створено («кав'ярня «Зерно»»), щоб показати результат людською мовою.
public record RecurringGenerateResultDto(DateOnly Date, int Created, int AlreadyExisted, List<string> Customers);

// Шаблон після збереження і що одразу з нього вийшло на сьогодні й завтра:
// CreatedDates — замовлення створено; ExistingDates — вже було раніше (його зміни шаблону не зачіпають).
public record RecurringSavedDto(RecurringOrderDto Template, List<DateOnly> CreatedDates, List<DateOnly> ExistingDates);

// Підказка над таблицею: скільки замовлень на завтра вже створено і скільки ще створиться о 18:00.
public record RecurringTomorrowDto(DateOnly Date, int Created, DateTime? CreatedAt, int Pending);
