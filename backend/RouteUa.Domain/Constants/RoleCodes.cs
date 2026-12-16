namespace RouteUa.Domain.Constants;

public static class RoleCodes
{
    public const string PlatformAdmin = "PlatformAdmin";
    public const string Owner = "Owner";
    public const string Dispatcher = "Dispatcher";
    public const string Courier = "Courier";

    public const string OwnerOrDispatcher = Owner + "," + Dispatcher;
    public const string OfficeOrAdmin = PlatformAdmin + "," + Owner + "," + Dispatcher;
}
