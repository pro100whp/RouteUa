namespace RouteUa.Domain.Constants;

public static class StopFailReasons
{
    public const string NotHome = "NotHome";
    public const string Refused = "Refused";
    public const string NoAccess = "NoAccess";
    public const string Other = "Other";

    public static readonly Dictionary<string, string> Names = new()
    {
        [NotHome] = "немає вдома",
        [Refused] = "відмова",
        [NoAccess] = "немає доступу",
        [Other] = "інше",
    };

    public const string Prefix = "Не вдалося: ";
    public const string NextStepSeparator = " · ";
    private const string CommentSeparator = " — ";

    public static (string Text, string? Details) Parse(string? historyReason)
    {
        if (string.IsNullOrWhiteSpace(historyReason) || !historyReason.StartsWith(Prefix)) return ("без причини", null);
        var text = historyReason[Prefix.Length..].Split(NextStepSeparator)[0];
        var parts = text.Split(CommentSeparator, 2);
        return (parts[0].Trim(), parts.Length > 1 ? parts[1].Trim() : null);
    }
}

public static class CourierLocationEvents
{
    public const string AppOpen = "AppOpen";
    public const string Status = "Status";
    public const string Periodic = "Periodic";

    public static readonly string[] FromApp = [AppOpen, Periodic];
}
