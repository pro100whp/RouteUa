namespace RouteUa.Domain.Constants;

public static class RoadEventStatuses
{
    public const string New = "New";
    public const string Confirmed = "Confirmed";
    public const string Rejected = "Rejected";
    public const string Finished = "Finished";

    public static readonly string[] All = [New, Confirmed, Rejected, Finished];
}

public static class RoadEventSeverities
{
    public const string Low = "Low";
    public const string Medium = "Medium";
    public const string High = "High";

    public static readonly string[] All = [Low, Medium, High];
}

public static class TelegramPostStatuses
{
    public const string New = "New";
    public const string Skipped = "Skipped";
    public const string Relevant = "Relevant";
    public const string Irrelevant = "Irrelevant";
    public const string Failed = "Failed";

    public static readonly string[] All = [New, Skipped, Relevant, Irrelevant, Failed];
}
