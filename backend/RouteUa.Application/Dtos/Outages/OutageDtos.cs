using System.ComponentModel.DataAnnotations;

namespace RouteUa.Application.Dtos.Outages;

public record OutageDayDto(DateOnly Date, string Provider, string ProviderNote, List<OutageAddressDto> Addresses);

public record OutageAddressDto(
    int AddressId,
    string AddressText,
    int? Floors,
    bool HasLift,
    List<int> OrderIds,
    List<OutageRangeDto> Outages,
    DateTime? CheckedAt,
    string? CheckError,
    string? Source,
    string? Group,
    DateTime? GroupCheckedAt);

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
