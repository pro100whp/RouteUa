namespace RouteUa.Domain.Constants;

// Коди статусів замовлення — ті самі значення, що в довіднику OrderStatuses.Code (schema.sql).
public static class OrderStatusCodes
{
    public const string New = "New";
    public const string Planned = "Planned";
    public const string InDelivery = "InDelivery";
    public const string Arrived = "Arrived";       // кур'єр натиснув «На місці»
    public const string Delivered = "Delivered";
    public const string Failed = "Failed";
    public const string Cancelled = "Cancelled";

    // Замовлення можна редагувати, лише поки воно ще не поїхало до клієнта.
    public static bool CanEdit(string? statusCode) => statusCode is New or Planned;
}
