using System.ComponentModel.DataAnnotations;

namespace RouteUa.Application.Dtos.RoadEvents;

public record RoadEventDto(
    int Id,
    string TypeCode,
    string TypeName,
    string LocationText,
    int? KeyLocationId,
    string? KeyLocationName,
    decimal? Latitude,
    decimal? Longitude,
    string? Direction,
    string Severity,
    DateTime StartsAt,
    DateTime? EndsAt,
    string Status,
    string? Advice,
    decimal? AiConfidence,
    bool AutoConfirmed,
    string? ChannelUsername,
    string? PostUrl,
    string? PostText,
    string? ModeratedBy,
    DateTime CreatedAt);

public class RoadEventCreateDto
{
    [Required(ErrorMessage = "Виберіть тип події")]
    public string TypeCode { get; set; } = "";

    public int? KeyLocationId { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }

    [MaxLength(300, ErrorMessage = "Опис місця — до 300 символів")]
    public string? LocationText { get; set; }

    [MaxLength(100, ErrorMessage = "Напрямок — до 100 символів")]
    public string? Direction { get; set; }

    [Required(ErrorMessage = "Виберіть серйозність")]
    public string Severity { get; set; } = "";

    public DateTime? StartsAt { get; set; }
    public DateTime? EndsAt { get; set; }

    [MaxLength(300, ErrorMessage = "Порада — до 300 символів")]
    public string? Advice { get; set; }
}

public record RoadEventLookupsDto(List<RoadEventTypeDto> Types, List<KeyLocationDto> KeyLocations);
public record RoadEventTypeDto(string Code, string Name);
public record KeyLocationDto(int Id, string Name, string Kind, decimal Latitude, decimal Longitude);

public record PostProcessingDto(
    string ChannelUsername, long MessageId, string Url, string Status, string? Note, int? RoadEventId, bool IsDuplicate);

public record TelegramPollResultDto(
    int ChannelsRead, int NewPosts, int Skipped, int EventsCreated, int Duplicates, int Irrelevant, int Failed,
    List<string> Errors, List<PostProcessingDto> Posts, List<PostProcessingDto> Recent);

public record TelegramChannelStatsDto(
    int Id, string Username, string? Title, DateTime? LastCheckedAt, string? LastError,
    int Posts, int Skipped, int Irrelevant, int Events, int Duplicates, int Failed);

public class TestPostDto
{
    [Range(1, int.MaxValue, ErrorMessage = "Виберіть канал")]
    public int ChannelId { get; set; }

    [Required(ErrorMessage = "Введіть текст поста")]
    [MaxLength(4000, ErrorMessage = "Текст — до 4000 символів")]
    public string Text { get; set; } = "";
}

public record TestPostResultDto(PostProcessingDto Post, RoadEventDto? Event);

public record TelegramChannelDto(
    int Id, string Username, string? Title, bool IsActive, bool UseKeywordFilter, long? LastMessageId,
    DateTime? LastCheckedAt, string? LastError, int PostCount, int EventCount);

public class TelegramChannelSaveDto
{
    [Required(ErrorMessage = "Вкажіть канал (username або посилання t.me)")]
    [MaxLength(100)]
    public string Username { get; set; } = "";

    [MaxLength(200, ErrorMessage = "Назва — до 200 символів")]
    public string? Title { get; set; }

    public bool IsActive { get; set; } = true;
    public bool UseKeywordFilter { get; set; }
}

public record TelegramPostDto(int Id, long MessageId, string Text, DateTime PostedAt, string Url, string Status, string? StatusNote, int? RoadEventId);
