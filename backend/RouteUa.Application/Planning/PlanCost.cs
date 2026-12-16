namespace RouteUa.Application.Planning;

// Cost = ціна маршрутів (км + час) + λ × (макс − мін завантаження зміни + доданок за відхилення від середнього), у % зміни.
public static class PlanCost
{
    private const double PerDriveMinute = 0.2;   // 5 хв у дорозі «коштують» як 1 км
    private const double PerWaitMinute = 0.05;   // чекати можна, але краще приїхати вчасно
    private const double MaxLambda = 3;          // при 100 % рівномірності 1 % розкиду «коштує» як 3 км
    private const double DeviationShare = 0.5;

    public static double Route(RouteMetrics route) => route.Km + route.DriveMinutes * PerDriveMinute + route.WaitMinutes * PerWaitMinute;

    public static double Lambda(PlanningSettings settings) => settings.BalancePriority / 100.0 * MaxLambda;

    public static double Spread(IReadOnlyList<double> utilization) =>
        utilization.Count < 2 ? 0 : (utilization.Max() - utilization.Min()) * 100;

    public static double Unevenness(IReadOnlyList<double> utilization)
    {
        if (utilization.Count < 2) return 0;
        double sum = 0, min = double.MaxValue, max = double.MinValue;
        foreach (var u in utilization)
        {
            sum += u;
            min = Math.Min(min, u);
            max = Math.Max(max, u);
        }
        var average = sum / utilization.Count;
        var squares = 0.0;
        foreach (var u in utilization) squares += (u - average) * (u - average);
        return (max - min + DeviationShare * Math.Sqrt(squares / utilization.Count)) * 100;
    }
}
