using System.ComponentModel.DataAnnotations;

namespace RouteUa.Application.Dtos.RoadEvents;

// Дорожня подія для сторінки «Дорожні події». Часи — UTC (фронт показує київський час).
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
    bool AutoConfirmed,          // підтверджено автоматично, без диспетчера
    string? ChannelUsername,     // null — введено вручну
    string? PostUrl,
    string? PostText,
    string? ModeratedBy,
    DateTime CreatedAt);

// Ручне додавання події: міст/магістраль з довідника АБО точка на карті.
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

    public DateTime? StartsAt { get; set; }   // null — зараз
    public DateTime? EndsAt { get; set; }     // null — авто-згасання через 2 год

    [MaxLength(300, ErrorMessage = "Порада — до 300 символів")]
    public string? Advice { get; set; }
}

// Довідники для форми: типи подій і ключові об'єкти (мости, магістралі).
public record RoadEventLookupsDto(List<RoadEventTypeDto> Types, List<KeyLocationDto> KeyLocations);
public record RoadEventTypeDto(string Code, string Name);
public record KeyLocationDto(int Id, string Name, string Kind, decimal Latitude, decimal Longitude);

// Що сталося з одним постом у конвеєрі (фільтр → ШІ → подія).
public record PostProcessingDto(
    string ChannelUsername, long MessageId, string Url, string Status, string? Note, int? RoadEventId, bool IsDuplicate);

// Підсумок читання каналів («Оновити зараз» і фонове читання).
// Recent — пости, які за останні 10 хв уже прочитав фоновий сервіс (він зазвичай встигає першим).
public record TelegramPollResultDto(
    int ChannelsRead, int NewPosts, int Skipped, int EventsCreated, int Duplicates, int Irrelevant, int Failed,
    List<string> Errors, List<PostProcessingDto> Posts, List<PostProcessingDto> Recent);

// Блок «Парсер Telegram» на «Дорожніх подіях»: що сталося з постами каналу за 24 год.
public record TelegramChannelStatsDto(
    int Id, string Username, string? Title, DateTime? LastCheckedAt, string? LastError,
    int Posts, int Skipped, int Irrelevant, int Events, int Duplicates, int Failed);

// «Тестовий пост»: текст проходить той самий конвеєр, що й справжні пости каналу.
public class TestPostDto
{
    [Range(1, int.MaxValue, ErrorMessage = "Виберіть канал")]
    public int ChannelId { get; set; }

    [Required(ErrorMessage = "Введіть текст поста")]
    [MaxLength(4000, ErrorMessage = "Текст — до 4000 символів")]
    public string Text { get; set; } = "";
}

public record TestPostResultDto(PostProcessingDto Post, RoadEventDto? Event);

// Telegram-канал для сторінки адміна.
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

// Останні пости каналу — щоб адмін бачив, що відсіяно фільтром, що пішло в ШІ.
public record TelegramPostDto(int Id, long MessageId, string Text, DateTime PostedAt, string Url, string Status, string? StatusNote, int? RoadEventId);
