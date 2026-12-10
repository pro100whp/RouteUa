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
}

// Тип запису позиції кур'єра (CourierLocations.EventType — CHECK у schema.sql).
public static class CourierLocationEvents
{
    public const string AppOpen = "AppOpen";     // кур'єр відкрив застосунок
    public const string Status = "Status";       // разом зі зміною статусу зупинки
    public const string Periodic = "Periodic";   // раз на 2 хв, поки маршрут не завершено

    public static readonly string[] FromApp = [AppOpen, Periodic];
}
