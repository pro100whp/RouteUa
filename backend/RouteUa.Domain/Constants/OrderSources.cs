namespace RouteUa.Domain.Constants;

// Звідки з'явилося замовлення (Orders.Source — CHECK у schema.sql).
public static class OrderSources
{
    public const string Manual = "Manual";
    public const string Import = "Import";
    public const string Api = "Api";
    public const string Recurring = "Recurring";   // створено з регулярного замовлення
    public const string Retry = "Retry";           // повторна спроба невдалої доставки
}
