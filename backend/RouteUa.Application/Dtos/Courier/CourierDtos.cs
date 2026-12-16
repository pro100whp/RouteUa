using System.ComponentModel.DataAnnotations;

namespace RouteUa.Application.Dtos.Courier;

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
    DateTime? PlannedStart,
    DateTime? PlannedEnd,
    decimal? PlannedKm,
    DateTime? ActualStart,
    DateTime? ActualEnd,
    CourierPayoutDto? Payout,
    List<CourierStopDto> Stops);

public record DepotPointDto(string Address, decimal Latitude, decimal Longitude);

public record CourierPayoutDto(decimal Km, decimal Hours, int Deliveries, int Failed, decimal Amount);

// Телефон клієнта — лише для поточної і наступної незавершених зупинок (приватність).
public record CourierStopDto(
    int Id,
    int Sequence,
    int OrderId,
    string StatusCode,
    string? StatusReason,
    int AddressId,
    string AddressText,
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
    bool ReloadBefore,
    string? Comment,
    List<AddressNoteDto> Notes);

public record CourierItemDto(string ProductName, int Quantity);

public record AddressNoteDto(int Id, string Text, string? CourierName, DateTime CreatedAt);

// OccurredAt — коли кур'єр натиснув кнопку (UTC): статуси з офлайн-черги приходять пізніше.
public class CourierStopActionDto
{
    public DateTime? OccurredAt { get; set; }

    [Range(-90, 90, ErrorMessage = "Некоректна широта")]
    public decimal? Latitude { get; set; }

    [Range(-180, 180, ErrorMessage = "Некоректна довгота")]
    public decimal? Longitude { get; set; }
}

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

    public string? EventType { get; set; }
}

public record CourierPositionDto(decimal Latitude, decimal Longitude, DateTime RecordedAt);
