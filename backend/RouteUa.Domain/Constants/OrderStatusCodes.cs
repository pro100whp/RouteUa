namespace RouteUa.Domain.Constants;

public static class OrderStatusCodes
{
    public const string New = "New";
    public const string Planned = "Planned";
    public const string InDelivery = "InDelivery";
    public const string Arrived = "Arrived";
    public const string Delivered = "Delivered";
    public const string Failed = "Failed";
    public const string Cancelled = "Cancelled";

    public static bool CanEdit(string? statusCode) => statusCode is New or Planned;
}
