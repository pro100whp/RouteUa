namespace RouteUa.Domain.Constants;

// Коди ролей — ті самі значення, що в довіднику Roles.Code (schema.sql).
// Використовуються в JWT і в [Authorize(Roles = ...)].
public static class RoleCodes
{
    public const string PlatformAdmin = "PlatformAdmin";
    public const string Owner = "Owner";
    public const string Dispatcher = "Dispatcher";
    public const string Courier = "Courier";

    // Готові комбінації для атрибутів авторизації.
    public const string OwnerOrDispatcher = Owner + "," + Dispatcher;
    public const string OfficeOrAdmin = PlatformAdmin + "," + Owner + "," + Dispatcher;   // дорожні події — спільні для платформи
}
