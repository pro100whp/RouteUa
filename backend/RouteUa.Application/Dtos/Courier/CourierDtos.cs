using System.ComponentModel.DataAnnotations;

namespace RouteUa.Application.Dtos.Courier;

// «Мій маршрут на сьогодні» для застосунку кур'єра. Route = null — маршруту ще немає (план не відправлено).
public record CourierTodayDto(
    DateOnly Date,
    string CourierName,
    TimeOnly ShiftStart,
    TimeOnly ShiftEnd,
    bool IsWorking,
    CourierRouteDto? Route);

public record CourierRouteDto(
    int Id,
    string VehicleName,
    string? VehiclePlate,
    DepotPointDto Depot,
    DateTime? PlannedStart,       // київський час без поясу, як у плані
    DateTime? PlannedEnd,
    decimal? PlannedKm,
    DateTime? ActualStart,
    DateTime? ActualEnd,          // не null — маршрут завершено
    CourierPayoutDto? Payout,
    List<CourierStopDto> Stops);

public record DepotPointDto(string Address, decimal Latitude, decimal Longitude);

// Підсумок завершеного маршруту (екран «Маршрут завершено»).
public record CourierPayoutDto(decimal Km, decimal Hours, int Deliveries, int Failed, decimal Amount);

// Зупинка маршруту. Телефон клієнта — лише для поточної і наступної незавершених зупинок (ТЗ, розділ 10).
public record CourierStopDto(
    int Id,
    int Sequence,
    int OrderId,
    string StatusCode,            // Planned / Arrived (на місці) / Delivered / Failed / Cancelled
    string? StatusReason,         // причина «Не вдалося»
    int AddressId,
    string AddressText,           // «вулиця Хрещатик, 22»
    string? Entrance,
    int Floor,
    string? Apartment,
    decimal Latitude,
    decimal Longitude,
    string CustomerName,
    string? CustomerPhone,
    TimeOnly? WindowFrom,
    TimeOnly? WindowTo,
    DateTime? PlannedArrival,
    DateTime? ActualArrival,
    decimal WeightKg,
    List<CourierItemDto> Items,
    bool NeedsLift,
    bool NoPowerWarning,
    bool ReloadBefore,            // спершу повернутись на склад за новою партією
    string? Comment,              // коментар до замовлення
    List<AddressNoteDto> Notes);

public record CourierItemDto(string ProductName, int Quantity);

public record AddressNoteDto(int Id, string Text, string? CourierName, DateTime CreatedAt);

// Дія із зупинкою. OccurredAt — коли кур'єр натиснув кнопку (UTC): статуси з офлайн-черги приходять пізніше.
// Координати — де був кур'єр (якщо дозволив геолокацію).
public class CourierStopActionDto
{
    public DateTime? OccurredAt { get; set; }

    [Range(-90, 90, ErrorMessage = "Некоректна широта")]
    public decimal? Latitude { get; set; }

    [Range(-180, 180, ErrorMessage = "Некоректна довгота")]
    public decimal? Longitude { get; set; }
}

// «Не вдалося»: причина з довідника StopFailReasons і необов'язковий коментар.
public class CourierFailDto : CourierStopActionDto
{
    [Required(ErrorMessage = "Виберіть причину")]
    public string? Reason { get; set; }

    [MaxLength(200, ErrorMessage = "Коментар — до 200 символів")]
    public string? Comment { get; set; }
}

public class AddressNoteCreateDto
{
    [Required(ErrorMessage = "Введіть текст нотатки")]
    [MaxLength(500, ErrorMessage = "Нотатка — до 500 символів")]
    public string? Text { get; set; }
}

public class CourierLocationDto
{
    [Range(-90, 90, ErrorMessage = "Некоректна широта")]
    public decimal Latitude { get; set; }

    [Range(-180, 180, ErrorMessage = "Некоректна довгота")]
    public decimal Longitude { get; set; }

    // AppOpen — при відкритті застосунку, Periodic — раз на 2 хв.
    public string? EventType { get; set; }
}

// Остання відома позиція кур'єра — для карти диспетчера.
public record CourierPositionDto(decimal Latitude, decimal Longitude, DateTime RecordedAt);
