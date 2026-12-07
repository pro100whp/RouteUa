namespace RouteUa.Domain.Constants;

// Режим розподілу замовлень між кур'єрами (поле Businesses.BalanceMode).
// Economy — мінімум кілометрів (лише жадібний розподіл);
// Balanced — після жадібного розподілу маршрути вирівнюються за тривалістю (пробіг може зрости до 15 %).
public static class BalanceModes
{
    public const string Economy = "Economy";
    public const string Balanced = "Balanced";

    public static readonly string[] All = [Economy, Balanced];
}
