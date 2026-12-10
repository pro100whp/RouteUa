namespace RouteUa.Application.Couriers;

// Тариф бізнесу на оплату кур'єра (Businesses.RatePerKm / RatePerDelivery / RatePerHour). Невикористані ставки = 0.
public record PayoutRates(decimal PerKm, decimal PerDelivery, decimal PerHour);

// Нарахування за маршрут.
public record PayoutResult(decimal Km, int Deliveries, decimal Hours, decimal Amount);

// Розрахунок виплати кур'єру за маршрут (чиста функція):
// сума = км × ставка за км + доставлені × ставка за доставку + години × ставка за годину.
public static class PayoutCalculator
{
    public static PayoutResult Calculate(PayoutRates rates, decimal km, int deliveries, DateTime start, DateTime end)
    {
        var hours = end > start ? Round((decimal)(end - start).TotalHours) : 0;
        km = Round(Math.Max(km, 0));
        var amount = km * rates.PerKm + deliveries * rates.PerDelivery + hours * rates.PerHour;
        return new PayoutResult(km, deliveries, hours, Round(amount));
    }

    // Гроші й км — до копійки, «половинку» завжди вгору (Math.Round за замовчуванням округлює 42,345 до 42,34).
    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
