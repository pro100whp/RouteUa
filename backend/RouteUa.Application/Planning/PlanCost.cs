namespace RouteUa.Application.Planning;

// «Ціна» маршруту для порівняння варіантів: кілометри + час у дорозі (повільний міст — теж витрата) + трохи за очікування.
public static class PlanCost
{
    private const double PerDriveMinute = 0.2;   // 5 хв у дорозі «коштують» як 1 км
    private const double PerWaitMinute = 0.05;   // чекати можна, але краще приїхати вчасно

    public static double Route(RouteMetrics route) => route.Km + route.DriveMinutes * PerDriveMinute + route.WaitMinutes * PerWaitMinute;
}
