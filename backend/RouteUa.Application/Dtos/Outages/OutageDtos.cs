using System.ComponentModel.DataAnnotations;

namespace RouteUa.Application.Dtos.Outages;

// Сторінка «Відключення»: будинки, куди везуть замовлення на дату, і їхні графіки.
public record OutageDayDto(DateOnly Date, string Provider, string ProviderNote, List<OutageAddressDto> Addresses);

public record OutageAddressDto(
    int AddressId,
    string AddressText,
    int? Floors,
    bool HasLift,
    List<int> OrderIds,
    List<OutageRangeDto> Outages,
    DateTime? CheckedAt,       // коли востаннє питали провайдера (UTC)
    string? CheckError,        // не null — «не оновлено»: чому
    string? Source,            // звідки взято графік при останньому успішному оновленні: Yasno / OutageDataUa / ...
    string? Group,             // черга (група) відключень будинку за YASNO, напр. «23.1»
    DateTime? GroupCheckedAt); // коли групу перевіряли в YASNO (UTC)

// Стан графіків дня для банера на «Плануванні»: скільки будинків з актуальним, застарілим і невідомим графіком.
// CanRefresh = false — джерела немає (OUTAGE_PROVIDER=Manual), графіки вводять вручну.
public record OutageStatusDto(int Total, int Fresh, int Outdated, int Unknown, DateTime? CheckedAt, bool CanRefresh);

public record OutageRangeDto(int Id, TimeOnly From, TimeOnly To, string Source, DateTime FetchedAt);

public record OutageRefreshResultDto(int Updated, int FromCache, int NotUpdated, List<string> Messages, OutageDayDto Day);

public class ManualOutageDto
{
    [Range(1, int.MaxValue, ErrorMessage = "Виберіть адресу")]
    public int AddressId { get; set; }

    public DateOnly Date { get; set; }

    [Required(ErrorMessage = "Вкажіть, з котрої години немає світла")]
    public TimeOnly? From { get; set; }

    [Required(ErrorMessage = "Вкажіть, до котрої години немає світла")]
    public TimeOnly? To { get; set; }
}
