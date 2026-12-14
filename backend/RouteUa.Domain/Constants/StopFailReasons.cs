namespace RouteUa.Domain.Constants;

// Причини «Не вдалося» в застосунку кур'єра. Код приходить з фронту, у історію статусів пишемо українську назву.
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
    public const string NextStepSeparator = " · ";   // далі — що зробила система («повторна спроба 1 — 15.12»)
    private const string CommentSeparator = " — ";

    // «Не вдалося: немає вдома — не відповідає · повторна спроба 1 — 15.12» → («немає вдома», «не відповідає»).
    // Текст причини пише CourierStopService.
    public static (string Text, string? Details) Parse(string? historyReason)
    {
        if (string.IsNullOrWhiteSpace(historyReason) || !historyReason.StartsWith(Prefix)) return ("без причини", null);
        var text = historyReason[Prefix.Length..].Split(NextStepSeparator)[0];
        var parts = text.Split(CommentSeparator, 2);
        return (parts[0].Trim(), parts.Length > 1 ? parts[1].Trim() : null);
    }
}

// Тип запису позиції кур'єра (CourierLocations.EventType — CHECK у schema.sql).
public static class CourierLocationEvents
{
    public const string AppOpen = "AppOpen";     // кур'єр відкрив застосунок
    public const string Status = "Status";       // разом зі зміною статусу зупинки
    public const string Periodic = "Periodic";   // раз на 2 хв, поки маршрут не завершено

    public static readonly string[] FromApp = [AppOpen, Periodic];
}
