namespace RouteUa.Domain.Constants;

// Статуси модерації дорожньої події (RoadEvents.Status).
// У маршрутизації враховуються лише Confirmed.
public static class RoadEventStatuses
{
    public const string New = "New";
    public const string Confirmed = "Confirmed";
    public const string Rejected = "Rejected";
    public const string Finished = "Finished";

    public static readonly string[] All = [New, Confirmed, Rejected, Finished];
}

// Серйозність події (RoadEvents.Severity): High — проїзду немає, Medium — рух ускладнено, Low — незначні затримки.
public static class RoadEventSeverities
{
    public const string Low = "Low";
    public const string Medium = "Medium";
    public const string High = "High";

    public static readonly string[] All = [Low, Medium, High];
}

// Що сталося з постом з Telegram (TelegramPosts.Status).
public static class TelegramPostStatuses
{
    public const string New = "New";               // щойно прочитано, ще не оброблено
    public const string Skipped = "Skipped";       // відсіяно фільтром ключових слів — у ШІ не відправляли
    public const string Relevant = "Relevant";     // ШІ знайшов дорожню подію (створено подію або це дубль)
    public const string Irrelevant = "Irrelevant"; // ШІ: не про рух у Києві
    public const string Failed = "Failed";         // ШІ недоступний або відповів не за схемою

    public static readonly string[] All = [New, Skipped, Relevant, Irrelevant, Failed];
}
